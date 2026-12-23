// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using MPlayer.Models;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;

namespace MPlayer.Services;

public sealed class PlaybackService : IDisposable
{
    private readonly MediaPlayer _player;

    public PlaybackService()
    {
        _player = new MediaPlayer
        {
            AutoPlay = false
        };

        _player.MediaOpened += (_, _) =>
        {
            AppLog.Info($"Media opened. Duration={_player.PlaybackSession.NaturalDuration}.");
            MediaOpened?.Invoke();
        };
        _player.MediaEnded += (_, _) =>
        {
            AppLog.Info("Media ended.");
            MediaEnded?.Invoke();
        };
        _player.MediaFailed += (_, args) =>
        {
            var message = string.IsNullOrWhiteSpace(args.ErrorMessage)
                ? args.Error.ToString()
                : args.ErrorMessage;
            AppLog.Info($"Media failed. Error={message}");
            MediaFailed?.Invoke(message);
        };
        _player.PlaybackSession.PlaybackStateChanged += (_, _) =>
            PlaybackStateChanged?.Invoke(_player.PlaybackSession.PlaybackState);
        _player.PlaybackSession.PositionChanged += (_, _) =>
            PositionChanged?.Invoke(_player.PlaybackSession.Position);
        _player.PlaybackSession.NaturalDurationChanged += (_, _) =>
            DurationChanged?.Invoke(_player.PlaybackSession.NaturalDuration);

        _player.CommandManager.NextReceived += (_, args) =>
        {
            args.Handled = true;
            NextRequested?.Invoke();
        };
        _player.CommandManager.PreviousReceived += (_, args) =>
        {
            args.Handled = true;
            PreviousRequested?.Invoke();
        };
    }

    public event Action? MediaOpened;

    public event Action? MediaEnded;

    public event Action<string>? MediaFailed;

    public event Action<MediaPlaybackState>? PlaybackStateChanged;

    public event Action<TimeSpan>? PositionChanged;

    public event Action<TimeSpan>? DurationChanged;

    public event Action? NextRequested;

    public event Action? PreviousRequested;

    public MediaPlaybackState PlaybackState => _player.PlaybackSession.PlaybackState;

    public TimeSpan Position
    {
        get => _player.PlaybackSession.Position;
        set => _player.PlaybackSession.Position = value;
    }

    public TimeSpan Duration => _player.PlaybackSession.NaturalDuration;

    public double Volume
    {
        get => _player.Volume;
        set => _player.Volume = Math.Clamp(value, 0, 1);
    }

    public bool IsMuted
    {
        get => _player.IsMuted;
        set => _player.IsMuted = value;
    }

    public void SetSource(StorageFile file)
    {
        _player.Source = MediaSource.CreateFromStorageFile(file);
    }

    public void ClearSource()
    {
        _player.Pause();
        _player.Source = null;
    }

    public void Play() => _player.Play();

    public void Pause() => _player.Pause();

    public void UpdateMetadata(TrackItem track)
    {
        try
        {
            var controls = _player.SystemMediaTransportControls;
            controls.IsEnabled = true;
            controls.DisplayUpdater.Type = MediaPlaybackType.Music;
            controls.DisplayUpdater.MusicProperties.Title = track.Title;
            controls.DisplayUpdater.MusicProperties.Artist = "本地音乐";
            controls.DisplayUpdater.MusicProperties.AlbumTitle = track.Extension;
            controls.DisplayUpdater.Update();
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to update system media metadata.", exception);
        }
    }

    public void UpdateTransportStatus(bool isPlaying)
    {
        try
        {
            _player.SystemMediaTransportControls.PlaybackStatus = isPlaying
                ? MediaPlaybackStatus.Playing
                : MediaPlaybackStatus.Paused;
        }
        catch
        {
            // System transport controls are optional on downlevel systems.
        }
    }

    public void Dispose()
    {
        _player.Dispose();
    }
}
