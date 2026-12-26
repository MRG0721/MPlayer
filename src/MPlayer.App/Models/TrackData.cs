// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed record TrackData(
    string Id,
    string RootId,
    string RelativePath,
    string FilePath,
    string Title,
    string FileName,
    string Extension);
