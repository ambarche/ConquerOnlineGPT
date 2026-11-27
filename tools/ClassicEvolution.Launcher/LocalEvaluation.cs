#if LOCAL_ALBETROS_EVALUATION
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

internal static partial class Launcher
{
    static IEnumerable<string> LocalFiles(string root, string subtree)
    {
        Ordinary(root);
        if (subtree.Length == 0)
        {
            foreach (string f in Directory.GetFiles(root)) { Ordinary(f); yield return f; }
            yield break;
        }
        string dir = Path.Combine(root, subtree);
        Ordinary(dir);
        foreach (string f in Directory.GetFiles(dir)) { Ordinary(f); yield return f; }
        foreach (string child in Directory.GetDirectories(dir))
            foreach (string f in LocalFiles(root, child.Substring(root.Length + 1))) yield return f;
    }

    static string VerifyLocal(out string runtime)
    {
        Ordinary(Root);
        string manifest = Path.Combine(Root, "local-client-manifest.txt");
        Require(Matches(manifest, LocalEvaluationPin.ManifestHash), "Local client manifest integrity check failed.");
        string app = LocalEvaluationPin.ClientRoot;
        string hostRoot = LocalEvaluationPin.RuntimeRoot;
        string content = LocalEvaluationPin.ContentRoot;
        Ordinary(app); Ordinary(hostRoot); Ordinary(content);
        runtime = Path.Combine(hostRoot, "dotnet.exe");
        var actual = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string f in LocalFiles(app, "").Concat(LocalFiles(app, "runtimes")))
            actual.Add("A|" + f.Substring(app.Length + 1), f);
        actual.Add("R|dotnet.exe", runtime);
        foreach (string f in LocalFiles(hostRoot, "host").Concat(LocalFiles(hostRoot, @"shared\Microsoft.NETCore.App")))
            actual.Add("R|" + f.Substring(hostRoot.Length + 1), f);
        string[] lines = File.ReadAllLines(manifest);
        Require(lines.Length == actual.Count, "Unexpected local client or runtime file count.");
        foreach (string line in lines)
        {
            int i = line.IndexOf('|');
            Require(i == 64 && IsHash(line.Substring(0, i)), "Invalid local manifest entry.");
            string name = line.Substring(i + 1), path;
            Require(actual.TryGetValue(name, out path), "Unexpected local manifest file.");
            Require(Matches(path, line.Substring(0, i)), "Local integrity check failed: " + Path.GetFileName(path));
            actual.Remove(name);
        }
        Require(actual.Count == 0, "Incomplete local manifest.");
        Require(File.Exists(Path.Combine(app, "OpenConquer.Client.dll")) &&
                File.Exists(Path.Combine(content, "version.dat")), "Missing local evaluation content.");
        return "5517-local";
    }

    static ProcessStartInfo LocalStartInfo(string runtime)
    {
        string app = LocalEvaluationPin.ClientRoot;
        var info = new ProcessStartInfo(runtime,
            "\"" + Path.Combine(app, "OpenConquer.Client.dll") + "\" --content-root \"" +
            LocalEvaluationPin.ContentRoot + "\" --window-size 1280x720 --window-mode resizable --presentation fit")
        {
            WorkingDirectory = app,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (string variable in new[] { "DOTNET_STARTUP_HOOKS", "DOTNET_ADDITIONAL_DEPS", "DOTNET_SHARED_STORE" })
            info.EnvironmentVariables.Remove(variable);
        info.EnvironmentVariables["DOTNET_ROOT"] = LocalEvaluationPin.RuntimeRoot;
        info.EnvironmentVariables["DOTNET_ROOT_X64"] = LocalEvaluationPin.RuntimeRoot;
        return info;
    }
}
#endif
