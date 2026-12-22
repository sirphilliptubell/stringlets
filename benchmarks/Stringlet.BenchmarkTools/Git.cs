using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Stringlets.BenchmarkTools;

/// <summary>The few git queries the tools need, run in the repository root.</summary>
internal sealed class Git(string root)
{
    public string Run(params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string a in args) start.ArgumentList.Add(a);
        using Process p = Process.Start(start) ?? throw new InvalidOperationException("git did not start");
        string output = p.StandardOutput.ReadToEnd();
        string error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"git {string.Join(' ', args)} failed: {error.Trim()}");
        return output;
    }

    public string Head() => Run("rev-parse", "HEAD").Trim();

    /// <summary>Uncommitted (staged, unstaged or untracked) files under <paramref name="path"/>.</summary>
    public IReadOnlyList<string> DirtyFiles(string path) =>
        Run("status", "--porcelain", "--untracked-files=all", "--", path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Length > 3 ? l.Substring(3).Trim() : l.Trim()).ToArray();

    /// <summary>The changes from <paramref name="baseRef"/> to the working tree under <paramref name="path"/>, with no context lines.</summary>
    public string Diff(string baseRef, string path) => Run("diff", "--unified=0", "--no-color", "--no-renames", baseRef, "--", path);

    public IReadOnlyList<string> Untracked(string path) =>
        Run("ls-files", "--others", "--exclude-standard", "--", path).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToArray();

    public bool IsAncestor(string commit, string of)
    {
        try { Run("merge-base", "--is-ancestor", commit, of); return true; }
        catch (InvalidOperationException) { return false; }
    }
}
