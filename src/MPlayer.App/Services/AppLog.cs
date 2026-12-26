// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Services;

public static class AppLog
{
    private static readonly object _gate = new();

    public static void EnsureLogFile()
    {
        try
        {
            Directory.CreateDirectory(AppPaths.CacheDirectory);
            if (!File.Exists(AppPaths.LogPath))
            {
                using var _ = File.Create(AppPaths.LogPath);
            }
        }
        catch
        {
            // Diagnostics must never prevent the player from starting.
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception exception) =>
        Write("ERROR", $"{message}: {exception}");

    private static void Write(string level, string message)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.CacheDirectory);
            var line = $"{DateTimeOffset.Now:O} [{level}] {message}{Environment.NewLine}";

            lock (_gate)
            {
                File.AppendAllText(AppPaths.LogPath, line);
            }
        }
        catch
        {
            // Diagnostics must never prevent the player from starting.
        }
    }
}
