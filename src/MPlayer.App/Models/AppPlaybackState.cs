// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed class AppPlaybackState
{
    public string? CurrentTrackId { get; set; }

    public double PositionSeconds { get; set; }
}
