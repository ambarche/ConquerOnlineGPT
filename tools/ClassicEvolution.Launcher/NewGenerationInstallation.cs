#if ORIGINAL_NEW_GENERATION_PORTABLE && !ORIGINAL_NEW_GENERATION
#error Select the New Generation profile for the portable installation.
#endif
#if ORIGINAL_NEW_GENERATION_PORTABLE
using System;
using System.Collections.Generic;
using System.IO;

internal static class NewGenerationInstallation
{
    internal const string StateDirectory = ".classic-evolution";
    internal const string EntryFile = "Classic Evolution Launcher.exe";
    private static readonly HashSet<string> StateFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        EntryFile, "original-client-manifest.txt", "launcher-installed.signed", "bootstrap.lock",
        "launcher.lock", "bootstrap.log", "launcher-result.log", "launcher-preferences.txt",
        "client-process.txt", "display.txt"
    };
    private static readonly string[] TemporaryPrefixes = {
        ".bootstrap-", ".preferences-", ".download-", ".patch-", ".launcher-backup-", ".original-backup-"
    };

    internal static string GameDirectory(string statePath)
    {
        var state = new DirectoryInfo(statePath);
        if (!state.Name.Equals(StateDirectory, StringComparison.OrdinalIgnoreCase) || state.Parent == null)
            throw new InvalidDataException("The portable launcher must be installed in the New Generation folder.");
        string game = state.Parent.FullName;
        string volume = Path.GetPathRoot(game);
        if (volume.Length != 3 || volume[1] != ':' || game.IndexOf(':', 2) >= 0 ||
            state.Parent.Parent == null || new DriveInfo(volume).DriveType == DriveType.Network)
            throw new InvalidDataException("Select a local New Generation installation folder.");
        for (DirectoryInfo dir = state; dir != null; dir = dir.Parent)
        {
            if (!dir.Exists || (File.GetAttributes(dir.FullName) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("The launcher installation must use existing folders without links.");
        }
        return game;
    }

    internal static bool IsLauncherPath(string relative)
    {
        int separator = relative.IndexOf('\\');
        string first = separator >= 0 ? relative.Substring(0, separator) : relative;
        return first.Equals(StateDirectory, StringComparison.OrdinalIgnoreCase) ||
            first.Equals(EntryFile, StringComparison.OrdinalIgnoreCase);
    }

    internal static void VerifyStateDirectory(string statePath)
    {
        GameDirectory(statePath);
        foreach (string item in Directory.EnumerateFileSystemEntries(statePath))
        {
            string name = Path.GetFileName(item);
            var attributes = File.GetAttributes(item);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Unexpected link in the launcher folder: " + name);
            if ((attributes & FileAttributes.Directory) != 0 ? !name.Equals("PatchCache", StringComparison.OrdinalIgnoreCase)
                : !StateFiles.Contains(name) && !IsTemporaryStateFile(name))
                throw new InvalidDataException("Unexpected entry in the launcher folder: " + name);
        }
    }

    private static bool IsTemporaryStateFile(string name)
    {
        if (!name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (string prefix in TemporaryPrefixes)
        {
            Guid id;
            if (name.Length == prefix.Length + 36 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                Guid.TryParseExact(name.Substring(prefix.Length, 32), "N", out id)) return true;
        }
        return false;
    }
}
#endif
