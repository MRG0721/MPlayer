// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using MPlayer.Models;
using MPlayer.Services;
using MPlayer.ViewModels;
#if WATERMARK_ENABLED
using MPlayer.Controls;
#endif
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI;
using Windows.UI.ViewManagement;
using WinRT.Interop;

namespace MPlayer;

public sealed partial class MainWindow : Window
{
    private static readonly Uri _githubRepositoryUri =
        new("https://github.com/MRG0721/MPlayer");

    private const double VerticalPageSlideDistance = 140;
    private const double HorizontalPageSlideDistance = 160;
    private const double VerticalPageTransitionDurationMilliseconds = 350;
    private const double HorizontalPageTransitionDurationMilliseconds = 400;
    private const double LicenseDocumentSlideDistance = 20;
    private const double LicenseDocumentTransitionDurationMilliseconds = 350;
    private const double MotionEasingExponent = 10;
    private const double MouseWheelNotchDelta = 120;

    private readonly UISettings _uiSettings;
    private readonly IReadOnlyList<AccentColorOption> _accentOptions;
    private readonly SolidColorBrush _systemAccentBrush =
        new(Color.FromArgb(255, 0, 120, 212));

    private bool _initializationStarted;
    private bool _updatingUi;
    private bool _updatingAppearanceUi;
    private bool _compactWidth;
    private bool _compactHeight;
    private int _infoBarVersion;
    private string _currentPage = "library";
    private Storyboard? _pageTransitionStoryboard;
    private Storyboard? _licenseDocumentStoryboard;

    private enum PageTransitionDirection
    {
        None,
        Up,
        Right,
        Left
    }

    public MainWindow()
    {
        ViewModel = new PlayerViewModel();
        _uiSettings = new UISettings();
        InitializeComponent();
        ShowOnlyPageInHost(LibraryPage);
        _accentOptions = AccentColorPalette.CreatePresetOptions();
        AccentColorItemsControl.ItemsSource = _accentOptions;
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
        UpdateLicenseDocument(animate: false);
        UpdateAboutVersion();
        UpdateSystemAccentBrush();
        UpdateAppearancePage();

        _uiSettings.AdvancedEffectsEnabledChanged +=
            UiSettings_AdvancedEffectsEnabledChanged;
        _uiSettings.ColorValuesChanged += UiSettings_ColorValuesChanged;

        RootGrid.ActualThemeChanged += RootGrid_ActualThemeChanged;
        RootGrid.Loaded += RootGrid_Loaded;
        Closed += MainWindow_Closed;

        ApplyTheme(ViewModel.ThemeMode);
        ApplyAccentColor();
        ApplyTransparency();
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
        ApplyTransparency();
        UpdateAppearancePage();
        UpdateClip(PageHost, PageHost.ActualWidth, PageHost.ActualHeight);
        UpdateClip(LicensesBody, LicensesBody.ActualWidth, LicensesBody.ActualHeight);
        UpdateClip(
            LicenseDocumentViewport,
            LicenseDocumentViewport.ActualWidth,
            LicenseDocumentViewport.ActualHeight);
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
        _uiSettings.AdvancedEffectsEnabledChanged -=
            UiSettings_AdvancedEffectsEnabledChanged;
        _uiSettings.ColorValuesChanged -= UiSettings_ColorValuesChanged;
        StopPageTransition();
        StopLicenseDocumentTransition();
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

    private void ShowPage(
        string page,
        PageTransitionDirection direction = PageTransitionDirection.Up)
    {
        FrameworkElement? targetPage = page switch
        {
            "library" => LibraryPage,
            "nowPlaying" => NowPlayingPage,
            "settings" => SettingsPage,
            "appearance" => AppearancePage,
            "about" => AboutPage,
            "licenses" => LicensesPage,
            _ => null
        };
        if (targetPage is null)
        {
            return;
        }

        if (string.Equals(_currentPage, page, StringComparison.Ordinal))
        {
            UpdateNavigationSelection(page);
            return;
        }

        StopPageTransition();
        StopLicenseDocumentTransition();
        ResetLicenseDocumentContent();
        ResetPageVisual(LibraryPage);
        ResetPageVisual(NowPlayingPage);
        ResetPageVisual(SettingsPage);
        ResetPageVisual(AppearancePage);
        ResetPageVisual(AboutPage);
        ResetPageVisual(LicensesPage);

        var shouldAnimate = direction != PageTransitionDirection.None
            && _initializationStarted
            && AnimationsEnabled();

        LibraryPage.Visibility = ReferenceEquals(targetPage, LibraryPage)
            ? Visibility.Visible
            : Visibility.Collapsed;
        NowPlayingPage.Visibility = ReferenceEquals(targetPage, NowPlayingPage)
            ? Visibility.Visible
            : Visibility.Collapsed;
        SettingsPage.Visibility = ReferenceEquals(targetPage, SettingsPage)
            ? Visibility.Visible
            : Visibility.Collapsed;
        AppearancePage.Visibility = ReferenceEquals(targetPage, AppearancePage)
            ? Visibility.Visible
            : Visibility.Collapsed;
        AboutPage.Visibility = ReferenceEquals(targetPage, AboutPage)
            ? Visibility.Visible
            : Visibility.Collapsed;
        LicensesPage.Visibility = ReferenceEquals(targetPage, LicensesPage)
            ? Visibility.Visible
            : Visibility.Collapsed;

        _currentPage = page;
        if (page == "appearance")
        {
            UpdateAppearancePage();
        }

        if (shouldAnimate)
        {
            PreparePageTransition(targetPage, direction);
        }

        ShowOnlyPageInHost(targetPage);
        UpdateNavigationSelection(page);

        if (shouldAnimate)
        {
            PlayPageTransition(targetPage, direction);
        }
        else
        {
            ResetPageVisual(targetPage);
        }
    }

    private void ShowOnlyPageInHost(FrameworkElement page)
    {
        if (PageHost.Children.Count == 1
            && ReferenceEquals(PageHost.Children[0], page))
        {
            return;
        }

        PageHost.Children.Clear();
        PageHost.Children.Add(page);
    }

    private void UpdateNavigationSelection(string page)
    {
        if (page == "library")
        {
            RootNavigation.SelectedItem = LibraryNavItem;
            NowPlayingNavItem.IsSelected = false;
            LibraryNavItem.IsSelected = true;
            SetNavigationSelectionIndicatorsVisible(true);
        }
        else if (page == "nowPlaying")
        {
            RootNavigation.SelectedItem = NowPlayingNavItem;
            LibraryNavItem.IsSelected = false;
            NowPlayingNavItem.IsSelected = true;
            SetNavigationSelectionIndicatorsVisible(true);
        }
        else
        {
            RootNavigation.SelectedItem = null;
            LibraryNavItem.IsSelected = false;
            NowPlayingNavItem.IsSelected = false;
            SetNavigationSelectionIndicatorsVisible(false);
        }
    }

    private void SetNavigationSelectionIndicatorsVisible(bool visible)
    {
        var visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        foreach (var item in new[] { LibraryNavItem, NowPlayingNavItem })
        {
            if (FindVisualChildByName(item, "SelectionIndicator") is FrameworkElement indicator)
            {
                indicator.Visibility = visibility;
            }
        }
    }

    private static FrameworkElement? FindVisualChildByName(
        DependencyObject root,
        string name)
    {
        var childCount = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < childCount; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is FrameworkElement element
                && string.Equals(element.Name, name, StringComparison.Ordinal))
            {
                return element;
            }

            var nested = FindVisualChildByName(child, name);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("settings");
    }

    private void SettingsAppearanceButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("appearance", PageTransitionDirection.Left);
    }

    private void SettingsAboutButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("about", PageTransitionDirection.Left);
    }

    private void AppearanceBackButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("settings", PageTransitionDirection.Right);
    }

    private void AboutBackButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("settings", PageTransitionDirection.Right);
    }

    private void OpenSourceLicensesButton_Click(object sender, RoutedEventArgs e)
    {
        ShowPage("licenses", PageTransitionDirection.Left);
        if (LicenseList.SelectedIndex < 0)
        {
            LicenseList.SelectedIndex = 0;
        }

        UpdateLicenseDocument(animate: false);
    }

    private async void ViewOnGithubButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!await Launcher.LaunchUriAsync(_githubRepositoryUri))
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
        ShowPage("about", PageTransitionDirection.Right);
    }

    private void LicenseList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateLicenseDocument(animate: LicensesPage.Visibility == Visibility.Visible);
    }

    private void UpdateLicenseDocument(bool animate)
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

        if (animate && AnimationsEnabled())
        {
            PlayLicenseDocumentTransition();
        }
        else
        {
            StopLicenseDocumentTransition();
            ResetLicenseDocumentContent();
        }
    }

    private void PageHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateClip(PageHost, e.NewSize.Width, e.NewSize.Height);
    }

    private void LicensesBody_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateClip(LicensesBody, e.NewSize.Width, e.NewSize.Height);
    }

    private void LicenseDocumentViewport_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        UpdateClip(LicenseDocumentViewport, e.NewSize.Width, e.NewSize.Height);
    }

    private static void UpdateClip(UIElement element, double width, double height)
    {
        element.Clip = width > 0 && height > 0
            ? new RectangleGeometry
            {
                Rect = new Rect(0, 0, width, height)
            }
            : null;
    }

    private void PreparePageTransition(
        FrameworkElement page,
        PageTransitionDirection direction)
    {
        var offset = GetPageTransitionOffset(direction);
        if (offset.X == 0 && offset.Y == 0)
        {
            return;
        }

        var transform = EnsureTranslateTransform(page);
        transform.X = offset.X;
        transform.Y = offset.Y;
    }

    private void PlayPageTransition(
        FrameworkElement page,
        PageTransitionDirection direction)
    {
        var offset = GetPageTransitionOffset(direction);
        if (offset.X == 0 && offset.Y == 0)
        {
            return;
        }

        var transform = EnsureTranslateTransform(page);
        var duration = offset.X == 0
            ? VerticalPageTransitionDurationMilliseconds
            : HorizontalPageTransitionDurationMilliseconds;

        var storyboard = new Storyboard();
        AddDoubleAnimation(
            storyboard,
            transform,
            nameof(TranslateTransform.X),
            offset.X,
            0,
            duration);
        AddDoubleAnimation(
            storyboard,
            transform,
            nameof(TranslateTransform.Y),
            offset.Y,
            0,
            duration);

        storyboard.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_pageTransitionStoryboard, storyboard))
            {
                return;
            }

            ResetPageVisual(page);
            storyboard.Stop();
            _pageTransitionStoryboard = null;
        };

        _pageTransitionStoryboard = storyboard;
        storyboard.Begin();
    }

    private void PlayLicenseDocumentTransition()
    {
        StopLicenseDocumentTransition();

        var transform = EnsureTranslateTransform(LicenseDocumentContent);
        transform.X = 0;
        transform.Y = LicenseDocumentSlideDistance;

        var storyboard = new Storyboard();
        AddDoubleAnimation(
            storyboard,
            transform,
            nameof(TranslateTransform.Y),
            LicenseDocumentSlideDistance,
            0,
            LicenseDocumentTransitionDurationMilliseconds);

        storyboard.Completed += (_, _) =>
        {
            if (!ReferenceEquals(_licenseDocumentStoryboard, storyboard))
            {
                return;
            }

            ResetLicenseDocumentContent();
            storyboard.Stop();
            _licenseDocumentStoryboard = null;
        };

        _licenseDocumentStoryboard = storyboard;
        storyboard.Begin();
    }

    private static (double X, double Y) GetPageTransitionOffset(
        PageTransitionDirection direction) =>
        direction switch
        {
            PageTransitionDirection.Up => (0, VerticalPageSlideDistance),
            PageTransitionDirection.Right => (-HorizontalPageSlideDistance, 0),
            PageTransitionDirection.Left => (HorizontalPageSlideDistance, 0),
            _ => (0, 0)
        };

    private static void AddDoubleAnimation(
        Storyboard storyboard,
        DependencyObject target,
        string propertyName,
        double from,
        double to,
        double durationMilliseconds)
    {
        if (from == to)
        {
            return;
        }

        var animation = new DoubleAnimation
        {
            From = from,
            To = to,
            Duration = new Duration(TimeSpan.FromMilliseconds(durationMilliseconds)),
            EasingFunction = new ExponentialEase
            {
                Exponent = MotionEasingExponent,
                EasingMode = EasingMode.EaseOut
            }
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, propertyName);
        storyboard.Children.Add(animation);
    }

    private static TranslateTransform EnsureTranslateTransform(FrameworkElement element)
    {
        if (element.RenderTransform is TranslateTransform transform)
        {
            return transform;
        }

        transform = new TranslateTransform();
        element.RenderTransform = transform;
        return transform;
    }

    private static void ResetPageVisual(FrameworkElement page)
    {
        var transform = EnsureTranslateTransform(page);
        transform.X = 0;
        transform.Y = 0;
        page.Opacity = 1;
    }

    private void ResetLicenseDocumentContent()
    {
        var transform = EnsureTranslateTransform(LicenseDocumentContent);
        transform.X = 0;
        transform.Y = 0;
        LicenseDocumentContent.Opacity = 1;
    }

    private void StopPageTransition()
    {
        if (_pageTransitionStoryboard is null)
        {
            return;
        }

        _pageTransitionStoryboard.Stop();
        _pageTransitionStoryboard = null;
    }

    private void StopLicenseDocumentTransition()
    {
        if (_licenseDocumentStoryboard is null)
        {
            return;
        }

        _licenseDocumentStoryboard.Stop();
        _licenseDocumentStoryboard = null;
    }

    private bool AnimationsEnabled()
    {
        try
        {
            return _uiSettings.AnimationsEnabled;
        }
        catch
        {
            return true;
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

    private void ThemeModeComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_updatingAppearanceUi)
        {
            return;
        }

        var mode = ThemeModeComboBox.SelectedIndex switch
        {
            1 => AppThemeMode.Dark,
            2 => AppThemeMode.Light,
            _ => AppThemeMode.System
        };

        if (ViewModel.ThemeMode == mode)
        {
            return;
        }

        ViewModel.SetThemeMode(mode);
        ApplyTheme(mode);
        ShowInfo($"外观已切换为：{ViewModel.ThemeModeLabel}");
    }

    private void TransparencyToggleSwitch_Toggled(
        object sender,
        RoutedEventArgs e)
    {
        if (_updatingAppearanceUi
            || ViewModel.TransparencyEnabled == TransparencyToggleSwitch.IsOn)
        {
            return;
        }

        ViewModel.SetTransparencyEnabled(TransparencyToggleSwitch.IsOn);
        ApplyTransparency();
        UpdateAppearancePage();
    }

    private void SystemAccentButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SetAccentColor(null);
        ApplyAccentColor();
        UpdateAppearancePage();
        ShowInfo("主题色已切换为：跟随系统");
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
        ViewModel.SetAccentColor(colorHex);
        ApplyAccentColor();
        UpdateAppearancePage();

        if (option is not null)
        {
            ShowInfo($"主题色已切换为：{option.Name}");
        }
    }

    private void UpdateAppearancePage()
    {
        _updatingAppearanceUi = true;
        try
        {
            ThemeModeComboBox.SelectedIndex = ViewModel.ThemeMode switch
            {
                AppThemeMode.Dark => 1,
                AppThemeMode.Light => 2,
                _ => 0
            };

            var systemTransparencyEnabled = IsSystemTransparencyEnabled();
            TransparencyToggleSwitch.IsEnabled = systemTransparencyEnabled;
            TransparencyToggleSwitch.IsOn =
                systemTransparencyEnabled && ViewModel.TransparencyEnabled;

            var accentHex = ViewModel.AccentColorHex;
            SystemAccentButton.IsChecked = accentHex is null;
            var selectedName = string.Empty;
            foreach (var option in _accentOptions)
            {
                var selected = accentHex is not null
                    && string.Equals(
                        option.ColorHex,
                        accentHex,
                        StringComparison.OrdinalIgnoreCase);
                option.SetSelected(selected);
                if (selected)
                {
                    selectedName = option.Name;
                }
            }

            AccentColorSelectionText.Text = accentHex is null
                ? "当前：跟随系统"
                : string.IsNullOrEmpty(selectedName)
                    ? $"当前：{accentHex}"
                    : $"当前：{selectedName}";
        }
        finally
        {
            _updatingAppearanceUi = false;
        }
    }

    private void ApplyAccentColor()
    {
        Color accent;
        Color light1;
        Color light2;
        Color light3;
        Color dark1;
        Color dark2;
        Color dark3;

        if (AccentColorPalette.TryParseHex(ViewModel.AccentColorHex, out accent))
        {
            light1 = BlendAccentColor(accent, 255, 0.10);
            light2 = BlendAccentColor(accent, 255, 0.20);
            light3 = BlendAccentColor(accent, 255, 0.30);
            dark1 = BlendAccentColor(accent, 0, 0.10);
            dark2 = BlendAccentColor(accent, 0, 0.20);
            dark3 = BlendAccentColor(accent, 0, 0.30);
        }
        else
        {
            try
            {
                accent = _uiSettings.GetColorValue(UIColorType.Accent);
                light1 = _uiSettings.GetColorValue(UIColorType.AccentLight1);
                light2 = _uiSettings.GetColorValue(UIColorType.AccentLight2);
                light3 = _uiSettings.GetColorValue(UIColorType.AccentLight3);
                dark1 = _uiSettings.GetColorValue(UIColorType.AccentDark1);
                dark2 = _uiSettings.GetColorValue(UIColorType.AccentDark2);
                dark3 = _uiSettings.GetColorValue(UIColorType.AccentDark3);
            }
            catch
            {
                accent = Color.FromArgb(255, 0, 120, 212);
                light1 = BlendAccentColor(accent, 255, 0.10);
                light2 = BlendAccentColor(accent, 255, 0.20);
                light3 = BlendAccentColor(accent, 255, 0.30);
                dark1 = BlendAccentColor(accent, 0, 0.10);
                dark2 = BlendAccentColor(accent, 0, 0.20);
                dark3 = BlendAccentColor(accent, 0, 0.30);
            }
        }

        var useDark = RootGrid.ActualTheme == ElementTheme.Dark;
        var fillColor = useDark ? light2 : dark1;
        var textPrimary = useDark ? light3 : dark2;
        var textSecondary = useDark ? light3 : dark3;
        var textTertiary = useDark ? light2 : dark1;

        SetBrushColor("AccentFillColorSelectedTextBackgroundBrush", accent);
        SetBrushColor("AccentFillColorDefaultBrush", fillColor);
        SetBrushColor("AccentFillColorSecondaryBrush", fillColor);
        SetBrushColor("AccentFillColorTertiaryBrush", fillColor);
        SetBrushColor("AccentTextFillColorPrimaryBrush", textPrimary);
        SetBrushColor("AccentTextFillColorSecondaryBrush", textSecondary);
        SetBrushColor("AccentTextFillColorTertiaryBrush", textTertiary);
        SetBrushColor("AccentAAFillColorDefaultBrush", fillColor);
        SetBrushColor("SystemFillColorAttentionBrush", fillColor);
        SetBrushColor("AccentButtonBackground", fillColor);
        SetBrushColor("AccentButtonBackgroundPointerOver", fillColor);
        SetBrushColor("AccentButtonBackgroundPressed", fillColor);
        SetBrushColor("SystemControlBackgroundAccentBrush", accent);
        SetBrushColor("SystemControlDisabledAccentBrush", accent);
        SetBrushColor("SystemControlForegroundAccentBrush", accent);
        SetBrushColor("SystemControlHighlightAccentBrush", accent);
        SetBrushColor("SystemControlHighlightAltAccentBrush", accent);
        SetBrushColor("SystemControlHyperlinkTextBrush", accent);
        SetBrushColor("SystemControlRevealFocusVisualBrush", accent);
    }

    private static void SetBrushColor(string resourceKey, Color color)
    {
        try
        {
            if (Application.Current.Resources[resourceKey] is SolidColorBrush brush)
            {
                brush.Color = color;
            }
        }
        catch
        {
            // A resource can be absent in high-contrast or downlevel themes.
        }
    }

    private void ApplyTransparency()
    {
        var systemEnabled = IsSystemTransparencyEnabled();
        var useTransparency = systemEnabled && ViewModel.TransparencyEnabled;
        if (useTransparency)
        {
            if (SystemBackdrop is not MicaBackdrop)
            {
                SystemBackdrop = new MicaBackdrop
                {
                    Kind = MicaKind.Base
                };
            }

            RootGrid.Background = new SolidColorBrush(
                Color.FromArgb(0, 0, 0, 0));
            return;
        }

        SystemBackdrop = null;
        RootGrid.Background = new SolidColorBrush(
            RootGrid.ActualTheme == ElementTheme.Dark
                ? Color.FromArgb(255, 32, 32, 32)
                : Color.FromArgb(255, 243, 243, 243));
    }

    private bool IsSystemTransparencyEnabled()
    {
        try
        {
            return _uiSettings.AdvancedEffectsEnabled;
        }
        catch
        {
            return true;
        }
    }

    private void UpdateSystemAccentBrush()
    {
        try
        {
            _systemAccentBrush.Color = _uiSettings.GetColorValue(UIColorType.Accent);
        }
        catch
        {
            _systemAccentBrush.Color = Color.FromArgb(255, 0, 120, 212);
        }

        SystemAccentSwatch.Fill = _systemAccentBrush;
    }

    private static Color BlendAccentColor(Color source, byte target, double amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            255,
            (byte)Math.Round(source.R + (target - source.R) * amount),
            (byte)Math.Round(source.G + (target - source.G) * amount),
            (byte)Math.Round(source.B + (target - source.B) * amount));
    }

    private void UiSettings_AdvancedEffectsEnabledChanged(
        UISettings sender,
        object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ApplyTransparency();
            UpdateAppearancePage();
        });
    }

    private void UiSettings_ColorValuesChanged(
        UISettings sender,
        object args)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateSystemAccentBrush();
            ApplyAccentColor();
        });
    }

    private void ApplyTheme(AppThemeMode mode)
    {
        RootGrid.RequestedTheme = mode switch
        {
            AppThemeMode.Light => ElementTheme.Light,
            AppThemeMode.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        UpdateTitleBarTheme(RootGrid.ActualTheme);
        if (SystemBackdrop is null)
        {
            ApplyTransparency();
        }
    }

    private void RootGrid_ActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateTitleBarTheme(sender.ActualTheme);
        ApplyAccentColor();
        if (SystemBackdrop is null)
        {
            ApplyTransparency();
        }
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

    private void VolumeControl_PointerWheelChanged(
        object sender,
        PointerRoutedEventArgs e)
    {
        if (!ViewModel.HasTracks || sender is not UIElement element)
        {
            return;
        }

        var delta = e.GetCurrentPoint(element).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        var wheelStep = ViewModel.VolumeWheelStepPercent / 100;
        if (wheelStep <= 0)
        {
            e.Handled = true;
            return;
        }

        var steps = delta / MouseWheelNotchDelta;
        var targetVolume = Math.Clamp(
            Math.Round(ViewModel.Volume + steps * wheelStep, 6),
            0,
            1);
        ViewModel.SetVolume(targetVolume);
        e.Handled = true;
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

            PlayPauseIcon.Glyph = ViewModel.IsPlaying
                ? "\uF8AE"
                : "\uF5B0";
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
