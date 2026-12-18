using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Stringlets.Benchmarks;

/// <summary>The README's third column: the same workloads written for Stringlet's streaming enumerators (no arrays).</summary>
internal static class Workloads_Enumerator
{
    private static readonly char[] Punctuation = ".,;:!?\"'()[]-_*’‘“”—".ToCharArray();

    public static Dictionary<Stringlet, int> WordFrequency(Stringlet text)
    {
        var counts = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase);
        foreach (Stringlet line in text.EnumerateSplit('\n'))
        {
            foreach (Stringlet word in line.EnumerateSplit(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                Stringlet trimmed = word.Trim(Punctuation);
                if (trimmed.Length == 0) continue;
                CollectionsMarshal.GetValueRefOrAddDefault(counts, trimmed, out _)++;
            }
        }
        return counts;
    }

    public static Dictionary<Stringlet, decimal> CsvTotalsByCity(Stringlet csv)
    {
        var totals = new Dictionary<Stringlet, decimal>();
        bool header = true;
        foreach (Stringlet line in csv.EnumerateSplit('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (header)
            {
                header = false;
                continue;
            }

            SplitEnumerator fields = line.EnumerateSplit(',').GetEnumerator();
            fields.MoveNext();
            fields.MoveNext();
            fields.MoveNext();
            Stringlet city = fields.Current;
            fields.MoveNext();
            decimal amount = decimal.Parse(fields.Current, CultureInfo.InvariantCulture);
            CollectionsMarshal.GetValueRefOrAddDefault(totals, city, out _) += amount;
        }
        return totals;
    }

    public static Dictionary<Stringlet, int> ErrorsByComponent(Stringlet log)
    {
        var counts = new Dictionary<Stringlet, int>();
        foreach (Stringlet line in log.EnumerateLines())
        {
            if (!line.Contains("[ERROR]")) continue;
            int close = line.IndexOf(']');
            int colon = line.IndexOf(':', close);
            Stringlet component = line.Substring(close + 2, colon - close - 2);
            CollectionsMarshal.GetValueRefOrAddDefault(counts, component, out _)++;
        }
        return counts;
    }
}
