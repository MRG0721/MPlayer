// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using MPlayer.Services;

namespace MPlayer;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        AppDataMigration.MigrateLegacyFiles();
        AppLog.EnsureLogFile();
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
