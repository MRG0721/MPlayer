// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Engine;

public sealed class PlaybackEngine : IDisposable
{
    private readonly IPlaybackBackend _backend;
    private readonly Random _random;
    private readonly List<TrackData> _tracks = [];
    private readonly HashSet<string> _shuffleHistory = new(StringComparer.Ordinal);

    private TrackData? _currentTrack;
    private string? _pendingTrackId;
    private string? _sourceTrackId;
    private int _loadVersion;
    private int _sourceVersion;
    private bool _hasPendingSeek;
    private TimeSpan _pendingSeek;
    private bool _pendingAutoplay;
    private bool _isPlaying;
    private bool _isBusy;
    private bool _isMuted;
    private bool _shuffle;
    private bool _handlingMediaEnded;
    private double _volume;
    private RepeatMode _repeatMode;
    private TimeSpan _position;
    private TimeSpan _duration;
    private bool _disposed;

    public PlaybackEngine(
        IPlaybackBackend backend,
        double volume,
        bool isMuted,
        bool shuffle,
        RepeatMode repeatMode,
        Random? random = null)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _random = random ?? Random.Shared;
        _volume = Math.Clamp(volume, 0, 1);
        _isMuted = isMuted;
        _shuffle = shuffle;
        _repeatMode = repeatMode;

        _backend.Volume = _volume;
        _backend.IsMuted = _isMuted;
        _backend.MediaOpened += OnMediaOpened;
        _backend.MediaEnded += OnMediaEnded;
        _backend.MediaFailed += OnMediaFailed;
        _backend.PlaybackStateChanged += OnPlaybackStateChanged;
        _backend.PositionChanged += OnPositionChanged;
        _backend.DurationChanged += OnDurationChanged;
        _backend.NextRequested += OnSystemNextRequested;
        _backend.PreviousRequested += OnSystemPreviousRequested;
    }

    public event Action? StateChanged;

    public event Action? StateSaveRequested;

    public event Action<bool>? PlayingChanged;

    public event Action<TimeSpan>? PositionUpdated;

    public event Action<TrackData, TimeSpan>? TrackOpened;

    public event Action<TrackData, TimeSpan>? DurationUpdated;

    public event Action<TrackData, Exception>? OpenFailed;

    public event Action<string, TrackData?>? PlaybackFailed;

    public IReadOnlyList<TrackData> Tracks => _tracks;

    public TrackData? CurrentTrack => _currentTrack;

    public bool HasTracks => _tracks.Count > 0;

    public int TrackCount => _tracks.Count;

    public bool IsPlaying => _isPlaying;

    public bool IsBusy => _isBusy;

    public bool IsMuted => _isMuted;

    public bool Shuffle => _shuffle;

    public double Volume => _volume;

    public RepeatMode RepeatMode => _repeatMode;

    public TimeSpan Position => _position;

    public TimeSpan Duration => _duration;

    public double ProgressValue => _duration > TimeSpan.Zero
        ? Math.Clamp(
            _position.TotalMilliseconds / _duration.TotalMilliseconds * 1000,
            0,
            1000)
        : 0;

    public void SetQueue(IReadOnlyList<TrackData> tracks)
    {
        _tracks.Clear();
        _tracks.AddRange(tracks);
        var validIds = _tracks
            .Select(track => track.Id)
            .ToHashSet(StringComparer.Ordinal);
        _shuffleHistory.RemoveWhere(id => !validIds.Contains(id));

        if (_currentTrack is not null && !validIds.Contains(_currentTrack.Id))
        {
            StopAndClearSourceCore();
            StateChanged?.Invoke();
        }
    }

    public void ClearQueue()
    {
        _tracks.Clear();
        _shuffleHistory.Clear();
        StopAndClearSourceCore();
        StateChanged?.Invoke();
    }

    public async Task<PlaybackSelectionResult> SelectTrackAsync(
        TrackData track,
        bool autoplay,
        TimeSpan startAt)
    {
        if (_disposed)
        {
            return PlaybackSelectionResult.Superseded;
        }

        var queueTrack = _tracks.FirstOrDefault(item =>
            string.Equals(item.Id, track.Id, StringComparison.Ordinal));
        if (queueTrack is null)
        {
            return PlaybackSelectionResult.NotInQueue;
        }

        var targetStart = startAt < TimeSpan.Zero ? TimeSpan.Zero : startAt;

        if (_currentTrack is not null
            && string.Equals(_currentTrack.Id, queueTrack.Id, StringComparison.Ordinal)
            && string.Equals(_sourceTrackId, queueTrack.Id, StringComparison.Ordinal))
        {
            _pendingAutoplay = false;
            var target = targetStart;
            if (_duration > TimeSpan.Zero && target > _duration)
            {
                target = _duration;
            }

            SetPlaybackPosition(target);
            if (autoplay)
            {
                _backend.Play();
            }

            StateSaveRequested?.Invoke();
            StateChanged?.Invoke();
            return PlaybackSelectionResult.ReopenedSameTrack;
        }

        var version = ++_loadVersion;
        _backend.Pause();
        _currentTrack = queueTrack;
        _sourceTrackId = null;
        _pendingTrackId = queueTrack.Id;
        _pendingAutoplay = autoplay;
        _pendingSeek = targetStart;
        _hasPendingSeek = targetStart > TimeSpan.Zero || !autoplay;
        _position = TimeSpan.Zero;
        _duration = TimeSpan.Zero;
        _isPlaying = false;
        _isBusy = true;
        StateChanged?.Invoke();

        try
        {
            await _backend.SetSourceAsync(queueTrack.FilePath);
            if (version != _loadVersion)
            {
                return PlaybackSelectionResult.Superseded;
            }

            _sourceVersion = version;
            return PlaybackSelectionResult.LoadStarted;
        }
        catch (Exception exception)
        {
            if (version != _loadVersion)
            {
                return PlaybackSelectionResult.Superseded;
            }

            _isBusy = false;
            _pendingTrackId = null;
            _pendingAutoplay = false;
            _hasPendingSeek = false;
            OpenFailed?.Invoke(queueTrack, exception);
            StateChanged?.Invoke();
            return PlaybackSelectionResult.LoadFailed;
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        if (_tracks.Count == 0)
        {
            return;
        }

        if (_currentTrack is null)
        {
            await SelectTrackAsync(_tracks[0], autoplay: true, TimeSpan.Zero);
            return;
        }

        if (!string.Equals(_sourceTrackId, _currentTrack.Id, StringComparison.Ordinal))
        {
            _pendingAutoplay = true;
            StateChanged?.Invoke();
            return;
        }

        if (_backend.PlaybackState == PlaybackBackendState.Playing)
        {
            _backend.Pause();
            return;
        }

        if (_duration > TimeSpan.Zero
            && _position >= _duration - TimeSpan.FromMilliseconds(100))
        {
            SetPlaybackPosition(TimeSpan.Zero);
        }

        _backend.Play();
    }

    public async Task PlayAllAsync()
    {
        if (_tracks.Count == 0)
        {
            return;
        }

        await SelectTrackAsync(_tracks[0], autoplay: true, TimeSpan.Zero);
    }

    public async Task<bool> NextAsync()
    {
        if (_tracks.Count == 0)
        {
            return false;
        }

        if (_currentTrack is null)
        {
            await SelectTrackAsync(_tracks[0], autoplay: true, TimeSpan.Zero);
            return true;
        }

        var nextId = GetAdjacentTrackId(1, fromEnded: false);
        if (nextId is null)
        {
            return false;
        }

        if (_shuffle)
        {
            _shuffleHistory.Add(_currentTrack.Id);
        }

        var nextTrack = _tracks.First(track =>
            string.Equals(track.Id, nextId, StringComparison.Ordinal));
        await SelectTrackAsync(nextTrack, autoplay: true, TimeSpan.Zero);
        return true;
    }

    public async Task PreviousAsync()
    {
        if (_tracks.Count == 0 || _currentTrack is null)
        {
            return;
        }

        if (_position > TimeSpan.FromSeconds(3))
        {
            SetPlaybackPosition(TimeSpan.Zero);
            StateSaveRequested?.Invoke();
            StateChanged?.Invoke();
            return;
        }

        var previousId = GetAdjacentTrackId(-1, fromEnded: false);
        if (previousId is null)
        {
            SetPlaybackPosition(TimeSpan.Zero);
            StateChanged?.Invoke();
            return;
        }

        _shuffleHistory.Remove(previousId);
        var previousTrack = _tracks.First(track =>
            string.Equals(track.Id, previousId, StringComparison.Ordinal));
        await SelectTrackAsync(previousTrack, autoplay: true, TimeSpan.Zero);
    }

    public bool SeekToFraction(double fraction)
    {
        if (_duration <= TimeSpan.Zero
            || _currentTrack is null
            || !string.Equals(_sourceTrackId, _currentTrack.Id, StringComparison.Ordinal))
        {
            return false;
        }

        var clamped = Math.Clamp(fraction, 0, 1);
        var target = TimeSpan.FromTicks((long)(_duration.Ticks * clamped));
        SetPlaybackPosition(target);
        StateChanged?.Invoke();
        return true;
    }

    public bool SeekBy(TimeSpan delta)
    {
        if (_duration <= TimeSpan.Zero)
        {
            return false;
        }

        var target = _position + delta;
        if (target < TimeSpan.Zero)
        {
            target = TimeSpan.Zero;
        }
        else if (target > _duration)
        {
            target = _duration;
        }

        SetPlaybackPosition(target);
        StateChanged?.Invoke();
        return true;
    }

    public void SetVolume(double value)
    {
        _volume = Math.Clamp(value, 0, 1);
        _isMuted = false;
        _backend.Volume = _volume;
        _backend.IsMuted = false;
        StateChanged?.Invoke();
    }

    public void ToggleMute()
    {
        _isMuted = !_isMuted;
        _backend.IsMuted = _isMuted;
        StateChanged?.Invoke();
    }

    public void ToggleShuffle()
    {
        _shuffle = !_shuffle;
        _shuffleHistory.Clear();
        StateChanged?.Invoke();
    }

    public void CycleRepeatMode()
    {
        _repeatMode = _repeatMode switch
        {
            RepeatMode.All => RepeatMode.One,
            RepeatMode.One => RepeatMode.Off,
            _ => RepeatMode.All
        };
        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _loadVersion++;
        _backend.Dispose();
    }

    private void OnMediaOpened()
    {
        if (_disposed
            || _sourceVersion != _loadVersion
            || _currentTrack is null
            || !string.Equals(
                _pendingTrackId,
                _currentTrack.Id,
                StringComparison.Ordinal))
        {
            return;
        }

        _sourceTrackId = _currentTrack.Id;
        _isBusy = false;

        var duration = _backend.Duration;
        _duration = duration > TimeSpan.Zero && duration != TimeSpan.MaxValue
            ? duration
            : TimeSpan.Zero;
        _backend.UpdateMetadata(_currentTrack);

        if (_hasPendingSeek)
        {
            var target = _pendingSeek;
            if (_duration > TimeSpan.Zero && target >= _duration)
            {
                target = TimeSpan.FromTicks(
                    Math.Max(
                        0,
                        _duration.Ticks - TimeSpan.FromMilliseconds(50).Ticks));
            }

            SetPlaybackPosition(target);
            _hasPendingSeek = false;
        }

        if (_pendingAutoplay)
        {
            _pendingAutoplay = false;
            _backend.Play();
        }

        TrackOpened?.Invoke(_currentTrack, _duration);
        StateChanged?.Invoke();
    }

    private void OnMediaEnded()
    {
        if (_disposed || _handlingMediaEnded)
        {
            return;
        }

        _handlingMediaEnded = true;
        _ = HandleMediaEndedAsync();
    }

    private async Task HandleMediaEndedAsync()
    {
        try
        {
            if (_disposed || _currentTrack is null)
            {
                return;
            }

            if (_repeatMode == RepeatMode.One)
            {
                SetPlaybackPosition(TimeSpan.Zero);
                _backend.Play();
                StateChanged?.Invoke();
                return;
            }

            var nextId = GetAdjacentTrackId(1, fromEnded: true);
            if (nextId is not null)
            {
                if (_shuffle)
                {
                    _shuffleHistory.Add(_currentTrack.Id);
                }

                var nextTrack = _tracks.First(track =>
                    string.Equals(track.Id, nextId, StringComparison.Ordinal));
                await SelectTrackAsync(nextTrack, autoplay: true, TimeSpan.Zero);
                return;
            }

            SetPlaybackPosition(TimeSpan.Zero);
            _isPlaying = false;
            _backend.UpdateTransportStatus(false);
            StateSaveRequested?.Invoke();
            StateChanged?.Invoke();
        }
        finally
        {
            _handlingMediaEnded = false;
        }
    }

    private void OnMediaFailed(string message)
    {
        if (_disposed)
        {
            return;
        }

        _isPlaying = false;
        _isBusy = false;
        _pendingAutoplay = false;
        _hasPendingSeek = false;
        PlaybackFailed?.Invoke(message, _currentTrack);
        StateChanged?.Invoke();
    }

    private void OnPlaybackStateChanged(PlaybackBackendState playbackState)
    {
        if (_disposed)
        {
            return;
        }

        var isPlaying = playbackState == PlaybackBackendState.Playing;
        if (_isPlaying == isPlaying)
        {
            return;
        }

        _isPlaying = isPlaying;
        _backend.UpdateTransportStatus(isPlaying);
        PlayingChanged?.Invoke(isPlaying);
        StateChanged?.Invoke();
    }

    private void OnPositionChanged(TimeSpan position)
    {
        if (_disposed
            || _currentTrack is null
            || !string.Equals(_sourceTrackId, _currentTrack.Id, StringComparison.Ordinal))
        {
            return;
        }

        _position = position < TimeSpan.Zero ? TimeSpan.Zero : position;
        if (_duration > TimeSpan.Zero && _position > _duration)
        {
            _position = _duration;
        }

        PositionUpdated?.Invoke(_position);
        StateChanged?.Invoke();
    }

    private void OnDurationChanged(TimeSpan duration)
    {
        if (_disposed
            || _currentTrack is null
            || !string.Equals(_sourceTrackId, _currentTrack.Id, StringComparison.Ordinal)
            || duration <= TimeSpan.Zero
            || duration == TimeSpan.MaxValue)
        {
            return;
        }

        _duration = duration;
        DurationUpdated?.Invoke(_currentTrack, duration);
        StateChanged?.Invoke();
    }

    private void OnSystemNextRequested()
    {
        if (!_disposed)
        {
            _ = NextAsync();
        }
    }

    private void OnSystemPreviousRequested()
    {
        if (!_disposed)
        {
            _ = PreviousAsync();
        }
    }

    private string? GetAdjacentTrackId(int direction, bool fromEnded)
    {
        if (_tracks.Count == 0)
        {
            return null;
        }

        var currentIndex = _currentTrack is null
            ? 0
            : Math.Max(0, _tracks.IndexOf(_currentTrack));

        if (_shuffle && direction > 0)
        {
            if (_tracks.Count == 1)
            {
                return fromEnded && _repeatMode == RepeatMode.Off
                    ? null
                    : _tracks[0].Id;
            }

            var candidates = _tracks
                .Where(track => !ReferenceEquals(track, _currentTrack)
                    && !_shuffleHistory.Contains(track.Id))
                .ToArray();

            if (candidates.Length == 0)
            {
                if (_repeatMode == RepeatMode.Off)
                {
                    return null;
                }

                _shuffleHistory.Clear();
                candidates = _tracks
                    .Where(track => !ReferenceEquals(track, _currentTrack))
                    .ToArray();
            }

            return candidates[_random.Next(candidates.Length)].Id;
        }

        var targetIndex = currentIndex + direction;
        if (targetIndex < 0 || targetIndex >= _tracks.Count)
        {
            if (_repeatMode == RepeatMode.Off)
            {
                return null;
            }

            targetIndex = (targetIndex + _tracks.Count) % _tracks.Count;
        }

        return _tracks[targetIndex].Id;
    }

    private void SetPlaybackPosition(TimeSpan position)
    {
        if (position < TimeSpan.Zero)
        {
            position = TimeSpan.Zero;
        }

        if (_backend.TrySetPosition(position))
        {
            _position = position;
        }
    }

    private void StopAndClearSourceCore()
    {
        _loadVersion++;
        _sourceVersion = 0;
        _pendingTrackId = null;
        _sourceTrackId = null;
        _pendingAutoplay = false;
        _hasPendingSeek = false;
        _backend.ClearSource();
        _currentTrack = null;
        _position = TimeSpan.Zero;
        _duration = TimeSpan.Zero;
        _isPlaying = false;
        _isBusy = false;
        _backend.UpdateTransportStatus(false);
    }
}
