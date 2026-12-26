// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Globalization;
using Windows.UI;

namespace MPlayer.Models;

public static class AccentColorPalette
{
    private static readonly (string Name, string Hex)[] _presets =
    [
        ("黄金色", "#FFB900"),
        ("金色", "#FF8C00"),
        ("亮橙黄色", "#F7630C"),
        ("深橙黄色", "#CA5010"),
        ("铁锈色", "#DA3B01"),
        ("浅铁锈色", "#EF6950"),
        ("砖红色", "#D13438"),
        ("中等红色", "#FF4343"),
        ("浅红色", "#E74856"),
        ("红色", "#E81123"),
        ("亮玫红", "#EA005E"),
        ("玫瑰红", "#C30052"),
        ("浅紫红色", "#E3008C"),
        ("玫红色", "#BF0077"),
        ("浅兰花紫", "#C239B3"),
        ("兰花紫色", "#9A0089"),
        ("蓝色", "#0078D4"),
        ("深蓝色", "#0063B1"),
        ("紫影色", "#8E8CD8"),
        ("深紫影色", "#6B69D6"),
        ("柔和彩虹色", "#8764B8"),
        ("鸢尾花色", "#744DA9"),
        ("浅紫红色", "#B146C2"),
        ("紫红色", "#881798"),
        ("亮酷蓝色", "#0099BC"),
        ("酷蓝色", "#2D7D9A"),
        ("海沫绿", "#00B7C3"),
        ("蓝绿色", "#038387"),
        ("浅薄荷色", "#00B294"),
        ("深薄荷色", "#018574"),
        ("浅绿色", "#00CC6A"),
        ("运动绿", "#10893E"),
        ("灰色", "#7A7574"),
        ("灰棕色", "#5D5A58"),
        ("钢蓝色", "#68768A"),
        ("金属蓝色", "#515C6B")
    ];

    public static IReadOnlyList<AccentColorOption> CreatePresetOptions()
    {
        var options = new List<AccentColorOption>(_presets.Length);
        foreach (var (name, hex) in _presets)
        {
            if (!TryParseHex(hex, out var color))
            {
                continue;
            }

            var normalized = NormalizeHex(hex)!;
            options.Add(new AccentColorOption(normalized, name, normalized, color));
        }

        return options;
    }

    public static bool TryParseHex(string? value, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var hex = value.Trim().TrimStart('#');
        if (hex.Length != 6
            || !uint.TryParse(
                hex,
                NumberStyles.HexNumber,
                CultureInfo.InvariantCulture,
                out var rgb))
        {
            return false;
        }

        color = Color.FromArgb(
            255,
            (byte)(rgb >> 16),
            (byte)(rgb >> 8),
            (byte)rgb);
        return true;
    }

    public static string? NormalizeHex(string? value)
    {
        if (!TryParseHex(value, out var color))
        {
            return null;
        }

        return $"#{color.R:X2}{color.G:X2}{color.B:X2}";
    }
}
