// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using MPlayer.Models;

namespace MPlayer.Services;

public sealed class StateService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _statePath;

    public StateService()
    {
        _statePath = Path.Combine(AppPaths.DataDirectory, "playback-state.json");
    }

    public AppPlaybackState Load()
    {
        try
        {
            if (!File.Exists(_statePath))
            {
                return new AppPlaybackState();
            }

            var json = File.ReadAllText(_statePath);
            return JsonSerializer.Deserialize<AppPlaybackState>(json, JsonOptions)
                ?? new AppPlaybackState();
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to load playback state.", exception);
            return new AppPlaybackState();
        }
    }

    public void Save(AppPlaybackState state)
    {
        try
        {
            var directory = Path.GetDirectoryName(_statePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temporaryPath = _statePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(state, JsonOptions));
            File.Move(temporaryPath, _statePath, true);
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to save playback state.", exception);
        }
    }
}
