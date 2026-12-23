// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Services;

public static class AppPaths
{
    private static readonly Lazy<string> ResolvedDataDirectory =
        new(ResolveDataDirectory);

    public static string DataDirectory => ResolvedDataDirectory.Value;

    private static string ResolveDataDirectory()
    {
        var localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        var preferred = Path.Combine(localAppData, "MPlayer");
        if (TryPrepareDirectory(preferred))
        {
            return preferred;
        }

        var portable = Path.Combine(AppContext.BaseDirectory, "MPlayerData");
        if (TryPrepareDirectory(portable))
        {
            return portable;
        }

        var temporary = Path.Combine(Path.GetTempPath(), "MPlayer");
        Directory.CreateDirectory(temporary);
        return temporary;
    }

    private static bool TryPrepareDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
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
}
