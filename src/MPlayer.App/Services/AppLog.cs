// Copyright 2026 MRG0721
// SPDX-License-Identifier: Apache-2.0

namespace MPlayer.Services;

public static class AppLog
{
    private static readonly object Gate = new();

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception exception) =>
        Write("ERROR", $"{message}: {exception}");

    private static void Write(string level, string message)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            var logPath = Path.Combine(AppPaths.DataDirectory, "mplayer.log");
            var line = $"{DateTimeOffset.Now:O} [{level}] {message}{Environment.NewLine}";

            lock (Gate)
            {
                File.AppendAllText(logPath, line);
            }
        }
        catch
        {
            // Diagnostics must never prevent the player from starting.
        }
    }
}
