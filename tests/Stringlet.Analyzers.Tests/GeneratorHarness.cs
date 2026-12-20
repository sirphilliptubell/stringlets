using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Stringlets.Embedded;

namespace Stringlets.Analyzers.Tests;

/// <summary>Runs the Stringlets.Embedded generator on an in-memory compilation.</summary>
public static class GeneratorHarness
{
    public enum Target
    {
        /// <summary>The test host's runtime (net10.0): spans and attribute types built in.</summary>
        Net10,

        /// <summary>netstandard2.0 with System.Memory referenced.</summary>
        NetStandard20,

        /// <summary>netstandard2.0 without System.Memory.</summary>
        NetStandard20NoMemory,
    }

    internal sealed record Result(Compilation Output, ImmutableArray<Diagnostic> GeneratorDiagnostics, ImmutableArray<SyntaxTree> Generated)
    {
        public ImmutableArray<Diagnostic> Errors => Output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error || (d.Severity == DiagnosticSeverity.Warning && !d.IsSuppressed))
            .ToImmutableArray();

        public string Text(string hintSuffix) => Generated.Single(t => t.FilePath.EndsWith(hintSuffix, StringComparison.Ordinal)).ToString();
    }

    internal static Result Run(
        string source,
        Dictionary<string, string>? properties = null,
        Target target = Target.Net10,
        LanguageVersion languageVersion = LanguageVersion.Latest,
        NullableContextOptions nullable = NullableContextOptions.Enable,
        string assemblyName = "MyCsv",
        IEnumerable<MetadataReference>? extraReferences = null,
        string[]? symbols = null,
        string? extraSource = null)
    {
        var parseOptions = new CSharpParseOptions(languageVersion, preprocessorSymbols: symbols ?? Symbols(target));
        var trees = new List<SyntaxTree> { CSharpSyntaxTree.ParseText(source, parseOptions, path: "Consumer.cs") };
        if (extraSource is not null)
        {
            trees.Add(CSharpSyntaxTree.ParseText(extraSource, parseOptions, path: "Extra.cs"));
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName,
            trees,
            References(target).Concat(extraReferences ?? Array.Empty<MetadataReference>()),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable)
                .WithSpecificDiagnosticOptions(new Dictionary<string, ReportDiagnostic>
                {
                    // Reference-version noise from mixing netstandard facades; unrelated to the generated code.
                    ["CS1701"] = ReportDiagnostic.Suppress,
                    ["CS1702"] = ReportDiagnostic.Suppress,
                }));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new StringletSourceGenerator().AsSourceGenerator() },
            parseOptions: parseOptions,
            optionsProvider: new Options(properties ?? new Dictionary<string, string>()));
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation output, out ImmutableArray<Diagnostic> diagnostics);
        ImmutableArray<SyntaxTree> generated = driver.GetRunResult().GeneratedTrees;
        return new Result(output, diagnostics, generated);
    }

    public static Dictionary<string, string> Props(params (string Name, string Value)[] values) =>
        values.ToDictionary(v => "build_property." + v.Name, v => v.Value);

    internal static string[] Symbols(Target target) => target == Target.Net10
        ? Enumerable.Range(5, 6).Select(v => $"NET{v}_0_OR_GREATER").Concat(new[] { "NET", "NETCOREAPP", "NETCOREAPP3_0_OR_GREATER", "NETCOREAPP3_1_OR_GREATER", "NET10_0" }).ToArray()
        : new[] { "NETSTANDARD", "NETSTANDARD2_0", "NETSTANDARD2_0_OR_GREATER" };

    internal static readonly ImmutableArray<MetadataReference> s_net10 =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) is "mscorlib.dll" or "netstandard.dll")
            .Where(p => !Path.GetFileName(p).StartsWith("System.Private.", StringComparison.Ordinal) || Path.GetFileName(p) == "System.Private.CoreLib.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToImmutableArray();

    internal static IEnumerable<MetadataReference> References(Target target)
    {
        string refs = Path.Combine(AppContext.BaseDirectory, "refs");
        return target switch
        {
            Target.Net10 => s_net10,
            Target.NetStandard20NoMemory => new[] { MetadataReference.CreateFromFile(Path.Combine(refs, "netstandard2.0", "netstandard.dll")) },
            _ => new[] { Path.Combine(refs, "netstandard2.0", "netstandard.dll") }
                .Concat(Directory.GetFiles(Path.Combine(refs, "system.memory"), "*.dll"))
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)),
        };
    }

    private sealed class Options : AnalyzerConfigOptionsProvider
    {
        private readonly DictionaryOptions _global;

        public Options(Dictionary<string, string> values) => _global = new DictionaryOptions(values);

        public override AnalyzerConfigOptions GlobalOptions => _global;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _global;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _global;

        private sealed class DictionaryOptions : AnalyzerConfigOptions
        {
            private readonly Dictionary<string, string> _values;

            public DictionaryOptions(Dictionary<string, string> values) => _values = values;

            public override bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value!);
        }
    }
}
