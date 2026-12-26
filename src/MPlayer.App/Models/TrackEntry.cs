// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed class TrackEntry
{
    public string Id { get; set; } = string.Empty;

    public string RootId { get; set; } = string.Empty;

    public string RelativePath { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
}
