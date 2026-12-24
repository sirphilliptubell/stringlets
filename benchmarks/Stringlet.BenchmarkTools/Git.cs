using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Formats.Tar;
using System.IO;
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

    /// <summary>Files under <paramref name="path"/> that differ from <paramref name="baseRef"/> in the working tree, untracked ones included.</summary>
    public IReadOnlyList<string> ChangedFiles(string baseRef, string path) =>
        (Run("diff", "--name-only", "--no-renames", baseRef, "--", path) + Run("ls-files", "--others", "--exclude-standard", "--", path))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).ToArray();

    /// <summary>The <c>.cs</c> files under <paramref name="folder"/> ('/'-separated) as they were at <paramref name="commit"/>.</summary>
    public SourceText[] SourcesAt(string commit, string folder)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (string a in (string[])["archive", "--format=tar", commit, folder]) start.ArgumentList.Add(a);
        using Process p = Process.Start(start) ?? throw new InvalidOperationException("git did not start");
        var error = p.StandardError.ReadToEndAsync();
        var bytes = new MemoryStream();
        p.StandardOutput.BaseStream.CopyTo(bytes);
        p.WaitForExit();
        if (p.ExitCode != 0) throw new InvalidOperationException($"git archive {commit} failed: {error.Result.Trim()}");
        bytes.Position = 0;
        var sources = new List<SourceText>();
        using var tar = new TarReader(bytes);
        while (tar.GetNextEntry() is TarEntry entry)
        {
            if (entry.DataStream is null || !entry.Name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) continue;
            using var reader = new StreamReader(entry.DataStream);
            sources.Add(SourceText.Create(entry.Name.Substring(folder.TrimEnd('/').Length + 1), reader.ReadToEnd()));
        }
        return [.. sources];
    }

    public bool IsAncestor(string commit, string of)
    {
        try { Run("merge-base", "--is-ancestor", commit, of); return true; }
        catch (InvalidOperationException) { return false; }
    }
}
