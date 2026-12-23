// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed class LibraryState
{
    public List<LibraryRoot> Roots { get; set; } = [];

    public List<TrackEntry> Tracks { get; set; } = [];
}

public sealed class LibraryRoot
{
    public string Id { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;
}

public sealed class TrackEntry
{
    public string Id { get; set; } = string.Empty;

    public string RootId { get; set; } = string.Empty;

    public string RelativePath { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
}

public sealed record TrackData(
    string Id,
    string RootId,
    string RelativePath,
    string FilePath,
    string Title,
    string FileName,
    string Extension);
