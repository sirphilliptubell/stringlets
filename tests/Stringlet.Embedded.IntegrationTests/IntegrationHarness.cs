using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Stringlets.Embedded.IntegrationTests;

/// <summary>Result of one dotnet command.</summary>
internal sealed record DotnetResult(int ExitCode, string Output)
{
    private static readonly Regex DiagnosticPattern = new(@":\s+(error|warning)\s+([A-Z]+[0-9]+)\s*:", RegexOptions.Compiled);

    public string[] Errors => Ids("error");

    public string[] Warnings => Ids("warning");

    private string[] Ids(string severity) => DiagnosticPattern.Matches(Output).Where(m => m.Groups[1].Value == severity)
        .Select(m => m.Groups[2].Value).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();

    public override string ToString() => $"exit {ExitCode}\n{Output}";
}

/// <summary>
/// Shared environment: an isolated NuGet cache, a local feed holding freshly packed Stringlets packages, and a scratch
/// folder where fixture projects are copied and built.
/// </summary>
internal static class IntegrationHarness
{
    /// <summary>Version stamped on the packages under test. Their cache folders are wiped before each run.</summary>
    public const string PackageVersion = "99.0.0-it";

    private static readonly Lazy<Task<string>> s_environment = new(CreateEnvironmentAsync);
    private static int s_counter;

    public static string RepoRoot { get; } = FindRepoRoot();

    private static string Root => Path.Combine(Path.GetTempPath(), "stringlet-embedded-it");

    private static string Packages => Path.Combine(Root, "packages");

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Stringlet.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("repo root not found");
    }

    /// <summary>Copies a fixture into a fresh folder of the run and returns that folder.</summary>
    public static async Task<string> FixtureAsync(string name)
    {
        string run = await s_environment.Value;
        string target = Path.Combine(run, $"{Interlocked.Increment(ref s_counter):D2}-{name.Replace('/', '-')}");
        CopyDirectory(Path.Combine(RepoRoot, "tests", "Stringlet.Embedded.IntegrationTests", "Fixtures", name), target);
        return target;
    }

    /// <summary>The local package feed of the current run (fixtures can pack into it).</summary>
    public static async Task<string> FeedAsync() => Path.Combine(await s_environment.Value, "feed");

    public static Task<DotnetResult> DotnetAsync(string workingDirectory, params string[] args) =>
        RunAsync(workingDirectory, args.Concat(new[] { "-nodeReuse:false", "-p:UseSharedCompilation=false", $"-p:StringletTestVersion={PackageVersion}" }));

    private static async Task<string> CreateEnvironmentAsync()
    {
        Directory.CreateDirectory(Root);
        foreach (string old in Directory.GetDirectories(Root, "run-*"))
        {
            TryDelete(old);
        }

        // Fresh copies of the packages under test; everything else in the isolated cache is reused between runs.
        foreach (string id in new[] { "stringlets", "stringlets.embedded", "mycsv" })
        {
            TryDelete(Path.Combine(Packages, id));
        }

        string run = Path.Combine(Root, "run-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture));
        string feed = Path.Combine(run, "feed");
        Directory.CreateDirectory(feed);

        // Stop MSBuild from picking up anything above the run folder (the repo's Directory.Build.props etc.).
        foreach (string file in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
        {
            File.WriteAllText(Path.Combine(run, file), "<Project />\n");
        }

        File.WriteAllText(Path.Combine(run, "nuget.config"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <configuration>
              <packageSources>
                <clear />
                <add key="local" value="{feed}" />
                <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
              </packageSources>
            </configuration>
            """);

        foreach (string project in new[] { "src/Stringlet.Embedded", "src/Stringlet" })
        {
            DotnetResult pack = await RunAsync(RepoRoot, new[]
            {
                "pack", project, "-c", "Release", "-o", feed, "-nodeReuse:false", $"-p:MinVerVersionOverride={PackageVersion}",
            });
            if (pack.ExitCode != 0)
            {
                throw new InvalidOperationException($"Packing {project} failed:\n{pack}");
            }
        }

        return run;
    }

    private static async Task<DotnetResult> RunAsync(string workingDirectory, IEnumerable<string> args)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (string arg in args)
        {
            info.ArgumentList.Add(arg);
        }

        // The test host runs inside "dotnet test"; its MSBuild variables would leak into the child builds.
        foreach (string key in info.Environment.Keys.Where(k => k.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            info.Environment.Remove(key);
        }

        info.Environment["NUGET_PACKAGES"] = Packages;
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";

        using var process = Process.Start(info)!;
        var output = new StringBuilder();
        Task stdout = PumpAsync(process.StandardOutput, output);
        Task stderr = PumpAsync(process.StandardError, output);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(10));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet {string.Join(" ", args)} timed out:\n{output}");
        }

        await Task.WhenAll(stdout, stderr);
        return new DotnetResult(process.ExitCode, output.ToString());
    }

    private static async Task PumpAsync(StreamReader reader, StringBuilder sink)
    {
        string? line;
        while ((line = await reader.ReadLineAsync()) is not null)
        {
            lock (sink)
            {
                sink.AppendLine(line);
            }
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        foreach (string dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(dir.Replace(source, target, StringComparison.Ordinal));
        }

        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            if (relative.StartsWith("bin", StringComparison.Ordinal) || relative.StartsWith("obj", StringComparison.Ordinal))
            {
                continue;
            }

            File.Copy(file, Path.Combine(target, relative), overwrite: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
