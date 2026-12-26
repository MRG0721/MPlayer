// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using MPlayer.Models;

namespace MPlayer.Services;

public static class AppDataMigration
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter()
        }
    };

    public static void MigrateLegacyFiles()
    {
        MigrateLog();
        MigrateLibrary();
        MigratePlaybackState();
    }

    private static void MigrateLog()
    {
        var legacyPath = Path.Combine(AppPaths.DataDirectory, "mplayer.log");
        if (!File.Exists(legacyPath))
        {
            return;
        }

        var mergedPath = AppPaths.LogPath + ".migrate.tmp";
        try
        {
            Directory.CreateDirectory(AppPaths.CacheDirectory);
            if (!File.Exists(AppPaths.LogPath))
            {
                File.Move(legacyPath, AppPaths.LogPath);
                return;
            }

            using (var destination = new FileStream(
                mergedPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None))
            {
                using (var existing = File.OpenRead(AppPaths.LogPath))
                {
                    existing.CopyTo(destination);
                }

                using (var legacy = File.OpenRead(legacyPath))
                {
                    legacy.CopyTo(destination);
                }
            }

            File.Move(mergedPath, AppPaths.LogPath, true);
            File.Delete(legacyPath);
        }
        catch
        {
            TryDeleteFile(mergedPath);
        }
    }

    private static void MigrateLibrary()
    {
        var legacyPath = Path.Combine(AppPaths.DataDirectory, "library.json");
        if (!File.Exists(legacyPath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(AppPaths.PlaylistsDirectory);
            if (!File.Exists(AppPaths.LibraryPath))
            {
                File.Move(legacyPath, AppPaths.LibraryPath);
                return;
            }

            if (TryReadJson<LibraryState>(AppPaths.LibraryPath, out var library)
                && library is not null)
            {
                File.Delete(legacyPath);
            }
        }
        catch
        {
            // Best-effort migration; leave the legacy file untouched on failure.
        }
    }

    private static void MigratePlaybackState()
    {
        var legacyPath = Path.Combine(AppPaths.DataDirectory, "playback-state.json");
        if (!File.Exists(legacyPath))
        {
            return;
        }

        LegacyPlaybackState? legacy;
        try
        {
            var json = File.ReadAllText(legacyPath);
            legacy = JsonSerializer.Deserialize<LegacyPlaybackState>(json, JsonOptions);
        }
        catch
        {
            return;
        }

        if (legacy is null)
        {
            return;
        }

        var playbackReady = EnsurePlaybackStateTarget(legacy);
        var preferencesReady = EnsurePreferencesTarget(legacy);
        if (playbackReady && preferencesReady)
        {
            TryDeleteFile(legacyPath);
        }
    }

    private static bool EnsurePlaybackStateTarget(LegacyPlaybackState legacy)
    {
        try
        {
            if (File.Exists(AppPaths.PlaybackStatesPath))
            {
                return TryReadJson<AppPlaybackState>(
                    AppPaths.PlaybackStatesPath,
                    out var state)
                    && state is not null;
            }

            Directory.CreateDirectory(AppPaths.CacheDirectory);
            WriteJson(
                AppPaths.PlaybackStatesPath,
                new AppPlaybackState
                {
                    CurrentTrackId = legacy.CurrentTrackId,
                    PositionSeconds = Math.Max(0, legacy.PositionSeconds)
                });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool EnsurePreferencesTarget(LegacyPlaybackState legacy)
    {
        try
        {
            if (File.Exists(AppPaths.AutoExecPath))
            {
                return TryReadJson<AppPreferences>(
                    AppPaths.AutoExecPath,
                    out var preferences)
                    && preferences is not null;
            }

            Directory.CreateDirectory(AppPaths.ConfigDirectory);
            WriteJson(
                AppPaths.AutoExecPath,
                new AppPreferences
                {
                    RepeatMode = legacy.RepeatMode,
                    Shuffle = legacy.Shuffle,
                    Volume = Math.Clamp(legacy.Volume, 0, 1),
                    IsMuted = legacy.IsMuted,
                    ThemeMode = legacy.ThemeMode,
                    TransparencyEnabled = legacy.TransparencyEnabled,
                    AccentColorHex =
                        AccentColorPalette.NormalizeHex(legacy.AccentColorHex)
                });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryReadJson<T>(string path, out T? value)
    {
        try
        {
            var json = File.ReadAllText(path);
            value = JsonSerializer.Deserialize<T>(json, JsonOptions);
            return value is not null;
        }
        catch
        {
            value = default;
            return false;
        }
    }

    private static void WriteJson<T>(string path, T value)
    {
        var temporaryPath = path + ".tmp";
        try
        {
            File.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(value, JsonOptions));
            File.Move(temporaryPath, path, true);
        }
        catch
        {
            TryDeleteFile(temporaryPath);
            throw;
        }
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }

    private sealed class LegacyPlaybackState
    {
        public string? CurrentTrackId { get; set; }

        public double PositionSeconds { get; set; }

        public RepeatMode RepeatMode { get; set; } = RepeatMode.All;

        public bool Shuffle { get; set; }

        public double Volume { get; set; } = 0.8;

        public bool IsMuted { get; set; }

        public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;

        public bool TransparencyEnabled { get; set; } = true;

        public string? AccentColorHex { get; set; }
    }
}
