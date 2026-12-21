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
/// Compiles C# statements against Stringlet, runs them, and checks every <c>Console.WriteLine(x); // value</c> line:
/// the comment is an assertion on the printed value. Shared by the documentation snippets and the XML doc examples.
/// </summary>
internal static class SnippetRunner
{
    private static readonly Regex Claim = new(@"^(\s*)Console\.WriteLine\((.*)\);\s*//\s*(.+?)\s*$", RegexOptions.Multiline);

    /// <summary>The statements' compiler errors (empty when they compile), and the expected and printed values.</summary>
    public static async Task<(List<string> Errors, List<string> Expected, List<string> Printed)> RunAsync(string code)
    {
        var checks = new List<string>();
        string body = Claim.Replace(code, m =>
        {
            checks.Add(ExpectedOutput(m.Groups[3].Value));
            return $"{m.Groups[1].Value}__Check({checks.Count - 1}, ({m.Groups[2].Value}).ToString());";
        });
        List<string> expected = checks.Select((c, i) => i + ":" + c).ToList();

        string source = $$"""
            using System;
            using System.Collections.Generic;
            using System.Globalization;
            using System.IO;
            using System.Linq;
            using System.Text;
            using System.Text.RegularExpressions;
            using System.Threading.Tasks;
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

                public static async Task Run()
                {
                    // A block, so ref struct locals (ValueStringletBuilder, spans) end before the await.
                    {
            {{body}}
                    }
                    await Task.CompletedTask;
                }
            }
            """;

        Compilation compilation = (await Harness.CreateDocument("").Project
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .AddDocument("Snippet.cs", source).Project.GetCompilationAsync())!;
        using var pe = new MemoryStream();
        var emit = compilation.Emit(pe);
        var errors = emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        if (errors.Count > 0) return (errors, expected, new List<string>());

        Type snippet = System.Reflection.Assembly.Load(pe.ToArray()).GetType("Snippet")!;
        await (Task)snippet.GetMethod("Run")!.Invoke(null, null)!;
        var printed = (List<string>)snippet.GetField("Printed")!.GetValue(null)!;
        return (errors, expected, printed);
    }

    /// <summary>"6" -> 6, "True" -> True, "\"uick B\" (allocates the result)" -> uick B.</summary>
    private static string ExpectedOutput(string comment)
    {
        Match quoted = Regex.Match(comment, "^\"(.*?)\"");
        if (quoted.Success) return quoted.Groups[1].Value;
        int paren = comment.IndexOf(" (", StringComparison.Ordinal);
        return paren >= 0 ? comment.Substring(0, paren) : comment;
    }
}
