// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using MPlayer.Models;

namespace MPlayer.Views;

public sealed partial class NowPlayingPage : UserControl
{
    public NowPlayingPage()
    {
        InitializeComponent();
    }

    public void UpdateState(
        TrackItem? track,
        string title,
        string meta,
        string status,
        ImageSource? coverImage)
    {
        var initial = track?.Initial ?? "M";
        var hasCover = coverImage is not null;

        NowPlayingTitle.Text = title;
        NowPlayingMeta.Text = meta;
        NowPlayingStatusText.Text = status;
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
    }

    public void SetCompactHeight(bool compactHeight)
    {
        var artworkSize = compactHeight ? 140 : 220;
        NowPlayingArtwork.Width = artworkSize;
        NowPlayingArtwork.Height = artworkSize;
        NowPlayingContent.Spacing = compactHeight ? 8 : 14;
        NowPlayingContent.Margin = compactHeight
            ? new Thickness(0, 2, 0, 2)
            : new Thickness(0, 12, 0, 12);
    }
}
