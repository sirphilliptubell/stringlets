using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Stringlets.Analyzers.Tests;

internal static class Harness
{
    private const string Usings = "using System;\nusing System.IO;\nusing System.Text;\nusing System.Collections.Generic;\nusing Stringlets;\n";

    private static readonly ImmutableArray<MetadataReference> References = BuildReferences();

    private static ImmutableArray<MetadataReference> BuildReferences()
    {
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) is "mscorlib.dll" or "netstandard.dll")
            .ToList();
        paths.Add(typeof(Stringlet).Assembly.Location);
        return paths.Distinct().Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToImmutableArray();
    }

    public static Document CreateDocument(string body)
    {
        var workspace = new AdhocWorkspace();
        Project project = workspace.AddProject("Test", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Latest))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithMetadataReferences(References);
        return project.AddDocument("Test.cs", Usings + body);
    }

    /// <summary>Runs <paramref name="analyzer"/> (STRINGLET001's by default) and returns its diagnostics and the compiler errors.</summary>
    public static async Task<(ImmutableArray<Diagnostic> Analyzer, ImmutableArray<Diagnostic> Errors)> DiagnoseAsync(Document document, DiagnosticAnalyzer? analyzer = null)
    {
        Compilation compilation = (await document.Project.GetCompilationAsync())!;
        ImmutableArray<Diagnostic> diagnostics = await compilation
            .WithAnalyzers(ImmutableArray.Create(analyzer ?? new BoxedStringletAnalyzer()), document.Project.AnalyzerOptions)
            .GetAnalyzerDiagnosticsAsync();
        ImmutableArray<Diagnostic> errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToImmutableArray();
        return (diagnostics, errors);
    }

    /// <summary>
    /// A document whose project compiles Stringlet the way Stringlets.Embedded does, under <c>MyCsv.Text</c>, for
    /// <paramref name="target"/>; <paramref name="source"/> is the whole file and should import <c>MyCsv.Text</c>.
    /// </summary>
    public static Document CreateEmbeddedDocument(string source, GeneratorHarness.Target target = GeneratorHarness.Target.Net10)
    {
        GeneratorHarness.Result generated = GeneratorHarness.Run(source, GeneratorHarness.Props(("StringletEffectiveNamespace", "MyCsv.Text")), target);
        var workspace = new AdhocWorkspace();
        Project project = workspace.AddProject("MyCsv", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(LanguageVersion.Latest, preprocessorSymbols: GeneratorHarness.Symbols(target)))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions(new Dictionary<string, ReportDiagnostic> { ["CS1701"] = ReportDiagnostic.Suppress, ["CS1702"] = ReportDiagnostic.Suppress }))
            .WithMetadataReferences(GeneratorHarness.References(target));
        foreach (SyntaxTree tree in generated.Generated)
        {
            project = project.AddDocument(Path.GetFileName(tree.FilePath), tree.ToString()).Project;
        }

        project = project.AddAnalyzerConfigDocument(".globalconfig",
            Microsoft.CodeAnalysis.Text.SourceText.From("is_global = true\nbuild_property.StringletEffectiveNamespace = MyCsv.Text\n"),
            filePath: "/MyCsv/.globalconfig").Project;
        return project.AddDocument("Use.cs", source);
    }

    /// <summary>Applies the single offered fix for <paramref name="diagnostic"/> and returns the fixed document (or null when none is offered).</summary>
    public static async Task<Document?> FixAsync(Document document, Diagnostic diagnostic, CodeFixProvider? provider = null)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
        await (provider ?? new AsSpanCodeFixProvider()).RegisterCodeFixesAsync(context);
        if (actions.Count == 0)
        {
            return null;
        }

        ImmutableArray<CodeActionOperation> operations = await actions.Single().GetOperationsAsync(CancellationToken.None);
        Solution changed = operations.OfType<ApplyChangesOperation>().Single().ChangedSolution;
        return changed.GetDocument(document.Id);
    }

    public static async Task<string> BodyAsync(Document document) => (await document.GetTextAsync()).ToString().Substring(Usings.Length);
}
