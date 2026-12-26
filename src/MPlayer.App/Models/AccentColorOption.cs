// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace MPlayer.Models;

public sealed class AccentColorOption : INotifyPropertyChanged
{
    private bool _isSelected;

    public AccentColorOption(
        string id,
        string name,
        string colorHex,
        Color color)
    {
        Id = id;
        Name = name;
        ColorHex = colorHex;
        SwatchBrush = new SolidColorBrush(color);
        CheckBrush = new SolidColorBrush(GetCheckColor(color));
    }

    public string Id { get; }

    public string Name { get; }

    public string ColorHex { get; }

    public SolidColorBrush SwatchBrush { get; }

    public SolidColorBrush CheckBrush { get; }

    public Visibility SelectedVisibility =>
        _isSelected ? Visibility.Visible : Visibility.Collapsed;

    public event PropertyChangedEventHandler? PropertyChanged;

    public void SetSelected(bool isSelected)
    {
        if (_isSelected == isSelected)
        {
            return;
        }

        _isSelected = isSelected;
        OnPropertyChanged(nameof(SelectedVisibility));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static Color GetCheckColor(Color color)
    {
        var luminance =
            (0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B) / 255;
        return luminance > 0.6
            ? Color.FromArgb(255, 0, 0, 0)
            : Color.FromArgb(255, 255, 255, 255);
    }
}
