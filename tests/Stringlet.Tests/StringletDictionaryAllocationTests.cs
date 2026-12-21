#if NET8_0_OR_GREATER
using System.Collections.Generic;

namespace Stringlets.Tests;

/// <summary>
/// Spec stringlet-dictionary, "No allocation". Also compiled into Stringlet.Tests.NetStandard, so the netstandard2.0
/// build is measured too.
/// </summary>
public class StringletDictionaryAllocationTests
{
    private const string Source = "[select|from|where|SELECT|missing|a-much-longer-key-of-thirty-two-c]";

    private static Stringlet Slice(string text)
    {
        int i = Source.IndexOf(text, StringComparison.Ordinal);
        return new Stringlet(Source, i, text.Length);
    }

    private static StringletDictionary<int> Build(StringComparison comparison)
    {
        var d = new StringletDictionary<int>(comparison);
        d.Add(new string("select".ToCharArray()), 1);
        d.Add(new string("from".ToCharArray()), 2);
        d.Add(new string("a-much-longer-key-of-thirty-two-c".ToCharArray()), 3);
        return d;
    }

    private static long sink;

    [Test]
    [Arguments(StringComparison.Ordinal)]
    [Arguments(StringComparison.OrdinalIgnoreCase)]
    public async Task LookupsDoNotAllocate(StringComparison comparison)
    {
        StringletDictionary<int> d = Build(comparison);
        Stringlet select = Slice("select"), upper = Slice("SELECT"), missing = Slice("missing"), longKey = Slice("a-much-longer-key-of-thirty-two-c");
        long allocated = Allocations.Measure(() =>
        {
            long n = 0;
            if (d.TryGetValue(select, out int v)) n += v;
            if (d.TryGetValue(upper, out v)) n += v;
            if (!d.TryGetValue(missing, out _)) n++;
            if (d.TryGetValue(longKey, out v)) n += v;
            if (d.TryGetValue(Source.AsSpan(8, 4), out v)) n += v;
            if (d.ContainsKey(select)) n++;
            if (d.ContainsKey(missing.AsSpan())) n++;
            if (d.TryGetKey(select, out Stringlet k)) n += k.Length;
            n += d[select];
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task UpdatesRemovalAndEnumerationDoNotAllocate()
    {
        StringletDictionary<int> d = Build(StringComparison.Ordinal);
        Stringlet select = Slice("select"), from = Slice("from");
        long allocated = Allocations.Measure(() =>
        {
            long n = 0;
            d[select] = 10;
            if (d.Remove(from, out int v)) n += v;
            if (!d.Remove(from)) n++;
            foreach (KeyValuePair<Stringlet, int> pair in d) n += pair.Value;
            foreach (Stringlet key in d.Keys) n += key.Length;
            foreach (int value in d.Values) n += value;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task AddingIntoFreeSpaceDoesNotAllocate()
    {
        var d = new StringletDictionary<int>(16);
        Stringlet select = Slice("select");
        long allocated = Allocations.Measure(() =>
        {
            d.Add(select, 1);
            d.Remove(select);
            sink += d.Count;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
