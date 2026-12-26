// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using MPlayer.Models;
using MPlayer.Services;
using Windows.Foundation;
using Windows.UI.ViewManagement;

namespace MPlayer.Views;

public sealed partial class LicensesPage : UserControl
{
    private const double LicenseDocumentSlideDistance = 20;
    private const double LicenseDocumentTransitionDurationMilliseconds = 350;
    private const double MotionEasingExponent = 10;

    private readonly UISettings _uiSettings;
    private Storyboard? _licenseDocumentStoryboard;

    public LicensesPage()
    {
        InitializeComponent();
        _uiSettings = new UISettings();
        LicenseList.ItemsSource = LicenseRegistry.Documents;
        LicenseList.SelectedIndex = 0;
        UpdateLicenseDocument(animate: false);
    }

    public event Action? BackRequested;

    public void PrepareForDisplay()
    {
        if (LicenseList.SelectedIndex < 0)
        {
            LicenseList.SelectedIndex = 0;
        }

        UpdateLicenseDocument(animate: false);
    }

    public void StopAndResetDocumentTransition()
    {
        StopLicenseDocumentTransition();
        ResetLicenseDocumentContent();
    }

    private void LicensesPage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateClip(LicensesBody, LicensesBody.ActualWidth, LicensesBody.ActualHeight);
        UpdateClip(
            LicenseDocumentViewport,
            LicenseDocumentViewport.ActualWidth,
            LicenseDocumentViewport.ActualHeight);
    }

    private void LicensesBackButton_Click(object sender, RoutedEventArgs e)
    {
        BackRequested?.Invoke();
    }

    private void LicenseList_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        UpdateLicenseDocument(animate: Visibility == Visibility.Visible);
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
            StopAndResetDocumentTransition();
        }
    }

    private void PlayLicenseDocumentTransition()
    {
        StopLicenseDocumentTransition();

        var transform = EnsureTranslateTransform(LicenseDocumentContent);
        transform.X = 0;
        transform.Y = LicenseDocumentSlideDistance;

        var storyboard = new Storyboard();
        var animation = new DoubleAnimation
        {
            From = LicenseDocumentSlideDistance,
            To = 0,
            Duration = new Duration(
                TimeSpan.FromMilliseconds(
                    LicenseDocumentTransitionDurationMilliseconds)),
            EasingFunction = new ExponentialEase
            {
                Exponent = MotionEasingExponent,
                EasingMode = EasingMode.EaseOut
            }
        };
        Storyboard.SetTarget(animation, transform);
        Storyboard.SetTargetProperty(animation, nameof(TranslateTransform.Y));
        storyboard.Children.Add(animation);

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

    private void StopLicenseDocumentTransition()
    {
        if (_licenseDocumentStoryboard is null)
        {
            return;
        }

        _licenseDocumentStoryboard.Stop();
        _licenseDocumentStoryboard = null;
    }

    private void ResetLicenseDocumentContent()
    {
        var transform = EnsureTranslateTransform(LicenseDocumentContent);
        transform.X = 0;
        transform.Y = 0;
        LicenseDocumentContent.Opacity = 1;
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

    private static void UpdateClip(UIElement element, double width, double height)
    {
        element.Clip = width > 0 && height > 0
            ? new RectangleGeometry
            {
                Rect = new Rect(0, 0, width, height)
            }
            : null;
    }
}
