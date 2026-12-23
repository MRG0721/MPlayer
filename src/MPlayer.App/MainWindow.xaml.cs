// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using MPlayer.Models;
using MPlayer.Services;
using MPlayer.ViewModels;
#if WATERMARK_ENABLED
using MPlayer.Controls;
#endif
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using WinRT.Interop;

namespace MPlayer;

public sealed partial class MainWindow : Window
{
    private static readonly Uri GithubRepositoryUri =
        new("https://github.com/MRG0721/MPlayer");

    private bool _initializationStarted;
    private bool _updatingUi;
    private bool _compactWidth;
    private bool _compactHeight;
    private int _infoBarVersion;

    public MainWindow()
    {
        ViewModel = new PlayerViewModel();
        InitializeComponent();
#if WATERMARK_ENABLED
        WatermarkOverlay.AttachTo(RootGrid);
#endif

        ViewModel.StateChanged += ViewModel_StateChanged;
        ViewModel.LibraryChanged += ViewModel_LibraryChanged;
        ViewModel.Notification += ViewModel_Notification;

        SystemBackdrop = new MicaBackdrop
        {
            Kind = MicaKind.Base
        };
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.Resize(new SizeInt32(1180, 780));
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;

        LicenseList.ItemsSource = LicenseRegistry.Documents;
        LicenseList.SelectedIndex = 0;
        UpdateLicenseDocument();
        UpdateAboutVersion();

        RootGrid.ActualThemeChanged += RootGrid_ActualThemeChanged;
        RootGrid.Loaded += RootGrid_Loaded;
        Closed += MainWindow_Closed;

        ApplyTheme(ViewModel.ThemeMode);
        UpdateUiState();
        UpdateLibraryLayout();
        UpdateResponsiveLayout(930, 600, force: true);
    }

    public PlayerViewModel ViewModel { get; }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initializationStarted)
        {
            return;
        }

        _initializationStarted = true;
        UpdateResponsiveLayout(
            RootGrid.ActualWidth,
            RootGrid.ActualHeight,
            force: true);
        await ViewModel.InitializeAsync();
        UpdateLibraryLayout();
        UpdateUiState();
        InitialFocusSink.Focus(FocusState.Programmatic);
        await Task.Delay(120);
        InitialFocusSink.Focus(FocusState.Programmatic);
    }

    private void ViewModel_StateChanged() => UpdateUiState();

    private void ViewModel_LibraryChanged() => UpdateLibraryLayout();

    private void ViewModel_Notification(UserNotification notification)
    {
        ShowInfo(
            notification.Message,
            notification.IsError
                ? InfoBarSeverity.Error
                : InfoBarSeverity.Informational);
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        ViewModel.SaveState();
        ViewModel.Dispose();
    }

    private void RootNavigation_ItemInvoked(
        NavigationView sender,
        NavigationViewItemInvokedEventArgs args)
    {
        var tag = (args.InvokedItemContainer as NavigationViewItem)?.Tag as string;
        switch (tag)
        {
            case "library":
                ShowPage("library");
                break;
            case "nowPlaying":
                ShowPage("nowPlaying");
                break;
            case "openFiles":
                _ = OpenFilesAsync();
                break;
            case "openFolder":
                _ = OpenFolderAsync();
                break;
        }
    }

    private void RootNavigation_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item
            || item.Tag is not string tag)
        {
            return;
        }

        if (tag == "library")
        {
            ShowPage("library");
        }
        else if (tag == "nowPlaying")
        {
            ShowPage("nowPlaying");
        }
    }

    private void ShowPage(string page)
    {
        var showLibrary = page == "library";
        var showNowPlaying = page == "nowPlaying";
        var showAbout = page == "about";
        var showLicenses = page == "licenses";

        LibraryPage.Visibility = showLibrary ? Visibility.Visible : Visibility.Collapsed;
        NowPlayingPage.Visibility = showNowPlaying ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = showAbout ? Visibility.Visible : Visibility.Collapsed;
        LicensesPage.Visibility = showLicenses ? Visibility.Visible : Visibility.Collapsed;

        if (showLibrary)
        {
            RootNavigation.SelectedItem = LibraryNavItem;
        }
        else if (showNowPlaying)
        {
            RootNavigation.SelectedItem = NowPlayingNavItem;
        }
        else
        {
            RootNavigation.SelectedItem = null;
        }
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("about");
    }

    private void OpenSourceLicensesButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("licenses");
        if (LicenseList.SelectedIndex < 0)
        {
            LicenseList.SelectedIndex = 0;
        }

        UpdateLicenseDocument();
    }

    private async void ViewOnGithubButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(GithubRepositoryUri))
            {
                ShowInfo("无法打开浏览器。", InfoBarSeverity.Error);
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("Unable to open GitHub repository.", exception);
            ShowInfo("无法打开浏览器。", InfoBarSeverity.Error);
        }
    }

    private void LicensesBackButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("about");
    }

    private void LicenseList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateLicenseDocument();
    }

    private void UpdateLicenseDocument()
    {
        if (LicenseList.SelectedItem is not LicenseDocument document)
        {
            return;
        }

        LicenseDocumentTitle.Text = $"{document.Title} · {document.Subtitle}";
        try
        {
            LicenseText.Text = LicenseRegistry.LoadText(document);
        }
        catch (Exception exception)
        {
            AppLog.Error($"Unable to load embedded license: {document.Id}", exception);
            LicenseText.Text = "无法加载该内嵌许可证文档。";
        }
    }

    private void UpdateAboutVersion()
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

    private void CycleThemeMode()
    {
        var nextMode = ViewModel.ThemeMode switch
        {
            AppThemeMode.System => AppThemeMode.Light,
            AppThemeMode.Light => AppThemeMode.Dark,
            _ => AppThemeMode.System
        };

        ViewModel.SetThemeMode(nextMode);
        ApplyTheme(nextMode);
        ShowInfo($"外观已切换为：{ViewModel.ThemeModeLabel}");
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        CycleThemeMode();
    }

    private void ApplyTheme(AppThemeMode mode)
    {
        RootGrid.RequestedTheme = mode switch
        {
            AppThemeMode.Light => ElementTheme.Light,
            AppThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        ThemeButtonText.Text = $"外观：{ViewModel.ThemeModeLabel}";
        UpdateTitleBarTheme(RootGrid.ActualTheme);
    }

    private void RootGrid_ActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateTitleBarTheme(sender.ActualTheme);
    }

    private void UpdateTitleBarTheme(ElementTheme theme)
    {
        var isDark = theme == ElementTheme.Dark;
        var titleBar = AppWindow.TitleBar;
        var foreground = isDark
            ? Windows.UI.Color.FromArgb(255, 255, 255, 255)
            : Windows.UI.Color.FromArgb(255, 26, 26, 26);
        var inactiveForeground = isDark
            ? Windows.UI.Color.FromArgb(255, 160, 160, 160)
            : Windows.UI.Color.FromArgb(255, 96, 96, 96);
        var hoverBackground = isDark
            ? Windows.UI.Color.FromArgb(255, 58, 58, 58)
            : Windows.UI.Color.FromArgb(255, 229, 229, 229);
        var pressedBackground = isDark
            ? Windows.UI.Color.FromArgb(255, 72, 72, 72)
            : Windows.UI.Color.FromArgb(255, 214, 214, 214);
        var transparent = Windows.UI.Color.FromArgb(0, 0, 0, 0);

        titleBar.BackgroundColor = transparent;
        titleBar.ForegroundColor = foreground;
        titleBar.InactiveBackgroundColor = transparent;
        titleBar.InactiveForegroundColor = inactiveForeground;
        titleBar.ButtonBackgroundColor = transparent;
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonInactiveBackgroundColor = transparent;
        titleBar.ButtonInactiveForegroundColor = inactiveForeground;
        titleBar.ButtonHoverBackgroundColor = hoverBackground;
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedBackgroundColor = pressedBackground;
        titleBar.ButtonPressedForegroundColor = foreground;
    }

    private async Task OpenFilesAsync()
    {
        try
        {
            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.MusicLibrary,
                ViewMode = PickerViewMode.List
            };
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

            foreach (var extension in LibraryService.SupportedExtensions)
            {
                picker.FileTypeFilter.Add(extension);
            }

            var files = await picker.PickMultipleFilesAsync();
            if (files is null || files.Count == 0)
            {
                return;
            }

            await AddPathsAsync(files.Select(file => file.Path));
        }
        catch (Exception exception)
        {
            AppLog.Error("Open file picker failed.", exception);
            ShowInfo("无法打开文件选择器。", InfoBarSeverity.Error);
        }
    }

    private async Task OpenFolderAsync()
    {
        try
        {
            var picker = new FolderPicker
            {
                SuggestedStartLocation = PickerLocationId.MusicLibrary
            };
            picker.FileTypeFilter.Add("*");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));

            var folder = await picker.PickSingleFolderAsync();
            if (folder is null || string.IsNullOrWhiteSpace(folder.Path))
            {
                return;
            }

            await AddFolderAsync(folder.Path);
        }
        catch (Exception exception)
        {
            AppLog.Error("Open folder picker failed.", exception);
            ShowInfo("无法打开文件夹选择器。", InfoBarSeverity.Error);
        }
    }

    private async Task AddPathsAsync(IEnumerable<string> paths)
    {
        try
        {
            var added = await ViewModel.AddFilesAsync(paths);
            if (added == 0)
            {
                ShowInfo("所选歌曲已经在音乐库中。");
            }
            else
            {
                ShowInfo(added == 1 ? "已添加 1 首歌曲。" : $"已添加 {added} 首歌曲。");
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("Adding files failed.", exception);
            ShowInfo("添加歌曲时发生错误。", InfoBarSeverity.Error);
        }
    }

    private async Task AddFolderAsync(string folderPath)
    {
        try
        {
            ShowInfo("正在扫描文件夹…", autoDismiss: false);
            var files = await Task.Run(() => LibraryService.ScanFolder(folderPath));
            if (files.Count == 0)
            {
                ShowInfo("文件夹中没有找到支持的音频文件。");
                return;
            }

            var added = await ViewModel.AddScannedFolderAsync(folderPath, files);
            if (added == 0)
            {
                ShowInfo("文件夹中的歌曲已经在音乐库中。");
            }
            else
            {
                ShowInfo(added == 1 ? "已从文件夹添加 1 首歌曲。" : $"已从文件夹添加 {added} 首歌曲。");
            }
        }
        catch (Exception exception)
        {
            AppLog.Error("Adding folder failed.", exception);
            ShowInfo("扫描文件夹时发生错误。", InfoBarSeverity.Error);
        }
    }

    private void RootGrid_DragOver(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        e.AcceptedOperation = DataPackageOperation.Copy;
        e.DragUIOverride.Caption = "添加到音乐库";
        e.DragUIOverride.IsCaptionVisible = true;
        e.DragUIOverride.IsContentVisible = true;
        e.DragUIOverride.IsGlyphVisible = true;
        DropOverlay.Visibility = Visibility.Visible;
    }

    private void RootGrid_DragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
    }

    private async void RootGrid_Drop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var filePaths = new List<string>();
            var folders = new List<string>();

            foreach (var item in items)
            {
                if (item is StorageFile file && !string.IsNullOrWhiteSpace(file.Path))
                {
                    filePaths.Add(file.Path);
                }
                else if (item is StorageFolder folder && !string.IsNullOrWhiteSpace(folder.Path))
                {
                    folders.Add(folder.Path);
                }
            }

            if (folders.Count > 0)
            {
                ShowInfo("正在扫描拖入的文件夹…", autoDismiss: false);
                var scanned = await Task.Run(() =>
                    folders.SelectMany(LibraryService.ScanFolder).ToArray());
                filePaths.AddRange(scanned);
            }

            if (filePaths.Count == 0)
            {
                ShowInfo("没有找到支持的音频文件。");
                return;
            }

            await AddPathsAsync(filePaths);
        }
        catch (Exception exception)
        {
            AppLog.Error("Drag and drop failed.", exception);
            ShowInfo("无法添加拖入的项目。", InfoBarSeverity.Error);
        }
    }

    private void SearchBox_TextChanged(
        AutoSuggestBox sender,
        AutoSuggestBoxTextChangedEventArgs args)
    {
        ViewModel.ApplySearch(sender.Text);
    }

    private async void PlayAllButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.PlayAllAsync();
    }

    private async void TrackList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is TrackItem track)
        {
            await ViewModel.SelectTrackAsync(track, autoplay: true, TimeSpan.Zero);
        }
    }

    private async void RemoveTrackButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string trackId })
        {
            return;
        }

        if (await ViewModel.RemoveTrackAsync(trackId))
        {
            ShowInfo("已从音乐库移除。");
        }
    }

    private async void ClearLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.HasTracks)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = RootGrid.XamlRoot,
            Title = "清空音乐库？",
            Content = "播放队列会被清空，但电脑中的音乐文件不会被删除。",
            PrimaryButtonText = "清空",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ViewModel.ClearLibrary();
            ShowInfo("音乐库已清空。");
        }
    }

    private async void OpenFilesButton_Click(object sender, RoutedEventArgs e)
    {
        await OpenFilesAsync();
    }

    private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        await OpenFolderAsync();
    }

    private async void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.TogglePlayPauseAsync();
    }

    private async void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.PreviousAsync();
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.NextAsync(showEndMessage: true);
    }

    private void ShuffleToggle_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ToggleShuffle();
    }

    private void RepeatToggle_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.CycleRepeatMode();
    }

    private void MuteButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ToggleMute();
    }

    private void SeekSlider_ValueChanged(
        object sender,
        RangeBaseValueChangedEventArgs e)
    {
        if (_updatingUi)
        {
            return;
        }

        ViewModel.SeekToFraction(e.NewValue / 1000);
    }

    private void VolumeSlider_ValueChanged(
        object sender,
        RangeBaseValueChangedEventArgs e)
    {
        if (_updatingUi)
        {
            return;
        }

        ViewModel.SetVolume(e.NewValue);
    }

    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateResponsiveLayout(e.NewSize.Width, e.NewSize.Height);
    }

    private void UpdateResponsiveLayout(
        double width,
        double height,
        bool force = false)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var compactWidth = width < 860;
        if (force || compactWidth != _compactWidth)
        {
            _compactWidth = compactWidth;
            RootNavigation.PaneDisplayMode = compactWidth
                ? NavigationViewPaneDisplayMode.LeftCompact
                : NavigationViewPaneDisplayMode.Left;
            RootNavigation.IsPaneOpen = !compactWidth;
        }

        var compactHeight = height < 650;
        if (force || compactHeight != _compactHeight)
        {
            _compactHeight = compactHeight;
            PlayerBarGrid.Height = compactHeight ? 76 : 88;
            LibraryPage.Padding = compactHeight
                ? new Thickness(20, 12, 20, 14)
                : new Thickness(28, 18, 28, 18);
            NowPlayingArtwork.Width = compactHeight ? 140 : 220;
            NowPlayingArtwork.Height = compactHeight ? 140 : 220;
            NowPlayingContent.Spacing = compactHeight ? 8 : 14;
            NowPlayingContent.Margin = compactHeight
                ? new Thickness(0, 2, 0, 2)
                : new Thickness(0, 12, 0, 12);
        }
    }

    private void UpdateLibraryLayout()
    {
        var hasTracks = ViewModel.HasTracks;
        var hasVisibleTracks = ViewModel.HasVisibleTracks;
        var hasSearch = !string.IsNullOrWhiteSpace(ViewModel.SearchQuery);

        QueueCountText.Text = ViewModel.TrackCount.ToString();
        ClearLibraryButton.IsEnabled = hasTracks;
        TrackTableHeader.Visibility = hasTracks ? Visibility.Visible : Visibility.Collapsed;
        EmptyLibraryPanel.Visibility = hasTracks ? Visibility.Collapsed : Visibility.Visible;
        NoSearchResultsPanel.Visibility = hasTracks && !hasVisibleTracks
            ? Visibility.Visible
            : Visibility.Collapsed;
        TrackList.Visibility = hasVisibleTracks ? Visibility.Visible : Visibility.Collapsed;

        if (!hasTracks)
        {
            OverviewSubtitleText.Text = "打开本地音乐文件或文件夹";
        }
        else if (hasSearch)
        {
            OverviewSubtitleText.Text =
                $"{ViewModel.TrackCount} 首歌曲 · 找到 {ViewModel.VisibleTrackCount} 首";
        }
        else
        {
            OverviewSubtitleText.Text = $"{ViewModel.TrackCount} 首歌曲 · 本地媒体库";
        }

        if (!hasVisibleTracks
            || ViewModel.CurrentTrack is null
            || !ViewModel.FilteredTracks.Contains(ViewModel.CurrentTrack))
        {
            TrackList.SelectedItem = null;
        }
        else
        {
            TrackList.SelectedItem = ViewModel.CurrentTrack;
        }
    }

    private void UpdateUiState()
    {
        _updatingUi = true;
        try
        {
            var track = ViewModel.CurrentTrack;
            var hasTracks = ViewModel.HasTracks;
            var hasDuration = ViewModel.Duration > TimeSpan.Zero;
            var initial = GetInitial(track);
            var muted = ViewModel.IsMuted || ViewModel.Volume <= 0.001;
            var coverImage = track?.CoverImage;
            var hasCover = coverImage is not null;

            CurrentTitleText.Text = ViewModel.CurrentTitle;
            CurrentMetaText.Text = ViewModel.CurrentMeta;
            PlayerArtworkInitial.Text = initial;
            PlayerArtworkInitial.Visibility = hasCover
                ? Visibility.Collapsed
                : Visibility.Visible;
            PlayerArtworkImage.Source = coverImage;
            PlayerArtworkImage.Visibility = hasCover
                ? Visibility.Visible
                : Visibility.Collapsed;

            NowPlayingTitle.Text = ViewModel.CurrentTitle;
            NowPlayingMeta.Text = ViewModel.CurrentMeta;
            NowPlayingStatusText.Text = ViewModel.PlaybackStatusText;
            NowPlayingInitial.Text = initial;
            NowPlayingInitial.Visibility = track is null || hasCover
                ? Visibility.Collapsed
                : Visibility.Visible;
            NowPlayingIcon.Visibility = track is null
                ? Visibility.Visible
                : Visibility.Collapsed;
            NowPlayingCoverImage.Source = coverImage;
            NowPlayingCoverImage.Visibility = hasCover
                ? Visibility.Visible
                : Visibility.Collapsed;
            NowPlayingFileText.Text = track?.FileName ?? "—";
            NowPlayingFormatText.Text = track?.Extension ?? "—";
            var location = track is null
                ? "—"
                : Path.GetDirectoryName(track.FilePath) ?? track.RelativePath;
            NowPlayingLocationText.Text = location;
            ToolTipService.SetToolTip(NowPlayingLocationText, location);

            PlayPauseSymbolIcon.Symbol = ViewModel.IsPlaying
                ? Symbol.Pause
                : Symbol.Play;
            PlayPauseButton.IsEnabled = hasTracks;
            PlayAllButton.IsEnabled = hasTracks;
            PreviousButton.IsEnabled = hasTracks;
            NextButton.IsEnabled = hasTracks;
            ShuffleToggle.IsEnabled = hasTracks;
            RepeatToggle.IsEnabled = hasTracks;
            ShuffleToggle.IsChecked = ViewModel.Shuffle;
            RepeatToggle.IsChecked = ViewModel.RepeatMode != RepeatMode.Off;
            RepeatSymbolIcon.Symbol = ViewModel.RepeatMode == RepeatMode.One
                ? Symbol.RepeatOne
                : Symbol.RepeatAll;
            ToolTipService.SetToolTip(RepeatToggle, ViewModel.RepeatModeLabel);

            VolumeSymbolIcon.Symbol = muted
                ? Symbol.Mute
                : Symbol.Volume;
            MuteButton.IsEnabled = hasTracks;
            VolumeSlider.IsEnabled = hasTracks;
            VolumeSlider.Value = ViewModel.Volume;
            VolumeText.Text = $"{Math.Round(ViewModel.Volume * 100):0}%";

            CurrentTimeText.Text = TrackItem.FormatTime(ViewModel.Position);
            TotalDurationText.Text = hasDuration
                ? TrackItem.FormatTime(ViewModel.Duration)
                : "0:00";
            SeekSlider.IsEnabled = track is not null && hasDuration;
            SeekSlider.Value = ViewModel.ProgressValue;

            ThemeButtonText.Text = $"外观：{ViewModel.ThemeModeLabel}";

            if (ViewModel.CurrentTrack is not null
                && ViewModel.FilteredTracks.Contains(ViewModel.CurrentTrack))
            {
                TrackList.SelectedItem = ViewModel.CurrentTrack;
            }
        }
        finally
        {
            _updatingUi = false;
        }
    }

    private void ShowInfo(
        string message,
        InfoBarSeverity severity = InfoBarSeverity.Informational,
        bool autoDismiss = true)
    {
        var version = ++_infoBarVersion;
        StatusInfoBar.Title = severity switch
        {
            InfoBarSeverity.Error => "出现问题",
            InfoBarSeverity.Warning => "请注意",
            InfoBarSeverity.Success => "完成",
            _ => string.Empty
        };
        StatusInfoBar.Message = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;

        if (autoDismiss && severity == InfoBarSeverity.Informational)
        {
            _ = DismissInfoBarAsync(version);
        }
    }

    private async Task DismissInfoBarAsync(int version)
    {
        await Task.Delay(2800);
        if (version == _infoBarVersion)
        {
            StatusInfoBar.IsOpen = false;
        }
    }

    private static string GetInitial(TrackItem? track)
    {
        if (track is null)
        {
            return "M";
        }

        var character = track.Title.FirstOrDefault(value => !char.IsWhiteSpace(value));
        return character == default
            ? "M"
            : char.ToUpperInvariant(character).ToString();
    }
}
