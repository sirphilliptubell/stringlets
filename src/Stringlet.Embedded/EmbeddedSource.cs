using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Stringlets.Embedded;

/// <summary>The Stringlet library source files carried in this assembly as resources.</summary>
internal static class EmbeddedSource
{
    private const string Prefix = "StringletSource/";

    public sealed record SourceFile(string Path, string Text);

    private static readonly Lazy<ImmutableArray<SourceFile>> s_files = new(Load);
    private static readonly Lazy<ImmutableArray<string>> s_polyfillTypes = new(FindPolyfillTypes);

    /// <summary>Source files sorted by path (forward slashes, relative to src/Stringlet).</summary>
    public static ImmutableArray<SourceFile> Files => s_files.Value;

    /// <summary>Metadata names of the types declared outside the Stringlets namespace (attribute polyfills).</summary>
    public static ImmutableArray<string> PolyfillTypes => s_polyfillTypes.Value;

    private static ImmutableArray<SourceFile> Load()
    {
        Assembly assembly = typeof(EmbeddedSource).Assembly;
        var files = new List<SourceFile>();
        foreach (string name in assembly.GetManifestResourceNames())
        {
            string path = name.Replace('\\', '/');
            if (!path.StartsWith(Prefix, StringComparison.Ordinal))
            {
                continue;
            }

            using Stream stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            files.Add(new SourceFile(path.Substring(Prefix.Length), reader.ReadToEnd()));
        }

        return files.OrderBy(f => f.Path, StringComparer.Ordinal).ToImmutableArray();
    }

    private static ImmutableArray<string> FindPolyfillTypes()
    {
        var names = new List<string>();
        foreach (SourceFile file in Files)
        {
            // No preprocessor symbols: the polyfill guards are all "#if !NETx", so their content is active here.
            CompilationUnitSyntax root = CSharpSyntaxTree.ParseText(file.Text).GetCompilationUnitRoot();
            foreach (BaseNamespaceDeclarationSyntax ns in root.DescendantNodes().OfType<BaseNamespaceDeclarationSyntax>())
            {
                string nsName = ns.Name.ToString();
                if (nsName == EmbedOptions.DefaultNamespace)
                {
                    continue;
                }

                foreach (BaseTypeDeclarationSyntax type in ns.Members.OfType<BaseTypeDeclarationSyntax>())
                {
                    names.Add(nsName + "." + type.Identifier.ValueText);
                }
            }
        }

        return names.Distinct().OrderBy(n => n, StringComparer.Ordinal).ToImmutableArray();
    }
}
