using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;

namespace Stringlets.Analyzers.Tests;

public class AnalyzerTests
{
    private static string InMethod(string statements) => "class C\n{\n    void M(Stringlet s, StringBuilder sb, TextWriter w, object o)\n    {\n" + statements + "\n    }\n}\n";

    private static async Task<string> FixAllErrorsAsync(string statements)
    {
        Document document = Harness.CreateDocument(InMethod(statements));
        for (int round = 0; round < 10; round++)
        {
            (_, var errors) = await Harness.DiagnoseAsync(document);
            Diagnostic? ambiguous = errors.FirstOrDefault(e => e.Id == AsSpanCodeFixProvider.AmbiguousCallId);
            if (ambiguous is null)
            {
                await Assert.That(errors.Select(e => e.ToString()).ToList()).IsEmpty();
                return await Harness.BodyAsync(document);
            }

            document = (await Harness.FixAsync(document, ambiguous))!;
            await Assert.That(document).IsNotNull();
        }

        throw new System.InvalidOperationException("fix did not converge");
    }

    [Test]
    [Arguments("sb.Append(s);", "sb.Append(s.AsSpan());")]
    [Arguments("w.Write(s);", "w.Write(s.AsSpan());")]
    [Arguments("Console.Write(s);", "Console.Write(s.AsSpan());")]
    [Arguments("var x = string.Concat(s, s);", "var x = string.Concat(s.AsSpan(), s.AsSpan());")]
    [Arguments("sb.Append(s.Substring(1));", "sb.Append(s.Substring(1).AsSpan());")]
    [Arguments("sb.Append(true ? s : s);", "sb.Append((true ? s : s).AsSpan());")]
    public async Task AmbiguityFixInsertsAsSpanAndCompiles(string before, string after)
    {
        (_, var errors) = await Harness.DiagnoseAsync(Harness.CreateDocument(InMethod(before)));
        await Assert.That(errors.Any(e => e.Id == "CS0121")).IsTrue();
        string fixedBody = await FixAllErrorsAsync(before);
        await Assert.That(fixedBody).Contains(after);
    }

    [Test]
    public async Task NoFixForUnrelatedAmbiguity()
    {
        const string source = "class C\n{\n    static void N(int a, long b) { }\n    static void N(long a, int b) { }\n    void M() { N(1, 1); }\n}\n";
        Document document = Harness.CreateDocument(source);
        (_, var errors) = await Harness.DiagnoseAsync(document);
        Diagnostic ambiguous = errors.Single(e => e.Id == "CS0121");
        await Assert.That(await Harness.FixAsync(document, ambiguous)).IsNull();
    }

    private const string SinkType = "static class Sink\n{\n    public static void Put(object value) { }\n    public static void Put(ReadOnlySpan<char> value, int padding = 0) { }\n}\n";

    [Test]
    public async Task SilentBoxingIsReportedAndFixed()
    {
        Document document = Harness.CreateDocument(SinkType + InMethod("Sink.Put(s);"));
        (var diagnostics, var errors) = await Harness.DiagnoseAsync(document);
        await Assert.That(errors).IsEmpty();
        Diagnostic diagnostic = diagnostics.Single();
        await Assert.That(diagnostic.Id).IsEqualTo("STRINGLET001");
        Document fixedDocument = (await Harness.FixAsync(document, diagnostic))!;
        await Assert.That(await Harness.BodyAsync(fixedDocument)).Contains("Sink.Put(s.AsSpan());");
        (var after, var afterErrors) = await Harness.DiagnoseAsync(fixedDocument);
        await Assert.That(after).IsEmpty();
        await Assert.That(afterErrors).IsEmpty();
    }

    [Test]
    [Arguments("new List<object>().Add(s);")]
    [Arguments("sb.Append((object)s);")]
    [Arguments("o = s;")]
    [Arguments("Sink.Put(o);")]
    [Arguments("var t = s.ToString(); Sink.Put(t);")]
    [Arguments("var b = Equals(s, o);")]
    public async Task NoFalsePositives(string statements)
    {
        (var diagnostics, var errors) = await Harness.DiagnoseAsync(Harness.CreateDocument(SinkType + InMethod(statements)));
        await Assert.That(errors.Select(e => e.ToString()).ToList()).IsEmpty();
        await Assert.That(diagnostics).IsEmpty();
    }

    [Test]
    public async Task NoDiagnosticsWithoutStringlet()
    {
        const string source = "class C { void M(StringBuilder sb, string s) { sb.Append((object)s); } }";
        (var diagnostics, var errors) = await Harness.DiagnoseAsync(Harness.CreateDocument(source));
        await Assert.That(diagnostics).IsEmpty();
        await Assert.That(errors).IsEmpty();
    }
}
