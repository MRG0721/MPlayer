// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Models;

public sealed record LicenseDocument(
    string Id,
    string Title,
    string Subtitle,
    string? ResourceName = null,
    string? Header = null,
    string? InlineText = null)
{
    public override string ToString() => $"{Title} · {Subtitle}";
}
