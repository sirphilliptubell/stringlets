using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace Stringlets.Analyzers.Tests;

/// <summary>STRINGLET002 and its fix (spec: stringlet-analyzers).</summary>
public class NeedlessToStringTests
{
    private const string Types = """
        static class Sink
        {
            public static void Put(object value) { }
            public static void Put(string value) { }
        }

        """;

    private static string InMethod(string statements) =>
        Types + "class C\n{\n    void M(Stringlet s, StringBuilder sb, Dictionary<string, int> d, List<string> l)\n    {\n" + statements + "\n    }\n}\n";

    private static Task<(ImmutableArray<Diagnostic> Analyzer, ImmutableArray<Diagnostic> Errors)> DiagnoseAsync(Document document) =>
        Harness.DiagnoseAsync(document, new NeedlessToStringAnalyzer());

    [Test]
    [Arguments("sb.Append(s.ToString());", "sb.Append(s.AsSpan());")]
    [Arguments("sb.Append((string)s);", "sb.Append(s.AsSpan());")]
    [Arguments("var n = int.Parse(s.ToString());", "var n = int.Parse(s);")]
    [Arguments("d.TryGetValue((string)s, out var v);", "d.TryGetValue(s, out var v);")]
    [Arguments("var found = d.ContainsKey(s.ToString());", "var found = d.ContainsKey(s);")]
    [Arguments("var b = s.StartsWith(s.ToString());", "var b = s.StartsWith(s);")]
    [Arguments("var n = int.Parse(s: s.ToString());", "var n = int.Parse(s: s);")]
    [Arguments("sb.Append(s.Slice(1).ToString());", "sb.Append(s.Slice(1).AsSpan());")]
    [Arguments("sb.Append((string)(true ? s : s));", "sb.Append((true ? s : s).AsSpan());")]
    [Arguments("string t = $\"id={s.ToString()}\";", "string t = $\"id={s}\";")]
    [Arguments("string t = $\"[{s.ToString(),8}]\";", "string t = $\"[{s,8}]\";")]
    [Arguments("string t = $\"[{(string)s,-3:x}]\";", "string t = $\"[{s,-3:x}]\";")]
    [Arguments("sb.Append($\"{s.ToString()}!\");", "sb.Append($\"{s}!\");")]
    public async Task ReportedAndFixed(string before, string after)
    {
        Document document = Harness.CreateDocument(InMethod(before));
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(document);
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        Diagnostic diagnostic = diagnostics.Single();
        await Assert.That(diagnostic.Id).IsEqualTo("STRINGLET002");
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Info);

        Document fixedDocument = (await Harness.FixAsync(document, diagnostic, new NeedlessToStringCodeFixProvider()))!;
        await Assert.That(fixedDocument).IsNotNull();
        await Assert.That(await Harness.BodyAsync(fixedDocument)).Contains(after);
        (ImmutableArray<Diagnostic> afterDiagnostics, ImmutableArray<Diagnostic> afterErrors) = await DiagnoseAsync(fixedDocument);
        await Assert.That(afterErrors.Select(e => e.ToString())).IsEmpty();
        await Assert.That(afterDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("l.Add(s.ToString());")]
    [Arguments("d.Add(s.ToString(), 1);")]
    [Arguments("Sink.Put(s.ToString());")]
    [Arguments("Console.WriteLine(\"{0}\", s.ToString());")]
    [Arguments("var t = s.ToString();")]
    [Arguments("string x = \"a\"; sb.Append(x.ToString());")]
    [Arguments("sb.Append(s.ToString(), 0, 1);")]
    [Arguments("FormattableString f = $\"{s.ToString()}\";")]
    [Arguments("IFormattable f = $\"{s.ToString()}\";")]
    public async Task NotReported(string statements)
    {
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(Harness.CreateDocument(InMethod(statements)));
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        await Assert.That(diagnostics.Select(d => d.ToString())).IsEmpty();
    }

    [Test]
    public async Task FixAllInDocument()
    {
        Document document = Harness.CreateDocument(InMethod("sb.Append(s.ToString()); var n = int.Parse((string)s); string t = $\"{s.ToString()}\";"));
        (ImmutableArray<Diagnostic> diagnostics, _) = await DiagnoseAsync(document);
        await Assert.That(diagnostics.Length).IsEqualTo(3);
        foreach (Diagnostic diagnostic in diagnostics.OrderByDescending(d => d.Location.SourceSpan.Start))
        {
            document = (await Harness.FixAsync(document, diagnostic, new NeedlessToStringCodeFixProvider()))!;
        }

        await Assert.That(await Harness.BodyAsync(document)).Contains("sb.Append(s.AsSpan()); var n = int.Parse(s); string t = $\"{s}\";");
    }

    private const string NetStandardSource = """
        using System;
        using MyCsv.Text;

        namespace MyCsv.Parsing;

        static class Use
        {
            public static string Run(Stringlet s, StringletBuilder builder)
            {
                builder.Append($"id={s.ToString()}");
                return $"id={s.ToString()}";
            }
        }
        """;

    [Test]
    public async Task NetStandardReportsOnlyHandlersThatTakeAStringlet()
    {
        Document document = Harness.CreateEmbeddedDocument(NetStandardSource, GeneratorHarness.Target.NetStandard20);
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(document);
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();

        Diagnostic diagnostic = diagnostics.Single();
        int line = diagnostic.Location.GetLineSpan().StartLinePosition.Line;
        await Assert.That((await document.GetTextAsync()).Lines[line].ToString()).Contains("builder.Append");
    }

    [Test]
    public async Task EmbeddedUnderRenamedNamespace()
    {
        const string source = """
            using System.Text;
            using MyCsv.Text;

            namespace MyCsv.Parsing;

            static class Use
            {
                public static void Run(Stringlet s, StringBuilder sb) => sb.Append(s.ToString());
            }
            """;
        Document document = Harness.CreateEmbeddedDocument(source);
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(document);
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();

        Document fixedDocument = (await Harness.FixAsync(document, diagnostics.Single(), new NeedlessToStringCodeFixProvider()))!;
        await Assert.That((await fixedDocument.GetTextAsync()).ToString()).Contains("sb.Append(s.AsSpan())");
        (ImmutableArray<Diagnostic> after, ImmutableArray<Diagnostic> afterErrors) = await DiagnoseAsync(fixedDocument);
        await Assert.That(after).IsEmpty();
        await Assert.That(afterErrors).IsEmpty();
    }
}
