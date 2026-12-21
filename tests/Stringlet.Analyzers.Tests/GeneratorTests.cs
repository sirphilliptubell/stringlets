using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Stringlets.Embedded;
using static Stringlets.Analyzers.Tests.GeneratorHarness;

namespace Stringlets.Analyzers.Tests;

/// <summary>Tests for the Stringlets.Embedded source generator (spec: stringlet-embedding).</summary>
public class GeneratorTests
{
    private const string Consumer = """
        namespace MyCsv.Parsing;

        public static class CsvParser
        {
            public static string SecondField(string line)
            {
                Stringlet s = line;
                int i = 0;
                foreach (Stringlet field in s.EnumerateSplit(','))
                {
                    if (i++ == 1) return field.Trim().ToString();
                }
                return "";
            }
        }
        """;

    private static IEnumerable<INamedTypeSymbol> TopLevelGeneratedTypes(Result result)
    {
        foreach (SyntaxTree tree in result.Generated)
        {
            SemanticModel model = result.Output.GetSemanticModel(result.Output.SyntaxTrees.Single(t => t.FilePath == tree.FilePath));
            foreach (MemberDeclarationSyntax member in model.SyntaxTree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                if (member is BaseTypeDeclarationSyntax or DelegateDeclarationSyntax && member.Parent is BaseNamespaceDeclarationSyntax)
                {
                    yield return (INamedTypeSymbol)model.GetDeclaredSymbol(member)!;
                }
            }
        }
    }

    [Test]
    [Arguments(Target.Net10)]
    [Arguments(Target.NetStandard20)]
    public async Task EmbedsIntoRootNamespaceAndCompilesCleanly(Target target)
    {
        Result result = Run(Consumer, Props(("RootNamespace", "MyCsv")), target);

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
        INamedTypeSymbol? stringlet = result.Output.GetTypeByMetadataName("MyCsv.Stringlet");
        await Assert.That(stringlet).IsNotNull();
        await Assert.That(stringlet!.DeclaredAccessibility).IsEqualTo(Accessibility.Internal);
        // The extension on string must not leak into the embedding library's public surface.
        await Assert.That(result.Output.GetTypeByMetadataName("MyCsv.StringletStringExtensions")!.DeclaredAccessibility).IsEqualTo(Accessibility.Internal);
    }

    [Test]
    public async Task EffectiveNamespaceWinsOverRootNamespace()
    {
        Result result = Run(Consumer, Props(("RootNamespace", "MyCsv"), ("StringletEffectiveNamespace", "MyCsv.Text")));

        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
        await Assert.That(result.Output.GetTypeByMetadataName("MyCsv.Text.Stringlet")).IsNotNull();
        await Assert.That(result.Output.GetTypeByMetadataName("MyCsv.Stringlet")).IsNull();
    }

    [Test]
    public async Task FallsBackToStringletsNamespace()
    {
        Result result = Run(Consumer);

        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
        await Assert.That(result.Output.GetTypeByMetadataName("Stringlets.Stringlet")).IsNotNull();
    }

    [Test]
    public async Task InternalModeLeavesNoPublicTypes()
    {
        Result result = Run(Consumer, Props(("RootNamespace", "MyCsv")));

        List<INamedTypeSymbol> types = TopLevelGeneratedTypes(result).ToList();
        await Assert.That(types.Count).IsGreaterThan(10);
        await Assert.That(types.Where(t => t.DeclaredAccessibility == Accessibility.Public).Select(t => t.ToDisplayString())).IsEmpty();
    }

    [Test]
    public async Task PublicModeKeepsPackageAccessibility()
    {
        Result result = Run(Consumer, Props(("RootNamespace", "MyCsv"), ("StringletAccessibility", "Public")));

        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
        string[] publicTypes = TopLevelGeneratedTypes(result).Where(t => t.DeclaredAccessibility == Accessibility.Public)
            .Select(t => t.Name).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
        await Assert.That(publicTypes).IsEquivalentTo(new[]
        {
            "BetweenEnumerable", "BetweenEnumerator", "Casing", "LineEnumerable", "LineEnumerator", "RegexMatchEnumerable", "RegexMatchEnumerator", "RegexSplitEnumerable",
            "RegexSplitEnumerator", "RuneEnumerator", "SplitEnumerable", "SplitEnumerator",
            "Stringlet", "StringletBuilder", "StringletBuilderRuneEnumerator", "StringletCollectionExtensions", "StringletComparer",
            "StringletDictionary", "StringletJsonConverter", "StringletPool", "StringletRegexExtensions", "StringletStringExtensions", "Keep", "ValueStringletBuilder",
        });
        await Assert.That(result.Output.GetTypeByMetadataName("MyCsv.SplitArray")!.DeclaredAccessibility).IsEqualTo(Accessibility.Internal);
    }

    [Test]
    public async Task GeneratedFilesAreMarkedAsGenerated()
    {
        Result result = Run(Consumer);

        await Assert.That(result.Generated.Length).IsEqualTo(EmbeddedSource.Files.Length + 1);
        foreach (SyntaxTree tree in result.Generated)
        {
            string text = tree.ToString();
            await Assert.That(text.StartsWith("// <auto-generated/>", StringComparison.Ordinal)).IsTrue();
            await Assert.That(text).Contains("#nullable enable");
        }
    }

    [Test]
    public async Task CompilesForConsumerWithNullableDisabledAndOldestSupportedLanguage()
    {
        Result result = Run(Consumer, Props(("RootNamespace", "MyCsv")), Target.NetStandard20,
            (LanguageVersion)(EmbedDiagnostics.MinimumLanguageVersion * 100), NullableContextOptions.Disable);

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
    }

    [Test]
    public async Task ImplicitUsingCanBeTurnedOff()
    {
        Result on = Run(Consumer, Props(("RootNamespace", "MyCsv.Text")));
        Result off = Run(Consumer, Props(("RootNamespace", "MyCsv.Text"), ("StringletImplicitUsing", "false")));

        await Assert.That(on.Errors.Select(d => d.ToString())).IsEmpty();
        await Assert.That(on.Text("GlobalUsing.g.cs")).Contains("global using global::MyCsv.Text;");
        await Assert.That(off.Generated.Any(t => t.FilePath.EndsWith("GlobalUsing.g.cs", StringComparison.Ordinal))).IsFalse();
        await Assert.That(off.Errors.Any(d => d.Id == "CS0246")).IsTrue();
    }

    [Test]
    [Arguments("protected")]
    [Arguments("")]
    public async Task InvalidAccessibilityIsOneError(string value)
    {
        // An empty value means "not set" and falls back to internal.
        Result result = Run(Consumer, Props(("StringletAccessibility", value)));

        if (value.Length == 0)
        {
            await Assert.That(result.GeneratorDiagnostics).IsEmpty();
            return;
        }

        await Assert.That(result.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(new[] { "STRINGLET100" });
        string message = result.GeneratorDiagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That(message).Contains("internal");
        await Assert.That(message).Contains("public");
        await Assert.That(result.Generated).IsEmpty();
    }

    [Test]
    [Arguments("My-Csv")]
    [Arguments("MyCsv.class")]
    [Arguments("MyCsv..Text")]
    public async Task InvalidNamespaceIsOneError(string value)
    {
        Result result = Run(Consumer, Props(("StringletEffectiveNamespace", value)));

        await Assert.That(result.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(new[] { "STRINGLET101" });
        await Assert.That(result.Generated).IsEmpty();
    }

    [Test]
    public async Task OldLanguageVersionIsOneError()
    {
        Result result = Run(Consumer, target: Target.NetStandard20, languageVersion: LanguageVersion.CSharp7_3);

        await Assert.That(result.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(new[] { "STRINGLET102" });
        string message = result.GeneratorDiagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That(message).Contains("C# 13");
        await Assert.That(message).Contains("C# 7.3");
        await Assert.That(message).Contains("<LangVersion>13</LangVersion>");
        await Assert.That(result.Generated).IsEmpty();
    }

    [Test]
    public async Task MissingSystemMemoryIsOneError()
    {
        Result result = Run(Consumer, target: Target.NetStandard20NoMemory);

        await Assert.That(result.GeneratorDiagnostics.Select(d => d.Id)).IsEquivalentTo(new[] { "STRINGLET103" });
        await Assert.That(result.GeneratorDiagnostics[0].GetMessage(System.Globalization.CultureInfo.InvariantCulture)).Contains("<PackageReference Include=\"System.Memory\" />");
        await Assert.That(result.Generated).IsEmpty();
    }

    [Test]
    public async Task PolyfillTypesAreTheAttributeShims()
    {
        await Assert.That(EmbeddedSource.PolyfillTypes).IsEquivalentTo(new[]
        {
            "System.Diagnostics.CodeAnalysis.DoesNotReturnAttribute",
            "System.Diagnostics.CodeAnalysis.MaybeNullWhenAttribute",
            "System.Diagnostics.CodeAnalysis.NotNullAttribute",
            "System.Diagnostics.CodeAnalysis.NotNullIfNotNullAttribute",
            "System.Diagnostics.CodeAnalysis.NotNullWhenAttribute",
            "System.Runtime.CompilerServices.InterpolatedStringHandlerArgumentAttribute",
            "System.Runtime.CompilerServices.InterpolatedStringHandlerAttribute",
            "System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute",
        });
    }

    private static int SourceDeclared(Result result, string metadataName) =>
        result.Output.GetTypesByMetadataName(metadataName).Count(t => t.Locations.Any(l => l.IsInSource));

    [Test]
    public async Task PolyfillsEmittedOnlyWhereMissing()
    {
        Result standard = Run(Consumer, target: Target.NetStandard20);
        Result net10 = Run(Consumer, target: Target.Net10);

        foreach (string name in EmbeddedSource.PolyfillTypes)
        {
            await Assert.That(SourceDeclared(standard, name)).IsEqualTo(1);
            await Assert.That(SourceDeclared(net10, name)).IsEqualTo(0);
        }
    }

    [Test]
    public async Task PolyfillsSkippedWhenTargetHasThemButGuardsDoNot()
    {
        // Like netstandard2.1: "#if !NETCOREAPP3_0_OR_GREATER" is true, yet the attributes already exist.
        Result result = Run(Consumer, target: Target.Net10, symbols: Symbols(Target.NetStandard20));

        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
        foreach (string name in EmbeddedSource.PolyfillTypes)
        {
            await Assert.That(SourceDeclared(result, name)).IsEqualTo(0);
        }
    }

    private const string OwnPolyfills = """
        namespace System.Diagnostics.CodeAnalysis
        {
            [AttributeUsage(AttributeTargets.Method, Inherited = false)] internal sealed class DoesNotReturnAttribute : Attribute { }
            [AttributeUsage(AttributeTargets.Parameter, Inherited = false)] internal sealed class NotNullWhenAttribute : Attribute { public NotNullWhenAttribute(bool returnValue) { } }
            [AttributeUsage(AttributeTargets.Parameter, Inherited = false)] internal sealed class MaybeNullWhenAttribute : Attribute { public MaybeNullWhenAttribute(bool returnValue) { } }
            [AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter | AttributeTargets.ReturnValue, Inherited = false)] internal sealed class NotNullAttribute : Attribute { }
            [AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.ReturnValue, AllowMultiple = true, Inherited = false)] internal sealed class NotNullIfNotNullAttribute : Attribute { public NotNullIfNotNullAttribute(string parameterName) { } }
        }
        namespace System.Runtime.CompilerServices
        {
            [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, Inherited = false)] internal sealed class OverloadResolutionPriorityAttribute : Attribute { public OverloadResolutionPriorityAttribute(int priority) { } }
            [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)] internal sealed class InterpolatedStringHandlerAttribute : Attribute { }
            [AttributeUsage(AttributeTargets.Parameter, Inherited = false)] internal sealed class InterpolatedStringHandlerArgumentAttribute : Attribute { public InterpolatedStringHandlerArgumentAttribute(string argument) { } public InterpolatedStringHandlerArgumentAttribute(params string[] arguments) { } }
        }
        """;

    [Test]
    [Arguments("false")]
    [Arguments("true")]
    public async Task ConsumerPolyfillsDoNotClash(string embedPolyfills)
    {
        // With "false" the opt-out drops ours; with "true" ours are skipped because the consumer's are visible.
        Result result = Run(Consumer, Props(("StringletEmbedPolyfills", embedPolyfills)), Target.NetStandard20, extraSource: OwnPolyfills);

        await Assert.That(result.GeneratorDiagnostics).IsEmpty();
        await Assert.That(result.Errors.Select(d => d.ToString())).IsEmpty();
    }

    [Test]
    public async Task TwoLibrariesSharingInternalsDoNotClash()
    {
        Result a = Run(Consumer.Replace("namespace MyCsv.Parsing;", "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"LibB\")]\nnamespace LibA;"),
            Props(("RootNamespace", "LibA")), Target.NetStandard20, assemblyName: "LibA");
        await Assert.That(a.Errors.Select(d => d.ToString())).IsEmpty();

        using var stream = new MemoryStream();
        await Assert.That(a.Output.Emit(stream).Success).IsTrue();
        MetadataReference libA = MetadataReference.CreateFromImage(stream.ToArray());

        Result b = Run(Consumer.Replace("namespace MyCsv.Parsing;", "namespace LibB;"),
            Props(("RootNamespace", "LibB")), Target.NetStandard20, assemblyName: "LibB", extraReferences: new[] { libA });

        await Assert.That(b.GeneratorDiagnostics).IsEmpty();
        await Assert.That(b.Errors.Select(d => d.ToString())).IsEmpty();
    }
}
