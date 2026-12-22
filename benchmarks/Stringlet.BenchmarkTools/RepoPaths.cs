using System;
using System.IO;

namespace Stringlets.BenchmarkTools;

/// <summary>Where the repository's benchmark files live, relative to the folder holding <c>Stringlet.slnx</c>.</summary>
internal sealed class RepoPaths
{
    public RepoPaths(string root) => Root = Path.GetFullPath(root);

    public string Root { get; }

    public string LibrarySource => Path.Combine(Root, "src", "Stringlet");
    public string BenchmarkProject => Path.Combine(Root, "benchmarks", "Stringlet.Benchmarks");
    public string ReferenceSource => Path.Combine(BenchmarkProject, "Reference");
    public string CoverageFile => Path.Combine(Root, "benchmarks", "coverage.json");
    public string ResultsFolder => Path.Combine(Root, "benchmarks", "results");
    public string ReferencePage => Path.Combine(Root, "docs", "benchmarks-reference.md");
    public string ArtifactsFolder => Path.Combine(Root, "artifacts", "benchmarks-reference");

    public string ResultFile(string target) => Path.Combine(ResultsFolder, target + ".json");

    /// <summary>Finds the repository root by walking up from <paramref name="start"/> to the folder with Stringlet.slnx.</summary>
    public static RepoPaths Find(string? start = null)
    {
        var dir = new DirectoryInfo(start ?? Directory.GetCurrentDirectory());
        for (; dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Stringlet.slnx"))) return new RepoPaths(dir.FullName);
        }
        throw new InvalidOperationException("Stringlet.slnx not found above " + (start ?? Directory.GetCurrentDirectory()));
    }
}
