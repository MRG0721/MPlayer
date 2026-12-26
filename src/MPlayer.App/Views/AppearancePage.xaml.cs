// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MPlayer.Models;
using Windows.UI;

namespace MPlayer.Views;

public sealed partial class AppearancePage : UserControl
{
    private readonly IReadOnlyList<AccentColorOption> _accentOptions;
    private bool _updatingUi;
    private AppThemeMode _themeMode = AppThemeMode.System;
    private bool _transparencyEnabled = true;

    public AppearancePage()
    {
        InitializeComponent();
        _accentOptions = AccentColorPalette.CreatePresetOptions();
        AccentColorItemsControl.ItemsSource = _accentOptions;
    }

    public event Action? BackRequested;

    public event Action<AppThemeMode>? ThemeModeSelected;

    public event Action<bool>? TransparencyChanged;

    public event Action<string?, string?>? AccentColorSelected;

    public void UpdateState(
        AppThemeMode themeMode,
        bool transparencyEnabled,
        bool systemTransparencyEnabled,
        string? accentColorHex)
    {
        _updatingUi = true;
        try
        {
            _themeMode = themeMode;
            _transparencyEnabled = transparencyEnabled;

            ThemeModeComboBox.SelectedIndex = themeMode switch
            {
                AppThemeMode.Dark => 1,
                AppThemeMode.Light => 2,
                _ => 0
            };

            TransparencyToggleSwitch.IsEnabled = systemTransparencyEnabled;
            TransparencyToggleSwitch.IsOn =
                systemTransparencyEnabled && transparencyEnabled;

            var normalizedAccent = AccentColorPalette.NormalizeHex(accentColorHex);
            SystemAccentButton.IsChecked = normalizedAccent is null;
            var selectedName = string.Empty;
            foreach (var option in _accentOptions)
            {
                var selected = normalizedAccent is not null
                    && string.Equals(
                        option.ColorHex,
                        normalizedAccent,
                        StringComparison.OrdinalIgnoreCase);
                option.SetSelected(selected);
                if (selected)
                {
                    selectedName = option.Name;
                }
            }

            AccentColorSelectionText.Text = normalizedAccent is null
                ? "当前：跟随系统"
                : string.IsNullOrEmpty(selectedName)
                    ? $"当前：{normalizedAccent}"
                    : $"当前：{selectedName}";
        }
        finally
        {
            _updatingUi = false;
        }
    }

    public void SetSystemAccentColor(Color color)
    {
        SystemAccentSwatch.Fill = new SolidColorBrush(color);
    }

    private void AppearanceBackButton_Click(object sender, RoutedEventArgs e)
    {
        BackRequested?.Invoke();
    }

    private void ThemeModeComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_updatingUi)
        {
            return;
        }

        var mode = ThemeModeComboBox.SelectedIndex switch
        {
            1 => AppThemeMode.Dark,
            2 => AppThemeMode.Light,
            _ => AppThemeMode.System
        };
        if (_themeMode == mode)
        {
            return;
        }

        _themeMode = mode;
        ThemeModeSelected?.Invoke(mode);
    }

    private void TransparencyToggleSwitch_Toggled(
        object sender,
        RoutedEventArgs e)
    {
        if (_updatingUi || _transparencyEnabled == TransparencyToggleSwitch.IsOn)
        {
            return;
        }

        _transparencyEnabled = TransparencyToggleSwitch.IsOn;
        TransparencyChanged?.Invoke(TransparencyToggleSwitch.IsOn);
    }

    private void SystemAccentButton_Click(object sender, RoutedEventArgs e)
    {
        AccentColorSelected?.Invoke(null, "跟随系统");
    }

    private void AccentColorButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string colorHex }
            || !AccentColorPalette.TryParseHex(colorHex, out _))
        {
            return;
        }

        var option = _accentOptions.FirstOrDefault(item =>
            string.Equals(item.Id, colorHex, StringComparison.OrdinalIgnoreCase));
        AccentColorSelected?.Invoke(colorHex, option?.Name ?? colorHex);
    }
}
