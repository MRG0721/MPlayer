// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Engine;

public interface IPlaybackBackend : IDisposable
{
    event Action? MediaOpened;

    event Action? MediaEnded;

    event Action<string>? MediaFailed;

    event Action<PlaybackBackendState>? PlaybackStateChanged;

    event Action<TimeSpan>? PositionChanged;

    event Action<TimeSpan>? DurationChanged;

    event Action? NextRequested;

    event Action? PreviousRequested;

    PlaybackBackendState PlaybackState { get; }

    TimeSpan Duration { get; }

    double Volume { get; set; }

    bool IsMuted { get; set; }

    Task SetSourceAsync(string filePath);

    bool TrySetPosition(TimeSpan position);

    void ClearSource();

    void Play();

    void Pause();

    void UpdateMetadata(TrackData track);

    void UpdateTransportStatus(bool isPlaying);
}
