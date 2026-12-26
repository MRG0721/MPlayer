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
}

public sealed record UserNotification(string Message, bool IsError = false);
