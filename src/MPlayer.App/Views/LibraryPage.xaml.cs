// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using MPlayer.Models;
using MPlayer.ViewModels;

namespace MPlayer.Views;

public sealed partial class LibraryPage : UserControl
{
    private bool _hasTracks;

    public LibraryPage()
    {
        InitializeComponent();
    }

    public event Action<string>? SearchTextChanged;

    public event Action? PlayAllRequested;

    public event Action<TrackItem>? TrackSelected;

    public event Action<string>? RemoveTrackRequested;

    public event Action? ClearLibraryRequested;

    public event Action? OpenFilesRequested;

    public event Action? OpenFolderRequested;

    public void SetItemsSource(object? itemsSource)
    {
        TrackList.ItemsSource = itemsSource;
    }

    public void UpdateState(PlayerViewModel viewModel)
    {
        var hasTracks = viewModel.HasTracks;
        var hasVisibleTracks = viewModel.HasVisibleTracks;
        var hasSearch = !string.IsNullOrWhiteSpace(viewModel.SearchQuery);

        _hasTracks = hasTracks;
        QueueCountText.Text = viewModel.TrackCount.ToString();
        PlayAllButton.IsEnabled = hasTracks;
        ClearLibraryButton.IsEnabled = hasTracks;
        TrackTableHeader.Visibility = hasTracks
            ? Visibility.Visible
            : Visibility.Collapsed;
        EmptyLibraryPanel.Visibility = hasTracks
            ? Visibility.Collapsed
            : Visibility.Visible;
        NoSearchResultsPanel.Visibility = hasTracks && !hasVisibleTracks
            ? Visibility.Visible
            : Visibility.Collapsed;
        TrackList.Visibility = hasVisibleTracks
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (!hasTracks)
        {
            OverviewSubtitleText.Text = "打开本地音乐文件或文件夹";
        }
        else if (hasSearch)
        {
            OverviewSubtitleText.Text =
                $"{viewModel.TrackCount} 首歌曲 · 找到 {viewModel.VisibleTrackCount} 首";
        }
        else
        {
            OverviewSubtitleText.Text =
                $"{viewModel.TrackCount} 首歌曲 · 本地媒体库";
        }

        UpdateSelection(viewModel);
    }

    public void UpdateSelection(PlayerViewModel viewModel)
    {
        TrackList.SelectedItem = viewModel.HasVisibleTracks
            && viewModel.CurrentTrack is not null
            && viewModel.FilteredTracks.Contains(viewModel.CurrentTrack)
                ? viewModel.CurrentTrack
                : null;
    }

    public void SetCompactHeight(bool compactHeight)
    {
        LibraryContentGrid.Padding = compactHeight
            ? new Thickness(20, 12, 20, 14)
            : new Thickness(28, 18, 28, 18);
    }

    private void SearchBox_TextChanged(
        AutoSuggestBox sender,
        AutoSuggestBoxTextChangedEventArgs args)
    {
        SearchTextChanged?.Invoke(sender.Text);
    }

    private void PlayAllButton_Click(object sender, RoutedEventArgs e)
    {
        PlayAllRequested?.Invoke();
    }

    private void TrackList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is TrackItem track)
        {
            TrackSelected?.Invoke(track);
        }
    }

    private void RemoveTrackButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string trackId })
        {
            RemoveTrackRequested?.Invoke(trackId);
        }
    }

    private async void ClearLibraryButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_hasTracks)
        {
            return;
        }

        var root = XamlRoot;
        if (root is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            Title = "清空音乐库？",
            Content = "播放队列会被清空，但电脑中的音乐文件不会被删除。",
            PrimaryButtonText = "清空",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            ClearLibraryRequested?.Invoke();
        }
    }

    private void OpenFilesButton_Click(object sender, RoutedEventArgs e)
    {
        OpenFilesRequested?.Invoke();
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        OpenFolderRequested?.Invoke();
    }
}
