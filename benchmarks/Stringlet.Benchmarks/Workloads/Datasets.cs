using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Stringlets.Benchmarks;

/// <summary>Benchmark inputs. The CSV and log generators are seeded and produce byte-identical output on every run and runtime.</summary>
public static class Datasets
{
    public static string MobyDick(string? directory = null) =>
        File.ReadAllText(Path.Combine(directory ?? AppContext.BaseDirectory, "data", "moby-dick.txt")).Replace("\r\n", "\n");

    private static readonly string[] Cities = { "Nantucket", "New Bedford", "Boston", "Salem", "Sag Harbor", "Edgartown", "Provincetown", "Mystic" };
    private static readonly string[] Names = { "Ishmael", "Ahab", "Starbuck", "Stubb", "Flask", "Queequeg", "Tashtego", "Daggoo", "Pip", "Fedallah" };
    private static readonly string[] Levels = { "INFO", "INFO", "INFO", "DEBUG", "DEBUG", "WARN", "ERROR" };
    private static readonly string[] Components = { "harpoon", "rigging", "galley", "lookout", "hold", "helm", "tryworks" };

    /// <summary>~100k rows: <c>id,name,city,amount,date</c>, with a header line.</summary>
    public static string Csv(int rows = 100_000)
    {
        var random = new XorShift(2701);
        var sb = new StringBuilder(rows * 48);
        sb.Append("id,name,city,amount,date\n");
        for (int i = 1; i <= rows; i++)
        {
            sb.Append(i).Append(',')
              .Append(Names[random.Next(Names.Length)]).Append(',')
              .Append(Cities[random.Next(Cities.Length)]).Append(',')
              .Append((random.Next(1_000_000) / 100m).ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(new DateTime(1851, 1, 1).AddDays(random.Next(3650)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>~200k lines: <c>timestamp [LEVEL] component: message key=value</c>.</summary>
    public static string Log(int lines = 200_000)
    {
        var random = new XorShift(1851);
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var sb = new StringBuilder(lines * 80);
        for (int i = 0; i < lines; i++)
        {
            sb.Append(start.AddMilliseconds(i * 37L).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture))
              .Append(" [").Append(Levels[random.Next(Levels.Length)]).Append("] ")
              .Append(Components[random.Next(Components.Length)]).Append(": ")
              .Append("event ").Append(random.Next(10_000)).Append(" handled by ").Append(Names[random.Next(Names.Length)])
              .Append(" elapsed_ms=").Append(random.Next(500)).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Small deterministic PRNG (System.Random's seeded sequence is not guaranteed across runtimes).</summary>
    private struct XorShift
    {
        private uint _state;

        public XorShift(uint seed) => _state = seed;

        public int Next(int maxExclusive)
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (int)(_state % (uint)maxExclusive);
        }
    }
}
