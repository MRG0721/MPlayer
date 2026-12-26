// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media;
using MPlayer.Engine;

namespace MPlayer.Models;

public sealed class TrackItem : INotifyPropertyChanged
{
    private string _durationText = "--:--";
    private ImageSource? _coverImage;

    public TrackItem(TrackData data)
    {
        Data = data;
        Id = data.Id;
        RootId = data.RootId;
        RelativePath = data.RelativePath;
        FilePath = data.FilePath;
        Title = data.Title;
        FileName = data.FileName;
        Extension = data.Extension;
    }

    public TrackData Data { get; }

    public string Id { get; }

    public string RootId { get; }

    public string RelativePath { get; }

    public string FilePath { get; }

    public string Title { get; }

    public string FileName { get; }

    public string Extension { get; }

    public string Initial
    {
        get
        {
            var character = Title.FirstOrDefault(value => !char.IsWhiteSpace(value));
            return character == default
                ? "M"
                : char.ToUpperInvariant(character).ToString();
        }
    }

    public ImageSource? CoverImage
    {
        get => _coverImage;
        private set
        {
            if (ReferenceEquals(_coverImage, value))
            {
                return;
            }

            _coverImage = value;
            OnPropertyChanged();
        }
    }

    public bool HasCover => CoverImage is not null;

    public string DurationText
    {
        get => _durationText;
        private set
        {
            if (_durationText == value)
            {
                return;
            }

            _durationText = value;
            OnPropertyChanged();
        }
    }

    public void SetDuration(TimeSpan duration)
    {
        DurationText = duration > TimeSpan.Zero && duration != TimeSpan.MaxValue
            ? FormatTime(duration)
            : "--:--";
    }

    public void SetCover(ImageSource coverImage)
    {
        CoverImage = coverImage;
        OnPropertyChanged(nameof(HasCover));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    public static string FormatTime(TimeSpan value)
    {
        if (value < TimeSpan.Zero || value == TimeSpan.MaxValue)
        {
            return "0:00";
        }

        var totalSeconds = (long)Math.Floor(value.TotalSeconds);
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;

        return hours > 0
            ? $"{hours}:{minutes:00}:{seconds:00}"
            : $"{minutes}:{seconds:00}";
    }
}
