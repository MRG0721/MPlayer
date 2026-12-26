// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using MPlayer.Models;

namespace MPlayer.Services;

public sealed class PlaybackStateService
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _statePath = AppPaths.PlaybackStatesPath;

    public AppPlaybackState Load()
    {
        try
        {
            if (!File.Exists(_statePath))
            {
                var defaultValue = new AppPlaybackState();
                Save(defaultValue);
                return defaultValue;
            }

            var json = File.ReadAllText(_statePath);
            var state = JsonSerializer.Deserialize<AppPlaybackState>(json, _jsonOptions);
            if (state is not null)
            {
                return state;
            }

            var fallback = new AppPlaybackState();
            Save(fallback);
            return fallback;
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to load playback cache state.", exception);
            return new AppPlaybackState();
        }
    }

    public void Save(AppPlaybackState state)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.CacheDirectory);
            var temporaryPath = _statePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(state, _jsonOptions));
            File.Move(temporaryPath, _statePath, true);
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to save playback cache state.", exception);
        }
    }
}
