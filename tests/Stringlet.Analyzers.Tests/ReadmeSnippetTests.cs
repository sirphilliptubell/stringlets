using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Stringlets.Analyzers.Tests;

/// <summary>
/// Every <c>```csharp</c> block in README.md must compile against Stringlet and run; a <c>Console.WriteLine(x); // value</c>
/// comment is an assertion on the printed value. Blocks fenced as <c>```cs</c> are deliberately non-compiling examples.
/// </summary>
public class ReadmeSnippetTests
{
    private static readonly Regex Fence = new(@"^```csharp\r?\n(.*?)^```", RegexOptions.Singleline | RegexOptions.Multiline);
    private static readonly Regex Claim = new(@"^(\s*)Console\.WriteLine\((.*)\);\s*//\s*(.+?)\s*$", RegexOptions.Multiline);

    public static IEnumerable<Func<(int Index, string Code)>> Snippets()
    {
        string readme = File.ReadAllText(Path.Combine(FindRepoRoot(), "README.md"));
        MatchCollection matches = Fence.Matches(readme);
        if (matches.Count < 5) throw new InvalidOperationException("README snippets not found");
        for (int i = 0; i < matches.Count; i++)
        {
            (int, string) snippet = (i + 1, matches[i].Groups[1].Value);
            yield return () => snippet;
        }
    }

    private static string FindRepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Stringlet.slnx"))) dir = Path.GetDirectoryName(dir);
        return dir ?? throw new InvalidOperationException("repo root not found");
    }

    /// <summary>"6" -> 6, "True" -> True, "\"uick B\" (allocates the result)" -> uick B.</summary>
    private static string ExpectedOutput(string comment)
    {
        Match quoted = Regex.Match(comment, "^\"(.*?)\"");
        if (quoted.Success) return quoted.Groups[1].Value;
        int paren = comment.IndexOf(" (", StringComparison.Ordinal);
        return paren >= 0 ? comment.Substring(0, paren) : comment;
    }

    [Test]
    [MethodDataSource(nameof(Snippets))]
    public async Task CompilesRunsAndPrintsWhatItClaims(int index, string code)
    {
        var checks = new List<string>();
        string body = Claim.Replace(code, m =>
        {
            checks.Add(ExpectedOutput(m.Groups[3].Value));
            return $"{m.Groups[1].Value}__Check({checks.Count - 1}, ({m.Groups[2].Value}).ToString());";
        });

        string source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Globalization;
            using System.Linq;
            using System.Text;
            using System.Text.RegularExpressions;
            using Stringlets;

            public static class Snippet
            {
                public static List<string> Printed = new();
                static void __Check(int index, string? value) => Printed.Add(index + ":" + value);

                // Shadows System.Console so snippets print nowhere (the test runner owns the real console).
                static class Console
                {
                    public static void WriteLine(object? value) { }
                    public static void Write(object? value) { }
                }

                public static void Run()
                {
            {{body}}
                }
            }
            """;

        Compilation compilation = (await Harness.CreateDocument("").Project
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .AddDocument("Snippet.cs", source).Project.GetCompilationAsync())!;
        using var pe = new MemoryStream();
        var emit = compilation.Emit(pe);
        var errors = emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        await Assert.That(errors).IsEmpty().Because($"README snippet #{index} must compile");

        Type snippet = System.Reflection.Assembly.Load(pe.ToArray()).GetType("Snippet")!;
        snippet.GetMethod("Run")!.Invoke(null, null);

        var printed = (List<string>)snippet.GetField("Printed")!.GetValue(null)!;
        await Assert.That(printed).IsEquivalentTo(checks.Select((c, i) => i + ":" + c).ToList());
    }
}
