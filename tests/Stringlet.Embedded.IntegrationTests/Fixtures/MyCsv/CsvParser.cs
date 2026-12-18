using System.Collections.Generic;

namespace MyCsv;

/// <summary>A tiny CSV parser whose public API only uses string; Stringlet stays an internal detail.</summary>
public static class CsvParser
{
    public static string[] ParseLine(string line)
    {
        var fields = new List<string>();
        foreach (Stringlet field in new Stringlet(line).EnumerateSplit(','))
        {
            fields.Add(field.Trim().ToString());
        }

        return fields.ToArray();
    }
}
