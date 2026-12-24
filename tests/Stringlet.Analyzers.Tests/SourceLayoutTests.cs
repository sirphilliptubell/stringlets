using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stringlets.Embedded;

namespace Stringlets.Analyzers.Tests;

/// <summary>
/// The rules for member-family folders, <c>src/Stringlet/View/&lt;Family&gt;/</c> (spec: source-layout, CLAUDE.md "Source
/// layout"), checked on the files Stringlets.Embedded ships.
/// </summary>
public class SourceLayoutTests
{
    /// <summary>
    /// The whole-file conditions each runtime suffix allows. <c>Framework</c> has two: both mean netstandard2.0 in the
    /// package, but a project that embeds the source can target .NET Core 3.1 or .NET 5, where they differ.
    /// </summary>
    private static readonly Dictionary<string, string[]> Suffixes = new(StringComparer.Ordinal)
    {
        ["Framework"] = ["!NET6_0_OR_GREATER", "!NETCOREAPP3_0_OR_GREATER"],
        ["Net8"] = ["NET8_0_OR_GREATER && !NET10_0_OR_GREATER"],
        ["Net8Plus"] = ["NET8_0_OR_GREATER"],
        ["Net10"] = ["NET10_0_OR_GREATER"],
    };

    private static readonly string[][] SymbolSets = new[] { 0, 6, 8, 10, 11 }
        .Select(v => v == 0 ? ["NETSTANDARD2_0"] : new[] { "NETCOREAPP3_0_OR_GREATER" }.Concat(Enumerable.Range(5, v - 4).Select(n => $"NET{n}_0_OR_GREATER")).ToArray())
        .SelectMany(s => new[] { s, [.. s, "STRINGLET_UNSAFE"] }).ToArray();

    /// <summary>What a file breaks, one line each, naming the file.</summary>
    private static List<string> Problems(string path, string text)
    {
        var problems = new List<string>();
        string[] parts = path.Split('/');
        if (parts is not ["View", ..]) return problems;
        if (parts.Length != 3) return [$"{path}: belongs in a family folder, View/<Family>/."];
        string[] name = parts[2].Split('.');
        if (name.Length is < 3 or > 4 || name[0] != "Stringlet") return [$"{path}: name it Stringlet.<Family>.cs or Stringlet.<Family>.<Suffix>.cs."];

        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd().Split('\n');
        List<int[]> groups = ConditionGroups(lines);
        if (name.Length == 4)
        {
            if (!Suffixes.TryGetValue(name[2], out string[]? allowed)) return [$"{path}: unknown runtime suffix '{name[2]}'."];
            string condition = lines[0].StartsWith("#if ", StringComparison.Ordinal) ? lines[0].Substring(4).Trim() : "";
            string runtime = condition.Replace(" && STRINGLET_UNSAFE", "", StringComparison.Ordinal).Replace("STRINGLET_UNSAFE && ", "", StringComparison.Ordinal);
            bool whole = groups.Any(g => g.Length == 2 && g[0] == 1 && g[1] == lines.Length);
            if (!whole || !allowed.Contains(runtime)) problems.Add($"{path}: the whole file must be under #if {string.Join(" or #if ", allowed)}.");
        }

        foreach (string[] symbols in SymbolSets)
        {
            SyntaxNode root = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: symbols)).GetRoot();
            foreach (MemberDeclarationSyntax member in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                if (member is BaseNamespaceDeclarationSyntax or GlobalStatementSyntax) continue;
                bool ofTheView = member.Parent is TypeDeclarationSyntax { Identifier.ValueText: "Stringlet" };
                if (name.Length == 4 && ofTheView && member.Modifiers.Any(SyntaxKind.PublicKeyword))
                    problems.Add($"{path}: public members belong in the family's main file: {Signature(member)}");
                // From the signature: an attribute before it may have a condition of its own.
                int start = Line(member, member.AttributeLists.Count == 0 ? member.SpanStart : member.AttributeLists.Last().GetLastToken().GetNextToken().SpanStart);
                int end = Line(member, member.Span.End);
                foreach (int[] group in groups)
                {
                    int inside = group.Count(l => l > start && l < end);
                    if (inside != 0 && inside != group.Length) problems.Add($"{path}: the #if on line {group[0]} splits a member: {Signature(member)}");
                }
            }
        }
        return problems.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>The 1-based lines of each #if with its #elif, #else and #endif.</summary>
    private static List<int[]> ConditionGroups(string[] lines)
    {
        var groups = new List<int[]>();
        var open = new Stack<List<int>>();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimStart();
            if (line.StartsWith("#if", StringComparison.Ordinal)) open.Push([i + 1]);
            else if (line.StartsWith("#el", StringComparison.Ordinal)) open.Peek().Add(i + 1);
            else if (line.StartsWith("#endif", StringComparison.Ordinal))
            {
                List<int> group = open.Pop();
                group.Add(i + 1);
                groups.Add([.. group]);
            }
        }
        return groups;
    }

    private static int Line(SyntaxNode node, int position) => node.SyntaxTree.GetText().Lines.GetLineFromPosition(position).LineNumber + 1;

    private static string Signature(MemberDeclarationSyntax member) => member.WithAttributeLists(default).WithoutTrivia().ToString().Split('\n')[0].Trim();

    [Test]
    public async Task FamilyFoldersFollowTheLayout()
    {
        await Assert.That(EmbeddedSource.Files.SelectMany(f => Problems(f.Path, f.Text))).IsEmpty();
    }

    private static string Type(string members) => "namespace Stringlets;\npublic readonly partial struct Stringlet\n{\n" + members + "\n}\n";

    [Test]
    [Arguments("Framework", "!NET6_0_OR_GREATER")]
    [Arguments("Framework", "STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER")]
    [Arguments("Net8", "NET8_0_OR_GREATER && !NET10_0_OR_GREATER")]
    [Arguments("Net8Plus", "NET8_0_OR_GREATER")]
    [Arguments("Net10", "NET10_0_OR_GREATER && STRINGLET_UNSAFE")]
    public async Task ASuffixTakesItsCondition(string suffix, string condition)
    {
        await Assert.That(Problems($"View/A/Stringlet.A.{suffix}.cs", $"#if {condition}\n{Type("    private int B() => 1;")}#endif\n")).IsEmpty();
    }

    [Test]
    [Arguments("#if NET8_0_OR_GREATER\n", "#endif\n")] // another suffix's condition
    [Arguments("", "")]
    [Arguments("#if !NET6_0_OR_GREATER\n#endif\n", "")] // not around the whole file
    [Arguments("#if !NET6_0_OR_GREATER\n", "#else\n#endif\n")]
    public async Task ASuffixWithoutItsConditionFails(string before, string after)
    {
        List<string> problems = Problems("View/A/Stringlet.A.Framework.cs", before + Type("    private int B() => 1;") + after);
        await Assert.That(problems.Count).IsEqualTo(1);
        await Assert.That(problems[0]).StartsWith("View/A/Stringlet.A.Framework.cs: the whole file must be under");
    }

    [Test]
    [Arguments("View/A/Stringlet.A.Net9.cs", "unknown runtime suffix 'Net9'")]
    [Arguments("View/Stringlet.A.cs", "belongs in a family folder")]
    [Arguments("View/A/Other.cs", "name it")]
    public async Task AMisnamedFileFails(string path, string problem)
    {
        List<string> problems = Problems(path, Type(""));
        await Assert.That(problems.Count).IsEqualTo(1);
        await Assert.That(problems[0]).StartsWith(path + ": " + problem);
    }

    [Test]
    public async Task APublicMemberInASuffixedFileFails()
    {
        List<string> problems = Problems("View/A/Stringlet.A.Net10.cs", $"#if NET10_0_OR_GREATER\n{Type("    public int B() => 1;")}#endif\n");
        await Assert.That(problems).IsEquivalentTo(new[] { "View/A/Stringlet.A.Net10.cs: public members belong in the family's main file: public int B() => 1;" });
    }

    [Test]
    public async Task AConditionThatSplitsAMemberFails()
    {
        List<string> problems = Problems("View/A/Stringlet.A.cs", Type("    public int B()\n    {\n#if NET10_0_OR_GREATER\n        return C();\n    }\n\n    private int C()\n    {\n        return 1;\n#else\n        return 2;\n#endif\n    }"));
        await Assert.That(problems).Contains("View/A/Stringlet.A.cs: the #if on line 6 splits a member: public int B()");
    }

    [Test]
    public async Task ConditionsAroundWholeMembersStatementsAndAttributesPass()
    {
        await Assert.That(Problems("View/A/Stringlet.A.cs", Type("""
            #if STRINGLET_UNSAFE && NET5_0_OR_GREATER
                [System.Runtime.CompilerServices.SkipLocalsInit]
            #endif
                public int B()
                {
            #if NET10_0_OR_GREATER
                    return C();
            #else
                    return 2;
            #endif
                }

            #if NET10_0_OR_GREATER
                private int C() => 1;
            #else
                private int D() => 1;
            #endif
            """))).IsEmpty();
    }
}
