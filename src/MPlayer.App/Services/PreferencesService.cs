// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using MPlayer.Models;

namespace MPlayer.Services;

public sealed class PreferencesService
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    private readonly string _statePath = AppPaths.AutoExecPath;

    public AppPreferences Load()
    {
        try
        {
            if (!File.Exists(_statePath))
            {
                var defaultValue = new AppPreferences();
                Save(defaultValue);
                return defaultValue;
            }

            var json = File.ReadAllText(_statePath);
            var preferences = JsonSerializer.Deserialize<AppPreferences>(json, _jsonOptions);
            if (preferences is not null)
            {
                return preferences;
            }

            var fallback = new AppPreferences();
            Save(fallback);
            return fallback;
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to load user preferences.", exception);
            return new AppPreferences();
        }
    }

    public void Save(AppPreferences preferences)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.ConfigDirectory);
            var temporaryPath = _statePath + ".tmp";
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(preferences, _jsonOptions));
            File.Move(temporaryPath, _statePath, true);
        }
        catch (Exception exception)
        {
            AppLog.Error("Failed to save user preferences.", exception);
        }
    }
}
