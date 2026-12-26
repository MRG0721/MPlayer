// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using MPlayer.Engine;
using MPlayer.Models;
using MPlayer.ViewModels;

namespace MPlayer.Controls;

public sealed partial class PlayerBar : UserControl
{
    private const double MouseWheelNotchDelta = 120;

    private bool _updatingUi;
    private bool _hasTracks;
    private double _volume;
    private double _volumeWheelStepPercent =
        AppPreferences.DefaultVolumeWheelStepPercent;

    public PlayerBar()
    {
        InitializeComponent();
    }

    public event Action? PlayPauseRequested;

    public event Action? PreviousRequested;

    public event Action? NextRequested;

    public event Action? ShuffleRequested;

    public event Action? RepeatRequested;

    public event Action? MuteRequested;

    public event Action<double>? SeekRequested;

    public event Action<double>? VolumeRequested;

    public void UpdateState(PlayerViewModel viewModel)
    {
        _updatingUi = true;
        try
        {
            var track = viewModel.CurrentTrack;
            var hasTracks = viewModel.HasTracks;
            var hasDuration = viewModel.Duration > TimeSpan.Zero;
            var initial = track?.Initial ?? "M";
            var muted = viewModel.IsMuted || viewModel.Volume <= 0.001;
            var coverImage = track?.CoverImage;
            var hasCover = coverImage is not null;

            _hasTracks = hasTracks;
            _volume = viewModel.Volume;
            _volumeWheelStepPercent = viewModel.VolumeWheelStepPercent;

            CurrentTitleText.Text = viewModel.CurrentTitle;
            CurrentMetaText.Text = viewModel.CurrentMeta;
            PlayerArtworkInitial.Text = initial;
            PlayerArtworkInitial.Visibility = hasCover
                ? Visibility.Collapsed
                : Visibility.Visible;
            PlayerArtworkImage.Source = coverImage;
            PlayerArtworkImage.Visibility = hasCover
                ? Visibility.Visible
                : Visibility.Collapsed;

            PlayPauseIcon.Glyph = viewModel.IsPlaying
                ? "\uF8AE"
                : "\uF5B0";
            PlayPauseButton.IsEnabled = hasTracks;
            PreviousButton.IsEnabled = hasTracks;
            NextButton.IsEnabled = hasTracks;
            ShuffleToggle.IsEnabled = hasTracks;
            RepeatToggle.IsEnabled = hasTracks;
            ShuffleToggle.IsChecked = viewModel.Shuffle;
            RepeatToggle.IsChecked = viewModel.RepeatMode != RepeatMode.Off;
            RepeatSymbolIcon.Symbol = viewModel.RepeatMode == RepeatMode.One
                ? Symbol.RepeatOne
                : Symbol.RepeatAll;
            ToolTipService.SetToolTip(RepeatToggle, viewModel.RepeatModeLabel);

            VolumeSymbolIcon.Symbol = muted
                ? Symbol.Mute
                : Symbol.Volume;
            MuteButton.IsEnabled = hasTracks;
            VolumeSlider.IsEnabled = hasTracks;
            VolumeSlider.Value = viewModel.Volume;
            VolumeText.Text = $"{Math.Round(viewModel.Volume * 100):0}%";

            CurrentTimeText.Text = TrackItem.FormatTime(viewModel.Position);
            TotalDurationText.Text = hasDuration
                ? TrackItem.FormatTime(viewModel.Duration)
                : "0:00";
            SeekSlider.IsEnabled = track is not null && hasDuration;
            SeekSlider.Value = viewModel.ProgressValue;
        }
        finally
        {
            _updatingUi = false;
        }
    }

    public void SetCompactHeight(bool compactHeight)
    {
        PlayerBarGrid.Height = compactHeight ? 76 : 88;
    }

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        PlayPauseRequested?.Invoke();
    }

    private void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        PreviousRequested?.Invoke();
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        NextRequested?.Invoke();
    }

    private void ShuffleToggle_Click(object sender, RoutedEventArgs e)
    {
        ShuffleRequested?.Invoke();
    }

    private void RepeatToggle_Click(object sender, RoutedEventArgs e)
    {
        RepeatRequested?.Invoke();
    }

    private void MuteButton_Click(object sender, RoutedEventArgs e)
    {
        MuteRequested?.Invoke();
    }

    private void VolumeControl_PointerWheelChanged(
        object sender,
        PointerRoutedEventArgs e)
    {
        if (!_hasTracks || sender is not UIElement element)
        {
            return;
        }

        var delta = e.GetCurrentPoint(element).Properties.MouseWheelDelta;
        if (delta == 0)
        {
            return;
        }

        var wheelStep = _volumeWheelStepPercent / 100;
        if (wheelStep <= 0)
        {
            e.Handled = true;
            return;
        }

        var steps = delta / MouseWheelNotchDelta;
        var targetVolume = Math.Clamp(
            Math.Round(_volume + steps * wheelStep, 6),
            0,
            1);
        VolumeRequested?.Invoke(targetVolume);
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

        SeekRequested?.Invoke(e.NewValue / 1000);
    }

    private void VolumeSlider_ValueChanged(
        object sender,
        RangeBaseValueChangedEventArgs e)
    {
        if (_updatingUi)
        {
            return;
        }

        _volume = e.NewValue;
        VolumeRequested?.Invoke(e.NewValue);
    }
}
