// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Collections.ObjectModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Media.Imaging;
using MPlayer.Engine;
using MPlayer.Models;
using MPlayer.Services;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace MPlayer.ViewModels;

public sealed class PlayerViewModel : IDisposable
{
    private const uint CoverDecodeWidth = 384;

    private readonly LibraryService _libraryService;
    private readonly PlaybackEngine _playbackEngine;
    private readonly PlaybackStateService _playbackStateService;
    private readonly PreferencesService _preferencesService;
    private readonly CoverCacheService _coverCacheService;
    private readonly ObservableCollection<TrackItem> _tracks = [];
    private readonly ObservableCollection<TrackItem> _filteredTracks = [];
    private readonly HashSet<string> _coverLoads = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _coverGate = new(3, 3);
    private readonly CancellationTokenSource _coverCancellation = new();

    private TrackItem? _currentTrack;
    private bool _transparencyEnabled = true;
    private double _volumeWheelStepPercent =
        AppPreferences.DefaultVolumeWheelStepPercent;
    private AppThemeMode _themeMode;
    private string? _accentColorHex;
    private string _searchQuery = string.Empty;
    private DateTimeOffset _lastStateSaveAt = DateTimeOffset.MinValue;
    private bool _disposed;

    public PlayerViewModel()
    {
        var dispatcher = DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("PlayerViewModel must be created on the UI thread.");
        _libraryService = new LibraryService();
        _playbackStateService = new PlaybackStateService();
        _preferencesService = new PreferencesService();
        _coverCacheService = new CoverCacheService();

        var playbackState = _playbackStateService.Load();
        var preferences = _preferencesService.Load();
        var playbackBackend = new PlaybackService(dispatcher);
        _playbackEngine = new PlaybackEngine(
            playbackBackend,
            Math.Clamp(preferences.Volume, 0, 1),
            preferences.IsMuted,
            preferences.Shuffle,
            preferences.RepeatMode);
        _volumeWheelStepPercent = NormalizeVolumeWheelStepPercent(
            preferences.VolumeWheelStepPercent);
        _themeMode = preferences.ThemeMode;
        _transparencyEnabled = preferences.TransparencyEnabled;
        _accentColorHex = AccentColorPalette.NormalizeHex(preferences.AccentColorHex);
        SavedCurrentTrackId = playbackState.CurrentTrackId;
        SavedPosition = TimeSpan.FromSeconds(Math.Max(0, playbackState.PositionSeconds));

        _playbackEngine.StateChanged += OnPlaybackEngineStateChanged;
        _playbackEngine.StateSaveRequested += OnPlaybackEngineStateSaveRequested;
        _playbackEngine.PlayingChanged += OnPlaybackEnginePlayingChanged;
        _playbackEngine.PositionUpdated += OnPlaybackEnginePositionUpdated;
        _playbackEngine.TrackOpened += OnPlaybackEngineTrackOpened;
        _playbackEngine.DurationUpdated += OnPlaybackEngineDurationUpdated;
        _playbackEngine.OpenFailed += OnPlaybackEngineOpenFailed;
        _playbackEngine.PlaybackFailed += OnPlaybackEnginePlaybackFailed;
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

    public bool IsPlaying => _playbackEngine.IsPlaying;

    public bool IsBusy => _playbackEngine.IsBusy;

    public bool IsMuted => _playbackEngine.IsMuted;

    public bool Shuffle => _playbackEngine.Shuffle;

    public double Volume => _playbackEngine.Volume;

    public double VolumeWheelStepPercent => _volumeWheelStepPercent;

    public RepeatMode RepeatMode => _playbackEngine.RepeatMode;

    public AppThemeMode ThemeMode => _themeMode;

    public bool TransparencyEnabled => _transparencyEnabled;

    public string? AccentColorHex => _accentColorHex;

    public TimeSpan Position => _playbackEngine.Position;

    public TimeSpan Duration => _playbackEngine.Duration;

    public double ProgressValue => _playbackEngine.ProgressValue;

    public string SearchQuery => _searchQuery;

    public string CurrentTitle => _currentTrack?.Title ?? "选择一首歌开始";

    public string CurrentMeta => _currentTrack is null
        ? "打开本地音乐文件或文件夹"
        : $"{_currentTrack.Extension} · {_currentTrack.RelativePath}";

    public string PlaybackStatusText => _currentTrack is null
        ? "准备播放"
        : IsPlaying
            ? "正在播放"
            : IsBusy
                ? "正在打开"
                : "已暂停";

    public string RepeatModeLabel => RepeatMode switch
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
        SyncPlaybackQueue();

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
        SyncPlaybackQueue();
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
        SyncPlaybackQueue();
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
        SyncPlaybackQueue();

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
        _playbackEngine.ClearQueue();
        SavePlaybackState();
        LibraryChanged?.Invoke();
        StateChanged?.Invoke();
    }

    private void SyncPlaybackQueue()
    {
        _playbackEngine.SetQueue(
            _tracks.Select(track => track.Data).ToArray());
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
        _ = EnsureCoverAsync(track, allowShellFallback);
        await _playbackEngine.SelectTrackAsync(
            track.Data,
            autoplay,
            targetStart);
    }

    public async Task TogglePlayPauseAsync()
    {
        await _playbackEngine.TogglePlayPauseAsync();
    }

    public async Task PlayAllAsync()
    {
        await _playbackEngine.PlayAllAsync();
    }

    public async Task NextAsync(bool showEndMessage = false)
    {
        if (_tracks.Count == 0)
        {
            return;
        }

        var moved = await _playbackEngine.NextAsync();
        if (!moved && showEndMessage)
        {
            Notification?.Invoke(new UserNotification("已经到达队列末尾"));
        }
    }

    public async Task PreviousAsync()
    {
        await _playbackEngine.PreviousAsync();
    }

    public void SeekToFraction(double fraction)
    {
        if (!_playbackEngine.SeekToFraction(fraction))
        {
            return;
        }

        if (DateTimeOffset.UtcNow - _lastStateSaveAt >= TimeSpan.FromMilliseconds(350))
        {
            SavePlaybackState();
        }
    }

    public void SeekBy(TimeSpan delta)
    {
        if (_playbackEngine.SeekBy(delta))
        {
            SavePlaybackState();
        }
    }

    public void SetVolume(double value)
    {
        _playbackEngine.SetVolume(value);
        SavePreferences();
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
        _playbackEngine.ToggleMute();
        SavePreferences();
    }

    public void ToggleShuffle()
    {
        _playbackEngine.ToggleShuffle();
        SavePreferences();
        Notification?.Invoke(new UserNotification(
            Shuffle ? "已开启随机播放" : "已关闭随机播放"));
    }

    public void CycleRepeatMode()
    {
        _playbackEngine.CycleRepeatMode();
        SavePreferences();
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
            CurrentTrackId = _playbackEngine.CurrentTrack?.Id,
            PositionSeconds = Math.Max(0, _playbackEngine.Position.TotalSeconds)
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
            RepeatMode = _playbackEngine.RepeatMode,
            Shuffle = _playbackEngine.Shuffle,
            Volume = _playbackEngine.Volume,
            IsMuted = _playbackEngine.IsMuted,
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

        _coverCancellation.Cancel();
        SaveState();
        _disposed = true;
        _playbackEngine.Dispose();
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

    private void OnPlaybackEngineStateChanged()
    {
        if (_disposed)
        {
            return;
        }

        SynchronizeCurrentTrack();
        StateChanged?.Invoke();
    }

    private void OnPlaybackEngineStateSaveRequested()
    {
        if (!_disposed)
        {
            SavePlaybackState();
        }
    }

    private void OnPlaybackEnginePlayingChanged(bool isPlaying)
    {
        if (!_disposed && !isPlaying)
        {
            SavePlaybackState();
        }
    }

    private void OnPlaybackEnginePositionUpdated(TimeSpan position)
    {
        if (_disposed)
        {
            return;
        }

        if (DateTimeOffset.UtcNow - _lastStateSaveAt >= TimeSpan.FromSeconds(5))
        {
            SavePlaybackState();
        }
    }

    private void OnPlaybackEngineTrackOpened(TrackData data, TimeSpan duration)
    {
        if (_disposed)
        {
            return;
        }

        var track = FindTrackItem(data.Id);
        if (track is not null)
        {
            track.SetDuration(duration);
            _ = EnsureCoverAsync(track, allowShellFallback: false);
        }
    }

    private void OnPlaybackEngineDurationUpdated(
        TrackData data,
        TimeSpan duration)
    {
        if (_disposed)
        {
            return;
        }

        FindTrackItem(data.Id)?.SetDuration(duration);
    }

    private void OnPlaybackEngineOpenFailed(
        TrackData track,
        Exception exception)
    {
        if (_disposed)
        {
            return;
        }

        AppLog.Error($"Unable to open media file: {track.FilePath}", exception);
        Notification?.Invoke(new UserNotification(
            $"无法打开《{track.Title}》，文件可能已被移动或删除。",
            IsError: true));
    }

    private void OnPlaybackEnginePlaybackFailed(
        string message,
        TrackData? track)
    {
        if (_disposed)
        {
            return;
        }

        var title = track?.Title ?? CurrentTitle;
        Notification?.Invoke(new UserNotification(
            $"无法播放《{title}》，当前文件格式不受支持或文件已损坏。",
            IsError: true));
        AppLog.Info($"Playback failure surfaced to UI: {message}");
    }

    private void SynchronizeCurrentTrack()
    {
        var currentId = _playbackEngine.CurrentTrack?.Id;
        if (string.Equals(_currentTrack?.Id, currentId, StringComparison.Ordinal))
        {
            return;
        }

        _currentTrack = currentId is null
            ? null
            : FindTrackItem(currentId);
    }

    private TrackItem? FindTrackItem(string trackId)
    {
        return _tracks.FirstOrDefault(track =>
            string.Equals(track.Id, trackId, StringComparison.Ordinal));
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
