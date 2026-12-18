using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Stringlets.Analyzers.Tests;

/// <summary>STRINGLET001 and its fix when Stringlet is embedded under another namespace (spec: stringlet-embedding).</summary>
public class EmbeddedAnalyzerTests
{
    private const string Source = """
        using System;

        namespace MyCsv.Parsing;

        static class Sink
        {
            public static void Put(object value) { }
            public static void Put(ReadOnlySpan<char> value, int padding = 0) { }
        }

        static class Use
        {
            public static void Run()
            {
                Stringlet s = "abc";
                Sink.Put(s);
            }
        }
        """;

    private static Document CreateDocument(bool withNamespaceSetting)
    {
        // Generate the embedded source exactly as the build would, then put it in a workspace next to the consumer.
        GeneratorHarness.Result generated = GeneratorHarness.Run(Source, GeneratorHarness.Props(("StringletEffectiveNamespace", "MyCsv.Text")));
        var workspace = new AdhocWorkspace();
        Project project = workspace.AddProject("MyCsv", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: GeneratorHarness.Symbols(GeneratorHarness.Target.Net10)))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithMetadataReferences(GeneratorHarness.s_net10);
        foreach (SyntaxTree tree in generated.Generated)
        {
            project = project.AddDocument(System.IO.Path.GetFileName(tree.FilePath), tree.ToString()).Project;
        }

        if (withNamespaceSetting)
        {
            project = project.AddAnalyzerConfigDocument(".globalconfig",
                SourceText.From("is_global = true\nbuild_property.StringletEffectiveNamespace = MyCsv.Text\n"),
                filePath: "/MyCsv/.globalconfig").Project;
        }

        return project.AddDocument("Use.cs", Source);
    }

    private static async Task<(ImmutableArray<Diagnostic> Analyzer, ImmutableArray<Diagnostic> Errors)> DiagnoseAsync(Document document)
    {
        Compilation compilation = (await document.Project.GetCompilationAsync())!;
        ImmutableArray<Diagnostic> analyzer = await compilation
            .WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new BoxedStringletAnalyzer()), document.Project.AnalyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
        return (analyzer, compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToImmutableArray());
    }

    [Test]
    public async Task BoxingFlaggedAndFixedUnderRenamedNamespace()
    {
        Document document = CreateDocument(withNamespaceSetting: true);
        (ImmutableArray<Diagnostic> diagnostics, ImmutableArray<Diagnostic> errors) = await DiagnoseAsync(document);

        await Assert.That(errors.Select(e => e.ToString())).IsEmpty();
        Diagnostic diagnostic = diagnostics.Single();
        await Assert.That(diagnostic.Id).IsEqualTo("STRINGLET001");

        Document fixedDocument = (await Harness.FixAsync(document, diagnostic))!;
        await Assert.That((await fixedDocument.GetTextAsync()).ToString()).Contains("Sink.Put(s.AsSpan());");
        (ImmutableArray<Diagnostic> after, ImmutableArray<Diagnostic> afterErrors) = await DiagnoseAsync(fixedDocument);
        await Assert.That(after).IsEmpty();
        await Assert.That(afterErrors).IsEmpty();
    }

    [Test]
    public async Task NamespaceSettingIsWhatFindsTheEmbeddedType()
    {
        // Control: without the MSBuild-provided namespace the analyzer only knows Stringlets.Stringlet.
        (ImmutableArray<Diagnostic> diagnostics, _) = await DiagnoseAsync(CreateDocument(withNamespaceSetting: false));

        await Assert.That(diagnostics).IsEmpty();
    }
}
