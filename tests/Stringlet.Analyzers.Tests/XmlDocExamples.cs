using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Stringlets.Analyzers.Tests;

/// <summary>The <c>&lt;example&gt;</c> code in the XML documentation file built beside Stringlets.dll.</summary>
internal static class XmlDocExamples
{
    private static readonly Lazy<IReadOnlyList<(string Id, string Code)>> All = new(Load);

    /// <summary>Every member's doc ID with the code of its example, in file order.</summary>
    public static IReadOnlyList<(string Id, string Code)> Examples => All.Value;

    private static List<(string Id, string Code)> Load()
    {
        string path = Path.ChangeExtension(typeof(Stringlet).Assembly.Location, ".xml");
        if (!File.Exists(path)) throw new FileNotFoundException("The XML documentation file of Stringlets is not beside the assembly.", path);
        return XDocument.Load(path).Descendants("member")
            .SelectMany(m => m.Elements("example").Elements("code").Select(c => ((string)m.Attribute("name")!, Unindent(c.Value))))
            .ToList();
    }

    /// <summary>Removes the common leading whitespace that the XML documentation file keeps from <c>///</c> lines.</summary>
    private static string Unindent(string code)
    {
        string[] lines = code.Replace("\r\n", "\n").Split('\n');
        int indent = lines.Where(l => l.Trim().Length > 0).Select(l => l.Length - l.TrimStart().Length).DefaultIfEmpty(0).Min();
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l.Substring(indent) : l.TrimStart())).Trim('\n');
    }
}
