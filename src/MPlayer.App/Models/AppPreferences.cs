// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using MPlayer.Engine;

namespace MPlayer.Models;

public sealed class AppPreferences
{
    public const double DefaultVolumeWheelStepPercent = 2;

    public const double MinimumVolumeWheelStepPercent = 0;

    public const double MaximumVolumeWheelStepPercent = 100;

    public RepeatMode RepeatMode { get; set; } = RepeatMode.All;

    public bool Shuffle { get; set; }

    public double Volume { get; set; } = 0.8;

    public bool IsMuted { get; set; }

    public double VolumeWheelStepPercent { get; set; } =
        DefaultVolumeWheelStepPercent;

    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;

    public bool TransparencyEnabled { get; set; } = true;

    public string? AccentColorHex { get; set; }
}
