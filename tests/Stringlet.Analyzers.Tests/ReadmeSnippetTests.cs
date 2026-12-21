using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Stringlets.Analyzers.Tests;

/// <summary>
/// Every <c>```csharp</c> block in README.md and in the guides directly under docs/ must compile against Stringlet and
/// run; a <c>Console.WriteLine(x); // value</c> comment is an assertion on the printed value. Blocks fenced as
/// <c>```cs</c> are deliberately non-compiling examples.
/// </summary>
public class ReadmeSnippetTests
{
    private static readonly Regex Fence = new(@"^```csharp\r?\n(.*?)^```", RegexOptions.Singleline | RegexOptions.Multiline);

    public static IEnumerable<Func<(string File, int Index, string Code)>> Snippets()
    {
        string root = FindRepoRoot();
        var files = new List<string> { Path.Combine(root, "README.md") };
        files.AddRange(Directory.GetFiles(Path.Combine(root, "docs"), "*.md").OrderBy(f => f, StringComparer.Ordinal));

        int total = 0;
        foreach (string file in files)
        {
            MatchCollection matches = Fence.Matches(File.ReadAllText(file));
            total += matches.Count;
            for (int i = 0; i < matches.Count; i++)
            {
                (string, int, string) snippet = (Path.GetFileName(file), i + 1, matches[i].Groups[1].Value);
                yield return () => snippet;
            }
        }

        // The guides hold most of the snippets; a count this low means the files or the fences were not found.
        if (total < 15) throw new InvalidOperationException("documentation snippets not found");
    }

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Stringlet.slnx"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("repo root not found");
    }

    [Test]
    [MethodDataSource(nameof(Snippets))]
    public async Task CompilesRunsAndPrintsWhatItClaims(string file, int index, string code)
    {
        var (errors, expected, printed) = await SnippetRunner.RunAsync(code);
        await Assert.That(errors).IsEmpty().Because($"{file} snippet #{index} must compile");
        await Assert.That(printed).IsEquivalentTo(expected);
    }
}
