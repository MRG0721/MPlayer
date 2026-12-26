// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MPlayer.Views;

public sealed partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
    }

    public event Action? AppearanceRequested;

    public event Action? AboutRequested;

    private void SettingsAppearanceButton_Click(object sender, RoutedEventArgs e)
    {
        AppearanceRequested?.Invoke();
    }

    private void SettingsAboutButton_Click(object sender, RoutedEventArgs e)
    {
        AboutRequested?.Invoke();
    }
}
