// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace MPlayer.Controls;

public sealed partial class WatermarkOverlay : UserControl
{
    private const double HorizontalSpacing = 180;
    private const double VerticalSpacing = 96;
    private const double CanvasOverflow = 120;
    private const double ResizeThreshold = 24;

    private double _canvasSize;

    public WatermarkOverlay()
    {
        InitializeComponent();
    }

    public static void AttachTo(Grid root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var overlay = new WatermarkOverlay();
        Grid.SetRow(overlay, 0);
        Grid.SetRowSpan(overlay, root.RowDefinitions.Count);
        root.Children.Add(overlay);
    }

    private void WatermarkOverlay_SizeChanged(
        object sender,
        SizeChangedEventArgs e)
    {
        UpdateLayout(e.NewSize.Width, e.NewSize.Height);
    }

    private void UpdateLayout(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        WatermarkHost.Clip = new RectangleGeometry
        {
            Rect = new Rect(0, 0, width, height)
        };

        var diagonal = Math.Sqrt(width * width + height * height);
        var canvasSize = Math.Ceiling(diagonal) + CanvasOverflow;
        if (_canvasSize > 0
            && Math.Abs(canvasSize - _canvasSize) < ResizeThreshold)
        {
            return;
        }

        _canvasSize = canvasSize;
        WatermarkCanvas.Width = canvasSize;
        WatermarkCanvas.Height = canvasSize;
        WatermarkCanvas.Children.Clear();

        var watermarkStyle = (Style)Resources["WatermarkTextStyle"];
        var columns = (int)Math.Ceiling(canvasSize / HorizontalSpacing) + 2;
        var rows = (int)Math.Ceiling(canvasSize / VerticalSpacing) + 2;
        var horizontalOffset = HorizontalSpacing / 2;

        for (var row = 0; row < rows; row++)
        {
            var rowOffset = row % 2 == 0 ? 0 : horizontalOffset;
            var top = row * VerticalSpacing;

            for (var column = 0; column < columns; column++)
            {
                var text = new TextBlock
                {
                    Style = watermarkStyle
                };
                Canvas.SetLeft(
                    text,
                    column * HorizontalSpacing + rowOffset - horizontalOffset);
                Canvas.SetTop(text, top);
                WatermarkCanvas.Children.Add(text);
            }
        }
    }
}
