// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed class LibraryState
{
    public List<LibraryRoot> Roots { get; set; } = [];

    public List<TrackEntry> Tracks { get; set; } = [];
}
