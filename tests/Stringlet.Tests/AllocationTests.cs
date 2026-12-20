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

    /// <summary>Specs split-once and affix-removal: found and not-found splits and removals on a slice allocate nothing.</summary>
    [Test]
    public Task SplitOnceAndAffixRemoval() => AssertNoAllocation(() =>
    {
        int n = 0;
        if (View.TrySplitFirst(',', out Stringlet a, out Stringlet b)) n += a.Length + b.Length;
        if (!View.TrySplitFirst('#', out a, out b)) n += a.Length + b.Length;
        if (View.TrySplitLast("o", out a, out b)) n += a.Length + b.Length;
        if (!View.TrySplitLast("##", out a, out b)) n += a.Length + b.Length;
        if (View.TrySplitFirst("QUICK", StringComparison.OrdinalIgnoreCase, out a, out b)) n += a.Length + b.Length;
        if (View.TrySplitLast("FOX", StringComparison.OrdinalIgnoreCase, out a, out b)) n += a.Length + b.Length;
        n += View.RemovePrefix('T').Length + View.RemoveSuffix('z').Length;
        n += View.RemovePrefix("The ").Length + View.RemoveSuffix("lazy").Length;
        n += View.RemovePrefix("the ", StringComparison.OrdinalIgnoreCase).Length;
        if (View.TryRemovePrefix("The", out a)) n += a.Length;
        if (!View.TryRemoveSuffix("##", StringComparison.OrdinalIgnoreCase, out a)) n += a.Length;
        Sink.Use(n);
    });

    private static readonly char[] Chars = { 'a', 'b', 'c' };

    /// <summary>Spec stringlet-interop: creating from string-backed memory, or failing on array-backed memory, allocates nothing.</summary>
    [Test]
    public Task CreateFromMemory() => AssertNoAllocation(() =>
    {
        int n = 0;
        ReadOnlyMemory<char> memory = View.AsMemory();
        if (Stringlet.TryCreate(memory, out Stringlet s)) n += s.Length;
        n += Stringlet.Create(memory.Slice(3, 5)).Length;
        if (!Stringlet.TryCreate(Chars.AsMemory(1), out s)) n += s.Length;
        Sink.Use(n);
    });

    /// <summary>Spec line-reading, "Allocation does not grow per line": same length, 10 lines versus 2,000 lines.</summary>
    [Test]
    public async Task ReadLinesAllocationDoesNotGrowPerLine()
    {
        const int Length = 8_000;
        static string Lines(int count)
        {
            int width = Length / count - 1;
            return string.Concat(System.Linq.Enumerable.Repeat(new string('x', width) + "\n", count));
        }

        static long Measure(string text) => Allocations.Measure(() =>
        {
            int n = 0;
            foreach (Stringlet line in Stringlet.ReadLines(new System.IO.StringReader(text))) n += line.Length;
            Sink.Use(n);
        });

        string few = Lines(10), many = Lines(2_000);
        await Assert.That(few.Length).IsEqualTo(Length);
        await Assert.That(many.Length).IsEqualTo(Length);
        await Assert.That(Math.Abs(Measure(few) - Measure(many))).IsLessThan(1_024);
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

    private static readonly StringletBuilder Reused = new();
    private static readonly StringletBuilder ReusedForSingleSource = new();
    private static readonly DateTime When = new(2026, 12, 18, 10, 30, 0, DateTimeKind.Utc);

    private sealed class CountingWriter : System.IO.TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.Unicode;

        public override void Write(ReadOnlySpan<char> buffer) => Sink.Use(buffer.Length);
    }

    private static readonly CountingWriter Writer = new();

    [Test]
    public async Task BuilderChunksWithoutAllocation()
    {
        using var filled = new StringletBuilder();
        filled.Append(Source).Append(',').Append(View).Append(42);
        await AssertNoAllocation(() =>
        {
            foreach (ReadOnlyMemory<char> chunk in filled.GetChunks()) Writer.Write(chunk.Span);
        });
    }

    [Test]
    public Task BuilderReuseAfterClear() => AssertNoAllocation(() =>
    {
        // spec: stringlet-builder, "Pooled reuse": a cleared builder rebuilds similar text without allocating.
        Reused.Clear();
        for (int i = 0; i < 20; i++)
        {
            Reused.Append(View).Append(',').Append(i).Append(Source).Append('\n');
            Reused.Append($"[{View}|{i,4}]");
            Reused.Append($"{View}: {i,5} at {When:O}");
        }
        Reused.Insert(10, View).Replace('a', 'b').Remove(3, 2);
        Sink.Use(Reused.Length);
    });

    [Test]
    public async Task BuilderToStringAllocatesOnlyTheResult()
    {
        var b = new StringletBuilder();
        for (int i = 0; i < 50; i++) b.Append(View).Append(i).Append(Source);
        long stringBytes = Allocations.Measure(() => GC.KeepAlive(new string('x', b.Length)));
        long allocated = Allocations.Measure(() => GC.KeepAlive(b.ToString()));
        await Assert.That(allocated).IsEqualTo(stringBytes);
    }

    [Test]
    public Task BuilderSingleSourceResults() => AssertNoAllocation(() =>
    {
        // spec: stringlet-builder, "Single-source results without allocation".
        ReusedForSingleSource.Clear();
        ReusedForSingleSource.Append(Source);
        GC.KeepAlive(ReusedForSingleSource.ToString());
        ReusedForSingleSource.Clear();
        ReusedForSingleSource.Append(View);
        GC.KeepAlive(ReusedForSingleSource.ToStringlet().OriginalString);
    });

    [Test]
    public Task ValueBuilderInStackBuffer() => AssertNoAllocation(() =>
    {
        var v = new ValueStringletBuilder(stackalloc char[256]);
        v.Append(View);
        v.Append(',');
        v.Append(42);
        v.Append($"[{View}|{3.5,6:F1}]");
        v.Insert(3, View);
        v.Replace(View, (Stringlet)"x");
        Sink.Use(v.Length);
        v.Dispose();
    });

    [Test]
    public Task ValueBuilderGrowsIntoThePool() => AssertNoAllocation(() =>
    {
        var v = new ValueStringletBuilder(stackalloc char[16]);
        for (int i = 0; i < 40; i++) v.Append(Source);
        Sink.Use(v.Length);
        v.Dispose();
    });
    private static readonly string Mixed = "xxThe Quick Brown Fox jumps over the lazy dog, again and again and again and again and again!!xx";
    private static readonly StringletBuilder ReusedForCasing = new();

    [Test]
    public async Task CasedToStringAllocatesOnlyTheResult()
    {
        // spec: casing-conversion, "Cased string materialization".
        var slice = new Stringlet(Mixed, 2, Mixed.Length - 4);
        long stringBytes = Allocations.Measure(() => GC.KeepAlive(new string('x', slice.Length)));
        await Assert.That(Allocations.Measure(() => GC.KeepAlive(slice.ToString(Casing.UpperInvariant)))).IsEqualTo(stringBytes);
        await Assert.That(Allocations.Measure(() => GC.KeepAlive(slice.ToString(Casing.Lower)))).IsEqualTo(stringBytes);
        await Assert.That(Allocations.Measure(() => GC.KeepAlive(slice.ToString(Casing.UpperAscii)))).IsEqualTo(stringBytes);
    }

    [Test]
    public Task CasingWithoutAllocation() => AssertNoAllocation(() =>
    {
        // spec: casing-conversion, unchanged whole strings and copies into a caller's buffer.
        GC.KeepAlive(new Stringlet("already lower").ToString(Casing.LowerInvariant));
        GC.KeepAlive(new Stringlet("ALREADY UPPER").ToString(Casing.UpperAscii));
        Span<char> buffer = stackalloc char[128];
        View.CopyTo(buffer, Casing.UpperInvariant);
        View.CopyTo(buffer, Casing.Lower);
        Sink.Use(View.TryCopyTo(buffer, Casing.LowerAscii));
    });

    [Test]
    public Task BuilderCasingAppendsWithoutAllocation() => AssertNoAllocation(() =>
    {
        // spec: stringlet-builder, "Casing append allocation and referencing".
        ReusedForCasing.Clear();
        for (int i = 0; i < 20; i++)
        {
            ReusedForCasing.Append(Mixed, Casing.Unchanged).Append(View, Casing.UpperInvariant).Append("abc", Casing.Upper);
            ReusedForCasing.Insert(3, View, Casing.LowerAscii);
        }
        Sink.Use(ReusedForCasing.Length);
    });

    [Test]
    public Task ValueBuilderCasingWithoutAllocation() => AssertNoAllocation(() =>
    {
        var v = new ValueStringletBuilder(stackalloc char[512]);
        v.Append(View, Casing.UpperInvariant);
        v.Append("abc", Casing.Lower);
        v.Insert(2, View, Casing.LowerAscii);
        Sink.Use(v.Length);
        v.Dispose();
    });
}
#endif
