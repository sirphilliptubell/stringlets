using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stringlets.Benchmarks;

// README benchmark workloads. The two Workloads.*.cs files must differ only in type names (WorkloadSourceTests).
internal static class Workloads_string
{
    private static readonly char[] Punctuation = ".,;:!?\"'()[]-_*’‘“”—".ToCharArray();

    public static Dictionary<string, int> WordFrequency(string text)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in text.Split('\n'))
        {
            foreach (string word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = word.Trim(Punctuation);
                if (trimmed.Length == 0) continue;
                counts[trimmed] = counts.GetValueOrDefault(trimmed) + 1;
            }
        }
        return counts;
    }

    public static Dictionary<string, decimal> CsvTotalsByCity(string csv)
    {
        var totals = new Dictionary<string, decimal>();
        string[] lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 1; i < lines.Length; i++)
        {
            string[] fields = lines[i].Split(',');
            string city = fields[2];
            decimal amount = decimal.Parse(fields[3], CultureInfo.InvariantCulture);
            totals[city] = totals.GetValueOrDefault(city) + amount;
        }
        return totals;
    }

    public static Dictionary<string, int> ErrorsByComponent(string log)
    {
        var counts = new Dictionary<string, int>();
        foreach (string line in log.Split('\n'))
        {
            if (!line.Contains("[ERROR]")) continue;
            int close = line.IndexOf(']');
            int colon = line.IndexOf(':', close);
            string component = line.Substring(close + 2, colon - close - 2);
            counts[component] = counts.GetValueOrDefault(component) + 1;
        }
        return counts;
    }
}
