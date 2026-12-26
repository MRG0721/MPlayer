// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using MPlayer.Models;
using MPlayer.Services;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace MPlayer.ViewModels;

public sealed class PlayerViewModel : IDisposable
{
    private const uint CoverDecodeWidth = 384;

    private readonly DispatcherQueue _dispatcher;
    private readonly LibraryService _libraryService;
    private readonly PlaybackService _playbackService;
    private readonly PlaybackStateService _playbackStateService;
    private readonly PreferencesService _preferencesService;
    private readonly CoverCacheService _coverCacheService;
    private readonly ObservableCollection<TrackItem> _tracks = [];
    private readonly ObservableCollection<TrackItem> _filteredTracks = [];
    private readonly HashSet<string> _shuffleHistory = new(StringComparer.Ordinal);
    private readonly HashSet<string> _coverLoads = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _coverGate = new(3, 3);
    private readonly CancellationTokenSource _coverCancellation = new();

    private TrackItem? _currentTrack;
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
    private bool _transparencyEnabled = true;
    private double _volume;
    private double _volumeWheelStepPercent =
        AppPreferences.DefaultVolumeWheelStepPercent;
    private RepeatMode _repeatMode;
    private AppThemeMode _themeMode;
    private string? _accentColorHex;
    private TimeSpan _position;
    private TimeSpan _duration;
    private string _searchQuery = string.Empty;
    private DateTimeOffset _lastStateSaveAt = DateTimeOffset.MinValue;
    private bool _disposed;

    public PlayerViewModel()
    {
        _dispatcher = DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("PlayerViewModel must be created on the UI thread.");
        _libraryService = new LibraryService();
        _playbackService = new PlaybackService();
        _playbackStateService = new PlaybackStateService();
        _preferencesService = new PreferencesService();
        _coverCacheService = new CoverCacheService();

        var playbackState = _playbackStateService.Load();
        var preferences = _preferencesService.Load();
        _repeatMode = preferences.RepeatMode;
        _shuffle = preferences.Shuffle;
        _volume = Math.Clamp(preferences.Volume, 0, 1);
        _isMuted = preferences.IsMuted;
        _volumeWheelStepPercent = NormalizeVolumeWheelStepPercent(
            preferences.VolumeWheelStepPercent);
        _themeMode = preferences.ThemeMode;
        _transparencyEnabled = preferences.TransparencyEnabled;
        _accentColorHex = AccentColorPalette.NormalizeHex(preferences.AccentColorHex);
        SavedCurrentTrackId = playbackState.CurrentTrackId;
        SavedPosition = TimeSpan.FromSeconds(Math.Max(0, playbackState.PositionSeconds));

        _playbackService.Volume = _volume;
        _playbackService.IsMuted = _isMuted;

        _playbackService.MediaOpened += OnMediaOpened;
        _playbackService.MediaEnded += OnMediaEnded;
        _playbackService.MediaFailed += OnMediaFailed;
        _playbackService.PlaybackStateChanged += OnPlaybackStateChanged;
        _playbackService.PositionChanged += OnPositionChanged;
        _playbackService.DurationChanged += OnDurationChanged;
        _playbackService.NextRequested += OnSystemNextRequested;
        _playbackService.PreviousRequested += OnSystemPreviousRequested;
    }

    public event Action? StateChanged;

    public event Action? LibraryChanged;

    public event Action<UserNotification>? Notification;

    public ObservableCollection<TrackItem> FilteredTracks => _filteredTracks;

    public IReadOnlyList<TrackItem> Tracks => _tracks;

    public TrackItem? CurrentTrack => _currentTrack;

    public bool HasTracks => _tracks.Count > 0;

    public bool HasVisibleTracks => _filteredTracks.Count > 0;

    public int TrackCount => _tracks.Count;

    public int VisibleTrackCount => _filteredTracks.Count;

    public bool IsPlaying => _isPlaying;

    public bool IsBusy => _isBusy;

    public bool IsMuted => _isMuted;

    public bool Shuffle => _shuffle;

    public double Volume => _volume;

    public double VolumeWheelStepPercent => _volumeWheelStepPercent;

    public RepeatMode RepeatMode => _repeatMode;

    public AppThemeMode ThemeMode => _themeMode;

    public bool TransparencyEnabled => _transparencyEnabled;

    public string? AccentColorHex => _accentColorHex;

    public TimeSpan Position => _position;

    public TimeSpan Duration => _duration;

    public double ProgressValue => _duration > TimeSpan.Zero
        ? Math.Clamp(_position.TotalMilliseconds / _duration.TotalMilliseconds * 1000, 0, 1000)
        : 0;

    public string SearchQuery => _searchQuery;

    public string CurrentTitle => _currentTrack?.Title ?? "选择一首歌开始";

    public string CurrentMeta => _currentTrack is null
        ? "打开本地音乐文件或文件夹"
        : $"{_currentTrack.Extension} · {_currentTrack.RelativePath}";

    public string PlaybackStatusText => _currentTrack is null
        ? "准备播放"
        : _isPlaying
            ? "正在播放"
            : _isBusy
                ? "正在打开"
                : "已暂停";

    public string RepeatModeLabel => _repeatMode switch
    {
        RepeatMode.All => "列表循环",
        RepeatMode.One => "单曲循环",
        _ => "顺序播放"
    };

    public string ThemeModeLabel => _themeMode switch
    {
        AppThemeMode.Light => "浅色",
        AppThemeMode.Dark => "深色",
        _ => "跟随系统"
    };

    private string? SavedCurrentTrackId { get; }

    private TimeSpan SavedPosition { get; }

    public async Task InitializeAsync()
    {
        var restoredTracks = _libraryService.Restore();
        _tracks.Clear();
        foreach (var data in restoredTracks)
        {
            _tracks.Add(new TrackItem(data));
        }

        RebuildFilteredTracks();

        var current = _tracks.FirstOrDefault(track =>
                string.Equals(track.Id, SavedCurrentTrackId, StringComparison.Ordinal))
            ?? _tracks.FirstOrDefault();

        if (current is not null)
        {
            var startAt = string.Equals(current.Id, SavedCurrentTrackId, StringComparison.Ordinal)
                ? SavedPosition
                : TimeSpan.Zero;
            QueueCoverLoads(
                _tracks,
                current,
                allowShellFallback: false);
            await SelectTrackAsync(
                current,
                autoplay: false,
                startAt,
                allowShellFallback: false);
        }
        else
        {
            RaiseAll();
        }
    }

    public void ApplySearch(string? query)
    {
        query ??= string.Empty;
        _searchQuery = query.Trim();
        RebuildFilteredTracks();
        StateChanged?.Invoke();
    }

    public async Task<int> AddFilesAsync(IEnumerable<string> filePaths)
    {
        var addedData = _libraryService.AddFiles(filePaths);
        var addedItems = addedData.Select(data => new TrackItem(data)).ToArray();
        foreach (var item in addedItems)
        {
            _tracks.Add(item);
        }

        if (addedItems.Length == 0)
        {
            return 0;
        }

        RebuildFilteredTracks();
        QueueCoverLoads(addedItems);
        if (_currentTrack is null)
        {
            await SelectTrackAsync(_tracks[0], autoplay: false, TimeSpan.Zero);
        }
        else
        {
            StateChanged?.Invoke();
        }

        SavePlaybackState();
        return addedItems.Length;
    }

    public async Task<int> AddScannedFolderAsync(
        string folderPath,
        IReadOnlyList<string> files)
    {
        var addedData = _libraryService.AddScannedFolder(folderPath, files);
        var addedItems = addedData.Select(data => new TrackItem(data)).ToArray();
        foreach (var item in addedItems)
        {
            _tracks.Add(item);
        }

        if (addedItems.Length == 0)
        {
            return 0;
        }

        RebuildFilteredTracks();
        QueueCoverLoads(addedItems);
        if (_currentTrack is null)
        {
            await SelectTrackAsync(_tracks[0], autoplay: false, TimeSpan.Zero);
        }
        else
        {
            StateChanged?.Invoke();
        }

        SavePlaybackState();
        return addedItems.Length;
    }

    public async Task<bool> RemoveTrackAsync(string trackId)
    {
        var track = _tracks.FirstOrDefault(item =>
            string.Equals(item.Id, trackId, StringComparison.Ordinal));
        if (track is null)
        {
            return false;
        }

        var index = _tracks.IndexOf(track);
        var wasCurrent = ReferenceEquals(track, _currentTrack);
        if (!_libraryService.RemoveTrack(trackId))
        {
            return false;
        }

        _tracks.Remove(track);
        _shuffleHistory.Remove(trackId);

        if (wasCurrent)
        {
            StopAndClearSource();
        }

        RebuildFilteredTracks();
        LibraryChanged?.Invoke();
        StateChanged?.Invoke();

        if (wasCurrent && _tracks.Count > 0)
        {
            var replacement = _tracks[Math.Min(index, _tracks.Count - 1)];
            await SelectTrackAsync(replacement, autoplay: false, TimeSpan.Zero);
        }
        else
        {
            SavePlaybackState();
        }

        return true;
    }

    public void ClearLibrary()
    {
        _libraryService.ClearTracks();
        _tracks.Clear();
        _filteredTracks.Clear();
        _shuffleHistory.Clear();
        StopAndClearSource();
        SavePlaybackState();
        LibraryChanged?.Invoke();
        StateChanged?.Invoke();
    }

    public async Task SelectTrackAsync(
        TrackItem track,
        bool autoplay,
        TimeSpan? startAt = null,
        bool allowShellFallback = true)
    {
        if (!_tracks.Contains(track))
        {
            return;
        }

        var targetStart = startAt ?? TimeSpan.Zero;
        if (targetStart < TimeSpan.Zero)
        {
            targetStart = TimeSpan.Zero;
        }

        _ = EnsureCoverAsync(track, allowShellFallback);

        if (ReferenceEquals(_currentTrack, track)
            && string.Equals(_sourceTrackId, track.Id, StringComparison.Ordinal))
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
                _playbackService.Play();
            }

            SavePlaybackState();
            StateChanged?.Invoke();
            return;
        }

        var version = ++_loadVersion;
        _playbackService.Pause();
        _currentTrack = track;
        _sourceTrackId = null;
        _pendingTrackId = track.Id;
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
            var file = await StorageFile.GetFileFromPathAsync(track.FilePath);
            if (version != _loadVersion)
            {
                return;
            }

            _sourceVersion = version;
            _playbackService.SetSource(file);
            AppLog.Info($"Queued media file: {track.FileName}.");
        }
        catch (Exception exception)
        {
            if (version != _loadVersion)
            {
                return;
            }

            _isBusy = false;
            _pendingTrackId = null;
            _pendingAutoplay = false;
            _hasPendingSeek = false;
            AppLog.Error($"Unable to open media file: {track.FilePath}", exception);
            Notification?.Invoke(new UserNotification(
                $"无法打开《{track.Title}》，文件可能已被移动或删除。",
                IsError: true));
            StateChanged?.Invoke();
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

        if (_playbackService.PlaybackState == MediaPlaybackState.Playing)
        {
            _playbackService.Pause();
            return;
        }

        if (_duration > TimeSpan.Zero
            && _position >= _duration - TimeSpan.FromMilliseconds(100))
        {
            SetPlaybackPosition(TimeSpan.Zero);
        }

        _playbackService.Play();
    }

    public async Task PlayAllAsync()
    {
        if (_tracks.Count == 0)
        {
            return;
        }

        await SelectTrackAsync(_tracks[0], autoplay: true, TimeSpan.Zero);
    }

    public async Task NextAsync(bool showEndMessage = false)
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

        var nextId = GetAdjacentTrackId(1, fromEnded: false);
        if (nextId is null)
        {
            if (showEndMessage)
            {
                Notification?.Invoke(new UserNotification("已经到达队列末尾"));
            }

            return;
        }

        if (_shuffle)
        {
            _shuffleHistory.Add(_currentTrack.Id);
        }

        var nextTrack = _tracks.First(track =>
            string.Equals(track.Id, nextId, StringComparison.Ordinal));
        await SelectTrackAsync(nextTrack, autoplay: true, TimeSpan.Zero);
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
            SavePlaybackState();
            return;
        }

        var previousId = GetAdjacentTrackId(-1, fromEnded: false);
        if (previousId is null)
        {
            SetPlaybackPosition(TimeSpan.Zero);
            return;
        }

        _shuffleHistory.Remove(previousId);
        var previousTrack = _tracks.First(track =>
            string.Equals(track.Id, previousId, StringComparison.Ordinal));
        await SelectTrackAsync(previousTrack, autoplay: true, TimeSpan.Zero);
    }

    public void SeekToFraction(double fraction)
    {
        if (_duration <= TimeSpan.Zero
            || _currentTrack is null
            || !string.Equals(_sourceTrackId, _currentTrack.Id, StringComparison.Ordinal))
        {
            return;
        }

        var clamped = Math.Clamp(fraction, 0, 1);
        var target = TimeSpan.FromTicks((long)(_duration.Ticks * clamped));
        SetPlaybackPosition(target);
        if (DateTimeOffset.UtcNow - _lastStateSaveAt >= TimeSpan.FromMilliseconds(350))
        {
            SavePlaybackState();
        }

        StateChanged?.Invoke();
    }

    public void SeekBy(TimeSpan delta)
    {
        if (_duration <= TimeSpan.Zero)
        {
            return;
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
        SavePlaybackState();
        StateChanged?.Invoke();
    }

    public void SetVolume(double value)
    {
        var clamped = Math.Clamp(value, 0, 1);
        _volume = clamped;
        _isMuted = false;
        _playbackService.Volume = clamped;
        _playbackService.IsMuted = false;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void SetVolumeWheelStepPercent(double value)
    {
        var normalized = NormalizeVolumeWheelStepPercent(value);
        if (Math.Abs(_volumeWheelStepPercent - normalized) < 0.000001)
        {
            return;
        }

        _volumeWheelStepPercent = normalized;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void ToggleMute()
    {
        _isMuted = !_isMuted;
        _playbackService.IsMuted = _isMuted;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void ToggleShuffle()
    {
        _shuffle = !_shuffle;
        _shuffleHistory.Clear();
        SavePreferences();
        StateChanged?.Invoke();
        Notification?.Invoke(new UserNotification(
            _shuffle ? "已开启随机播放" : "已关闭随机播放"));
    }

    public void CycleRepeatMode()
    {
        _repeatMode = _repeatMode switch
        {
            RepeatMode.All => RepeatMode.One,
            RepeatMode.One => RepeatMode.Off,
            _ => RepeatMode.All
        };

        SavePreferences();
        StateChanged?.Invoke();
        Notification?.Invoke(new UserNotification(RepeatModeLabel));
    }

    public void SetThemeMode(AppThemeMode mode)
    {
        if (_themeMode == mode)
        {
            return;
        }

        _themeMode = mode;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void SetTransparencyEnabled(bool enabled)
    {
        if (_transparencyEnabled == enabled)
        {
            return;
        }

        _transparencyEnabled = enabled;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void SetAccentColor(string? colorHex)
    {
        var normalized = AccentColorPalette.NormalizeHex(colorHex);
        if (string.Equals(_accentColorHex, normalized, StringComparison.Ordinal))
        {
            return;
        }

        _accentColorHex = normalized;
        SavePreferences();
        StateChanged?.Invoke();
    }

    public void SavePlaybackState()
    {
        if (_disposed)
        {
            return;
        }

        _playbackStateService.Save(new AppPlaybackState
        {
            CurrentTrackId = _currentTrack?.Id,
            PositionSeconds = Math.Max(0, _position.TotalSeconds)
        });
        _lastStateSaveAt = DateTimeOffset.UtcNow;
    }

    public void SavePreferences()
    {
        if (_disposed)
        {
            return;
        }

        _preferencesService.Save(new AppPreferences
        {
            RepeatMode = _repeatMode,
            Shuffle = _shuffle,
            Volume = _volume,
            IsMuted = _isMuted,
            VolumeWheelStepPercent = _volumeWheelStepPercent,
            ThemeMode = _themeMode,
            TransparencyEnabled = _transparencyEnabled,
            AccentColorHex = _accentColorHex
        });
    }

    public void SaveState()
    {
        SavePlaybackState();
        SavePreferences();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _loadVersion++;
        _coverCancellation.Cancel();
        SaveState();
        _disposed = true;
        _playbackService.Dispose();
    }

    private void RebuildFilteredTracks()
    {
        IEnumerable<TrackItem> matches = _tracks;
        if (!string.IsNullOrWhiteSpace(_searchQuery))
        {
            matches = matches.Where(track =>
                track.Title.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)
                || track.FileName.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)
                || track.RelativePath.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase)
                || track.Extension.Contains(_searchQuery, StringComparison.OrdinalIgnoreCase));
        }

        _filteredTracks.Clear();
        foreach (var track in matches)
        {
            _filteredTracks.Add(track);
        }

        LibraryChanged?.Invoke();
    }

    private static double NormalizeVolumeWheelStepPercent(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return AppPreferences.DefaultVolumeWheelStepPercent;
        }

        return Math.Clamp(
            value,
            AppPreferences.MinimumVolumeWheelStepPercent,
            AppPreferences.MaximumVolumeWheelStepPercent);
    }

    private async void OnMediaOpened()
    {
        if (_disposed)
        {
            return;
        }

        _dispatcher.TryEnqueue(() =>
        {
            if (_disposed
                || _sourceVersion != _loadVersion
                || _currentTrack is null
                || !string.Equals(_pendingTrackId, _currentTrack.Id, StringComparison.Ordinal))
            {
                return;
            }

            _sourceTrackId = _currentTrack.Id;
            _isBusy = false;

            var duration = _playbackService.Duration;
            _duration = duration > TimeSpan.Zero && duration != TimeSpan.MaxValue
                ? duration
                : TimeSpan.Zero;
            _currentTrack.SetDuration(_duration);

            _playbackService.UpdateMetadata(_currentTrack);
            _ = EnsureCoverAsync(_currentTrack, allowShellFallback: false);

            if (_hasPendingSeek)
            {
                var target = _pendingSeek;
                if (_duration > TimeSpan.Zero && target >= _duration)
                {
                    target = TimeSpan.FromTicks(Math.Max(0, _duration.Ticks - TimeSpan.FromMilliseconds(50).Ticks));
                }

                SetPlaybackPosition(target);
                _hasPendingSeek = false;
            }

            if (_pendingAutoplay)
            {
                _pendingAutoplay = false;
                _playbackService.Play();
            }

            StateChanged?.Invoke();
        });
    }

    private void OnMediaEnded()
    {
        if (_disposed || _handlingMediaEnded)
        {
            return;
        }

        _handlingMediaEnded = true;
        _dispatcher.TryEnqueue(() => _ = HandleMediaEndedAsync());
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
                _playbackService.Play();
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
            _playbackService.UpdateTransportStatus(false);
            SavePlaybackState();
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

        _dispatcher.TryEnqueue(() =>
        {
            if (_disposed)
            {
                return;
            }

            _isPlaying = false;
            _isBusy = false;
            _pendingAutoplay = false;
            _hasPendingSeek = false;
            StateChanged?.Invoke();
            Notification?.Invoke(new UserNotification(
                $"无法播放《{CurrentTitle}》，当前文件格式不受支持或文件已损坏。",
                IsError: true));
            AppLog.Info($"Playback failure surfaced to UI: {message}");
        });
    }

    private void OnPlaybackStateChanged(MediaPlaybackState playbackState)
    {
        if (_disposed)
        {
            return;
        }

        _dispatcher.TryEnqueue(() =>
        {
            if (_disposed)
            {
                return;
            }

            var isPlaying = playbackState == MediaPlaybackState.Playing;
            if (_isPlaying == isPlaying)
            {
                return;
            }

            _isPlaying = isPlaying;
            _playbackService.UpdateTransportStatus(isPlaying);
            if (!isPlaying)
            {
                SavePlaybackState();
            }

            StateChanged?.Invoke();
        });
    }

    private void OnPositionChanged(TimeSpan position)
    {
        if (_disposed)
        {
            return;
        }

        _dispatcher.TryEnqueue(() =>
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

            if (DateTimeOffset.UtcNow - _lastStateSaveAt >= TimeSpan.FromSeconds(5))
            {
                SavePlaybackState();
            }

            StateChanged?.Invoke();
        });
    }

    private void OnDurationChanged(TimeSpan duration)
    {
        if (_disposed)
        {
            return;
        }

        _dispatcher.TryEnqueue(() =>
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
            _currentTrack.SetDuration(duration);
            StateChanged?.Invoke();
        });
    }

    private void OnSystemNextRequested()
    {
        if (!_disposed)
        {
            _dispatcher.TryEnqueue(() => _ = NextAsync());
        }
    }

    private void OnSystemPreviousRequested()
    {
        if (!_disposed)
        {
            _dispatcher.TryEnqueue(() => _ = PreviousAsync());
        }
    }

    private string? GetAdjacentTrackId(int direction, bool fromEnded)
    {
        if (_tracks.Count == 0)
        {
            return null;
        }

        var currentIndex = _currentTrack is null ? 0 : Math.Max(0, _tracks.IndexOf(_currentTrack));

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

            return candidates[Random.Shared.Next(candidates.Length)].Id;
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

        try
        {
            _playbackService.Position = position;
            _position = position;
        }
        catch (Exception exception)
        {
            AppLog.Error("Unable to seek media.", exception);
        }
    }

    private void StopAndClearSource()
    {
        _loadVersion++;
        _sourceVersion = 0;
        _pendingTrackId = null;
        _sourceTrackId = null;
        _pendingAutoplay = false;
        _hasPendingSeek = false;
        _playbackService.ClearSource();
        _currentTrack = null;
        _position = TimeSpan.Zero;
        _duration = TimeSpan.Zero;
        _isPlaying = false;
        _isBusy = false;
        _playbackService.UpdateTransportStatus(false);
    }

    private void RaiseAll()
    {
        LibraryChanged?.Invoke();
        StateChanged?.Invoke();
    }

    private void QueueCoverLoads(
        IEnumerable<TrackItem> tracks,
        TrackItem? priorityTrack = null,
        bool allowShellFallback = true)
    {
        if (priorityTrack is not null)
        {
            _ = EnsureCoverAsync(priorityTrack, allowShellFallback);
        }

        foreach (var track in tracks)
        {
            if (!ReferenceEquals(track, priorityTrack))
            {
                _ = EnsureCoverAsync(track, allowShellFallback);
            }
        }
    }

    private async Task EnsureCoverAsync(
        TrackItem track,
        bool allowShellFallback = true)
    {
        if (_disposed
            || track.HasCover
            || !_coverLoads.Add(track.Id))
        {
            return;
        }

        var cancellationToken = _coverCancellation.Token;
        try
        {
            await _coverGate.WaitAsync(cancellationToken);
            try
            {
                if (_disposed
                    || cancellationToken.IsCancellationRequested
                    || track.HasCover
                    || !_tracks.Contains(track))
                {
                    return;
                }

                var cachedCover = await TryLoadCachedCoverAsync(
                    track,
                    cancellationToken);
                if (cachedCover is not null)
                {
                    if (_disposed
                        || cancellationToken.IsCancellationRequested
                        || !_tracks.Contains(track))
                    {
                        return;
                    }

                    track.SetCover(cachedCover);
                    AppLog.Info($"Loaded cached cover for {track.FileName}.");
                    if (ReferenceEquals(track, _currentTrack))
                    {
                        StateChanged?.Invoke();
                    }

                    return;
                }

                if (!allowShellFallback)
                {
                    return;
                }

                var file = await StorageFile.GetFileFromPathAsync(track.FilePath);
                var thumbnail = await file.GetThumbnailAsync(
                    ThumbnailMode.MusicView,
                    CoverDecodeWidth,
                    ThumbnailOptions.ResizeThumbnail);

                if (thumbnail is null
                    || thumbnail.Type != ThumbnailType.Image
                    || thumbnail.Size == 0)
                {
                    return;
                }

                using (thumbnail)
                {
                    thumbnail.Seek(0);
                    var bitmap = new BitmapImage
                    {
                        DecodePixelWidth = (int)CoverDecodeWidth
                    };
                    await bitmap.SetSourceAsync(thumbnail);

                    if (_disposed
                        || cancellationToken.IsCancellationRequested
                        || !_tracks.Contains(track))
                    {
                        return;
                    }

                    await _coverCacheService.SaveThumbnailAsync(
                        track.Id,
                        thumbnail,
                        cancellationToken);
                    track.SetCover(bitmap);
                    AppLog.Info($"Loaded cover for {track.FileName}.");
                    if (ReferenceEquals(track, _currentTrack))
                    {
                        StateChanged?.Invoke();
                    }
                }
            }
            finally
            {
                _coverGate.Release();
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            AppLog.Error($"Unable to load cover for {track.FileName}.", exception);
        }
        finally
        {
            _coverLoads.Remove(track.Id);
        }
    }

    private async Task<BitmapImage?> TryLoadCachedCoverAsync(
        TrackItem track,
        CancellationToken cancellationToken)
    {
        if (!_coverCacheService.TryGetExistingPath(track.Id, out var cachePath))
        {
            return null;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var file = await StorageFile.GetFileFromPathAsync(cachePath);
            using var stream = await file.OpenReadAsync();
            cancellationToken.ThrowIfCancellationRequested();
            var bitmap = new BitmapImage
            {
                DecodePixelWidth = (int)CoverDecodeWidth
            };
            await bitmap.SetSourceAsync(stream);
            return bitmap;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            AppLog.Error($"Unable to load cached cover for {track.FileName}.", exception);
            return null;
        }
    }
}
