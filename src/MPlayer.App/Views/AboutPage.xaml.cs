// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MPlayer.Services;
using Windows.System;

namespace MPlayer.Views;

public sealed partial class AboutPage : UserControl
{
    private static readonly Uri _githubRepositoryUri =
        new("https://github.com/MRG0721/MPlayer");

    public AboutPage()
    {
        InitializeComponent();
        UpdateVersion();
    }

    public event Action? BackRequested;

    public event Action? OpenSourceLicensesRequested;

    public event Action<string>? ErrorOccurred;

    private void AboutBackButton_Click(object sender, RoutedEventArgs e)
    {
        BackRequested?.Invoke();
    }

    private void OpenSourceLicensesButton_Click(object sender, RoutedEventArgs e)
    {
        OpenSourceLicensesRequested?.Invoke();
    }

    private async void ViewOnGithubButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(_githubRepositoryUri))
            {
                ErrorOccurred?.Invoke("无法打开浏览器。");
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("Unable to open GitHub repository.", exception);
            ErrorOccurred?.Invoke("无法打开浏览器。");
        }
    }

    private void UpdateVersion()
    {
        var assembly = typeof(App).Assembly;
        var informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            .Split('+', 2)[0];

        if (!string.IsNullOrWhiteSpace(informationalVersion))
        {
            AboutVersionText.Text = $"版本 {informationalVersion} · 早期开发阶段";
            return;
        }

        var version = assembly.GetName().Version;
        AboutVersionText.Text = version is null
            ? "版本 0.1.0.0 · 早期开发阶段"
            : $"版本 {version.Major}.{version.Minor}.{version.Build} · 早期开发阶段";
    }
}
