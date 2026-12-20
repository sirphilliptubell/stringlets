using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace Stringlets.Analyzers.Tests;

/// <summary>STRINGLET003 and its fix (spec: stringlet-analyzers).</summary>
public class IgnoredFormatTests
{
    private static string InMethod(string statements) => "class C\n{\n    void M(Stringlet s, StringletBuilder b)\n    {\n" + statements + "\n    }\n}\n";

    private static Task<(ImmutableArray<Diagnostic> Analyzer, ImmutableArray<Diagnostic> Errors)> DiagnoseAsync(Document document) =>
        Harness.DiagnoseAsync(document, new IgnoredFormatAnalyzer());

    [Test]
    [Arguments("string t = $\"{s:U}\";", "string t = $\"{s}\";")]
    [Arguments("string t = $\"[{s,-10:x}]\";", "string t = $\"[{s,-10}]\";")]
    [Arguments("b.Append($\"{s.Slice(1):N2}\");", "b.Append($\"{s.Slice(1)}\");")]
    public async Task ReportedAndFixed(string before, string after)
    {
        Document document = Harness.CreateDocument(InMethod(before));
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(document);
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        Diagnostic diagnostic = diagnostics.Single();
        await Assert.That(diagnostic.Id).IsEqualTo("STRINGLET003");
        await Assert.That(diagnostic.Severity).IsEqualTo(DiagnosticSeverity.Info);

        Document fixedDocument = (await Harness.FixAsync(document, diagnostic, new IgnoredFormatCodeFixProvider()))!;
        await Assert.That(await Harness.BodyAsync(fixedDocument)).Contains(after);
        (ImmutableArray<Diagnostic> afterDiagnostics, ImmutableArray<Diagnostic> afterErrors) = await DiagnoseAsync(fixedDocument);
        await Assert.That(afterErrors.Select(e => e.ToString())).IsEmpty();
        await Assert.That(afterDiagnostics).IsEmpty();
    }

    [Test]
    [Arguments("string t = $\"{s}\";")]
    [Arguments("string t = $\"{s,10}\";")]
    [Arguments("string t = $\"{1:x}\";")]
    [Arguments("string t = $\"{s.Length:N0}\";")]
    public async Task NotReported(string statements)
    {
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(Harness.CreateDocument(InMethod(statements)));
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task ReportedOnNetStandard()
    {
        const string source = """
            using MyCsv.Text;

            namespace MyCsv.Parsing;

            static class Use
            {
                public static string Run(Stringlet s) => $"{s:U}";
            }
            """;
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) =
            await DiagnoseAsync(Harness.CreateEmbeddedDocument(source, GeneratorHarness.Target.NetStandard20));
        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        await Assert.That(diagnostics.Single().Id).IsEqualTo("STRINGLET003");
    }
}
