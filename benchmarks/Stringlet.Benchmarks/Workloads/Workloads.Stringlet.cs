using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stringlets.Benchmarks;

// README benchmark workloads. The two Workloads.*.cs files must differ only in type names (WorkloadSourceTests).
internal static class Workloads_Stringlet
{
    private static readonly char[] Punctuation = ".,;:!?\"'()[]-_*’‘“”—".ToCharArray();

    public static Dictionary<Stringlet, int> WordFrequency(Stringlet text)
    {
        var counts = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase);
        foreach (Stringlet line in text.Split('\n'))
        {
            foreach (Stringlet word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                Stringlet trimmed = word.Trim(Punctuation);
                if (trimmed.Length == 0) continue;
                counts[trimmed] = counts.GetValueOrDefault(trimmed) + 1;
            }
        }
        return counts;
    }

    public static Dictionary<Stringlet, decimal> CsvTotalsByCity(Stringlet csv)
    {
        var totals = new Dictionary<Stringlet, decimal>();
        Stringlet[] lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            Stringlet[] fields = lines[i].Split(',');
            Stringlet city = fields[2];
            decimal amount = decimal.Parse(fields[3], CultureInfo.InvariantCulture);
            totals[city] = totals.GetValueOrDefault(city) + amount;
        }
        return totals;
    }

    public static Dictionary<Stringlet, int> ErrorsByComponent(Stringlet log)
    {
        var counts = new Dictionary<Stringlet, int>();
        foreach (Stringlet line in log.Split('\n'))
        {
            if (!line.Contains("[ERROR]")) continue;
            int close = line.IndexOf(']');
            int colon = line.IndexOf(':', close);
            Stringlet component = line.Substring(close + 2, colon - close - 2);
            counts[component] = counts.GetValueOrDefault(component) + 1;
        }
        return counts;
    }
}
