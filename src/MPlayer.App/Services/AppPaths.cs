// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Services;

public static class AppPaths
{
    private static readonly Lazy<string> _resolvedDataDirectory =
        new(ResolveDataDirectory);

    public static string DataDirectory => _resolvedDataDirectory.Value;

    public static string CacheDirectory => Path.Combine(DataDirectory, "cache");

    public static string CoversDirectory => Path.Combine(CacheDirectory, "covers");

    public static string LogPath => Path.Combine(CacheDirectory, "mplayer.log");

    public static string PlaybackStatesPath =>
        Path.Combine(CacheDirectory, "playback-states.json");

    public static string UserDataDirectory => Path.Combine(DataDirectory, "userdata");

    public static string ConfigDirectory => Path.Combine(UserDataDirectory, "config");

    public static string AutoExecPath => Path.Combine(ConfigDirectory, "autoexec.json");

    public static string PlaylistsDirectory => Path.Combine(UserDataDirectory, "playlists");

    public static string LibraryPath => Path.Combine(PlaylistsDirectory, "library.json");

    private static string ResolveDataDirectory()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var preferred = Path.Combine(localAppData, "MPlayer");
        if (TryPrepareDataRoot(preferred))
        {
            return preferred;
        }

        var portable = Path.Combine(AppContext.BaseDirectory, "MPlayerData");
        if (TryPrepareDataRoot(portable))
        {
            return portable;
        }

        var temporary = Path.Combine(Path.GetTempPath(), "MPlayer");
        CreateSubdirectories(temporary);
        return temporary;
    }

    private static bool TryPrepareDataRoot(string path)
    {
        try
        {
            CreateSubdirectories(path);
            var probePath = Path.Combine(path, $".write-test-{Environment.ProcessId}");
            File.WriteAllText(probePath, string.Empty);
            File.Delete(probePath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void CreateSubdirectories(string path)
    {
        Directory.CreateDirectory(path);
        Directory.CreateDirectory(Path.Combine(path, "cache"));
        Directory.CreateDirectory(Path.Combine(path, "cache", "covers"));
        Directory.CreateDirectory(Path.Combine(path, "userdata"));
        Directory.CreateDirectory(Path.Combine(path, "userdata", "config"));
        Directory.CreateDirectory(Path.Combine(path, "userdata", "playlists"));
    }
}
