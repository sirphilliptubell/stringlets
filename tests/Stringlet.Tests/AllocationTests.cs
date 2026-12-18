#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
using System.Collections.Generic;

namespace Stringlets.Tests;

/// <summary>Zero-copy operations must not allocate (spec: stringlet-benchmarks, "Zero-allocation guarantees are enforced").</summary>
public class AllocationTests
{
    private static class Sink
    {
        public static long Value;

        public static void Use(int v) => Value += v;

        public static void Use(long v) => Value += v;

        public static void Use(bool v) => Value += v ? 1 : 0;
    }

    private static readonly string Source = "  The Quick Brown Fox, jumps; over the lazy dog  \r\nsecond line\nthird";
    private static readonly Stringlet View = new(Source, 2, 40);
    private static readonly char[] AnyOf = { 'z', 'y' };

    private static async Task AssertNoAllocation(Action action) => await Assert.That(Allocations.Measure(action)).IsEqualTo(0);

    [Test]
    public Task Slicing() => AssertNoAllocation(() =>
    {
        Stringlet s = View.Substring(4).Substring(1, 6);
        s = View.Slice(3, 5);
        s = View[1..^1];
        s = View.Remove(10);
        s = View.Remove(0, 3);
        GC.KeepAlive(s.OriginalString);
    });

    [Test]
    public Task Trimming() => AssertNoAllocation(() =>
    {
        var s = new Stringlet("  abc  ");
        s = s.Trim();
        s = new Stringlet("xxabcxx").Trim('x');
        s = s.TrimStart().TrimEnd();
        GC.KeepAlive(s.OriginalString);
    });

    [Test]
    public Task IndexerAndForeach() => AssertNoAllocation(() =>
    {
        int sum = 0;
        for (int i = 0; i < View.Length; i++) sum += View[i];
        foreach (char c in View) sum += c;
        Sink.Use(sum);
    });

    [Test]
    public Task EnumerateSplit() => AssertNoAllocation(() =>
    {
        int n = 0;
        foreach (Stringlet piece in View.EnumerateSplit(' ', StringSplitOptions.RemoveEmptyEntries)) n += piece.Length;
        foreach (Stringlet piece in View.EnumerateSplit(", ")) n += piece.Length;
        Sink.Use(n);
    });

    [Test]
    public Task EnumerateLines()
    {
        string big = string.Join("\r\n", System.Linq.Enumerable.Range(0, 250_000).Select(i => "log line number " + i));
        var text = new Stringlet(big);
        return AssertNoAllocation(() =>
        {
            int n = 0;
            foreach (Stringlet line in text.EnumerateLines()) n += line.Length;
            Sink.Use(n);
        });
    }

    [Test]
    public Task EqualityAndHashing() => AssertNoAllocation(() =>
    {
        Stringlet a = new("xxhello", 2, 5);
        Stringlet b = new("hello!!", 0, 5);
        bool eq = a == b && a.Equals("hello") && a.Equals(b, StringComparison.OrdinalIgnoreCase);
        int h = a.GetHashCode() ^ b.GetHashCode() ^ a.GetHashCode(StringComparison.OrdinalIgnoreCase);
        Sink.Use(eq);
        Sink.Use(h);
    });

    [Test]
    public Task SearchOrdinal() => AssertNoAllocation(() =>
    {
        int r = View.IndexOf('Q') + View.IndexOf("Fox", StringComparison.Ordinal) + View.LastIndexOf('o')
            + View.LastIndexOf("o", StringComparison.Ordinal) + View.IndexOfAny(AnyOf);
        bool b = View.Contains("Brown") && View.StartsWith("The", StringComparison.Ordinal) && View.EndsWith('d');
        Sink.Use(r);
        Sink.Use(b);
    });

    [Test]
    public Task CultureSearchOnModernTargets() => AssertNoAllocation(() =>
    {
        bool b = View.StartsWith("the", StringComparison.CurrentCultureIgnoreCase) && View.IndexOf("quick", StringComparison.InvariantCultureIgnoreCase) > 0;
        Sink.Use(b);
    });

    [Test]
    public Task NoOpProducingOperations() => AssertNoAllocation(() =>
    {
        Stringlet s = View.Replace("zzz", "y");
        s = s.Replace('#', '!');
        s = s.PadLeft(3).PadRight(3);
        s = new Stringlet("ABC", 0, 2).ToUpperInvariant();
        s = new Stringlet("abc", 0, 2).ToLowerInvariant();
        s = new Stringlet("abc").Normalize();
        s = new Stringlet("a\nb").ReplaceLineEndings("\n");
        GC.KeepAlive(s.OriginalString);
    });

    [Test]
    public async Task Interpolation()
    {
        Stringlet c = new Stringlet("The Quick Brown").Substring(4).Substring(1, 6);
        var allocated = Allocations.Measure(() =>
        {
            Span<char> local = stackalloc char[64];
            bool ok = local.TryWrite($"[{c}]", out int written);
            Sink.Use(ok);
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
