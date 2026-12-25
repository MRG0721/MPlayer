// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public enum RepeatMode
{
    All,
    One,
    Off
}

public enum AppThemeMode
{
    System,
    Light,
    Dark
}

public sealed class AppPlaybackState
{
    public string? CurrentTrackId { get; set; }

    public double PositionSeconds { get; set; }

    public RepeatMode RepeatMode { get; set; } = RepeatMode.All;

    public bool Shuffle { get; set; }

    public double Volume { get; set; } = 0.8;

    public bool IsMuted { get; set; }

    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;

    public bool TransparencyEnabled { get; set; } = true;

    public string? AccentColorHex { get; set; }
}

public sealed record UserNotification(string Message, bool IsError = false);
