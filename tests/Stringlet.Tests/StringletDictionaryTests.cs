using System.Collections.Generic;

namespace Stringlets.Tests;

/// <summary>
/// StringletDictionary (spec: stringlet-dictionary). Results must be those of a <see cref="Dictionary{TKey,TValue}"/>
/// keyed by string with the matching ordinal comparer, on the same runtime.
/// </summary>
public class StringletDictionaryTests
{
    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task AddAndLookUpASlice()
    {
        var d = new StringletDictionary<int> { { "select", 1 } };
        await Assert.That(d.TryGetValue(new Stringlet("select name", 0, 6), out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(1);
        await Assert.That(d[new Stringlet("xselect", 1, 6)]).IsEqualTo(1);
    }

    [Test]
    public async Task AddingADuplicate()
    {
        var d = new StringletDictionary<int> { { "a", 1 } };
        Assert.Throws<ArgumentException>(() => d.Add(new Stringlet("xa", 1, 1), 2));
        await Assert.That(d.TryAdd("a", 3)).IsFalse();
        await Assert.That(d["a"]).IsEqualTo(1);
        await Assert.That(d.TryAdd("b", 3)).IsTrue();
        await Assert.That(d.Count).IsEqualTo(2);
    }

    [Test]
    public async Task MissingKeyThroughTheIndexer()
    {
        var d = new StringletDictionary<int>();
        Assert.Throws<KeyNotFoundException>(() => _ = d["nope"]);
        d["nope"] = 1;
        Assert.Throws<KeyNotFoundException>(() => _ = d["other"]);
        await Assert.That(d.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ModifiedDuringEnumeration()
    {
        var d = new StringletDictionary<int> { { "a", 1 }, { "b", 2 } };
        Assert.Throws<InvalidOperationException>(() =>
        {
            foreach (KeyValuePair<Stringlet, int> _ in d) d.Add("c", 3);
        });

        // As in modern .NET, setting a value or removing a key does not invalidate the enumerator.
        int seen = 0;
        foreach (KeyValuePair<Stringlet, int> pair in d)
        {
            d[pair.Key] = pair.Value * 10;
            d.Remove("b");
            seen++;
        }
        await Assert.That(seen).IsEqualTo(2);
        await Assert.That(d["a"]).IsEqualTo(10);
    }

    [Test]
    public async Task IgnoreCase()
    {
        var d = new StringletDictionary<int>(StringComparison.OrdinalIgnoreCase) { { "Select", 1 } };
        await Assert.That(d.TryGetValue("SELECT", out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(1);
        await Assert.That(d.ContainsKey("select".AsSpan())).IsTrue();
        await Assert.That(d.ComparisonType).IsEqualTo(StringComparison.OrdinalIgnoreCase);
        await Assert.That(new StringletDictionary<int>().ContainsKey("A".AsSpan())).IsFalse();
    }

    [Test]
    public async Task UnsupportedComparison()
    {
        foreach (StringComparison c in new[] { StringComparison.CurrentCulture, StringComparison.CurrentCultureIgnoreCase, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase, (StringComparison)42 })
        {
            await Assert.That(Assert.Throws<ArgumentException>(() => new StringletDictionary<int>(c)).ParamName).IsEqualTo("comparisonType");
        }
        await Assert.That(new StringletDictionary<int>().ComparisonType).IsEqualTo(StringComparison.Ordinal);
    }

    [Test]
    public async Task InvalidCapacityAndThreshold()
    {
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => new StringletDictionary<int>(-1)).ParamName).IsEqualTo("capacity");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => new StringletDictionary<int>(0, StringComparison.Ordinal, -1)).ParamName).IsEqualTo("retainedThreshold");
        var d = new StringletDictionary<int>(4) { { "a", 1 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => d.TrimExcess(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.EnsureCapacity(-1));
        await Assert.That(d.EnsureCapacity(100)).IsGreaterThanOrEqualTo(100);
        d.TrimExcess();
        await Assert.That(d["a"]).IsEqualTo(1);
    }

    [Test]
    public async Task NullStateKey()
    {
        var d = new StringletDictionary<int>();
        Stringlet none = default;
        Assert.Throws<ArgumentNullException>(() => d.Add(none, 1));
        Assert.Throws<ArgumentNullException>(() => d.TryGetValue(none, out _));
        Assert.Throws<ArgumentNullException>(() => d.TryAdd(none, 1));
        Assert.Throws<ArgumentNullException>(() => d.ContainsKey(none));
        Assert.Throws<ArgumentNullException>(() => d.Remove(none));
        Assert.Throws<ArgumentNullException>(() => d.TryGetKey(none, out _));
        Assert.Throws<ArgumentNullException>(() => _ = d[none]);
        Assert.Throws<ArgumentNullException>(() => d[none] = 1);
        await Assert.That(d.Count).IsEqualTo(0);
    }

    [Test]
    public async Task EmptyKey()
    {
        var d = new StringletDictionary<int> { { Stringlet.Empty, 7 } };
        await Assert.That(d.TryGetValue(ReadOnlySpan<char>.Empty, out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(7);
        await Assert.That(d.ContainsKey(new Stringlet("abc", 1, 0))).IsTrue();
    }

    [Test]
    public async Task SpanLookup()
    {
        var d = new StringletDictionary<int> { { "from", 2 } };
        await Assert.That(d.TryGetValue("select from".AsSpan(7), out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(2);
        await Assert.That(d.TryGetValue("fro".AsSpan(), out _)).IsFalse();
    }

    [Test]
    public async Task SmallSliceOfALargeStringIsDetached()
    {
        string big = new string('x', 1_000_000) + "needle";
        var d = new StringletDictionary<int>(0, StringComparison.Ordinal, retainedThreshold: 1000);
        d.Add(new Stringlet(big, 1_000_000, 6), 1);
        await Assert.That(d.TryGetKey(new Stringlet("a needle", 2, 6), out Stringlet stored)).IsTrue();
        await Assert.That(stored.IsWholeString).IsTrue();
        await Assert.That(stored.ToString()).IsEqualTo("needle");
        await Assert.That(ReferenceEquals(stored.OriginalString, big)).IsFalse();
    }

    [Test]
    public async Task SettingAnExistingKeyKeepsTheStoredKey()
    {
        var d = new StringletDictionary<int>(0, StringComparison.Ordinal, retainedThreshold: 0);
        d.Add("key", 1);
        d.TryGetKey("key", out Stringlet before);
        string big = new string('y', 10_000) + "key";
        d[new Stringlet(big, 10_000, 3)] = 2;
        d.TryGetKey("key", out Stringlet after);
        await Assert.That(ReferenceEquals(before.OriginalString, after.OriginalString)).IsTrue();
        await Assert.That(d["key"]).IsEqualTo(2);
    }

    [Test]
    public async Task OffByDefault()
    {
        string big = new string('x', 10_000) + "needle";
        var d = new StringletDictionary<int> { { new Stringlet(big, 10_000, 6), 1 } };
        d.TryGetKey("needle", out Stringlet stored);
        await Assert.That(ReferenceEquals(stored.OriginalString, big)).IsTrue();
        await Assert.That(stored.Start).IsEqualTo(10_000);
    }

    [Test]
    public async Task CollectionsAndInterfaces()
    {
        var d = new StringletDictionary<int> { { "a", 1 }, { "b", 2 }, { "c", 3 } };
        d.Remove("b", out int removed);
        await Assert.That(removed).IsEqualTo(2);
        await Assert.That(string.Join(",", d.Keys.Select(k => k.ToString()))).IsEqualTo("a,c");
        await Assert.That(d.Values.Sum()).IsEqualTo(4);
        await Assert.That(d.ContainsValue(3)).IsTrue();
        await Assert.That(d.ContainsValue(2)).IsFalse();

        var keys = new Stringlet[3];
        d.Keys.CopyTo(keys, 1);
        await Assert.That(keys[1].ToString() + keys[2].ToString()).IsEqualTo("ac");

        IDictionary<Stringlet, int> id = d;
        id.Add(new KeyValuePair<Stringlet, int>("d", 4));
        await Assert.That(id.Contains(new KeyValuePair<Stringlet, int>("d", 4))).IsTrue();
        await Assert.That(id.Remove(new KeyValuePair<Stringlet, int>("d", 5))).IsFalse();
        await Assert.That(id.Remove(new KeyValuePair<Stringlet, int>("d", 4))).IsTrue();
        Assert.Throws<NotSupportedException>(() => id.Keys.Add("x"));
        Assert.Throws<ArgumentException>(() => id.CopyTo(new KeyValuePair<Stringlet, int>[2], 1));

        IReadOnlyDictionary<Stringlet, int> ro = d;
        await Assert.That(ro.Keys.Count()).IsEqualTo(2);

        d.Clear();
        await Assert.That(d.Count).IsEqualTo(0);
        await Assert.That(d.ContainsKey("a")).IsFalse();
        d.Add("a", 1);
        await Assert.That(d["a"]).IsEqualTo(1);
    }

    // ---- Hashing ----

    // The reference's vectors_sip64: SipHash-2-4, key 00..0f, message i = bytes 00..i-1.
    private static readonly ulong[] SipHash24Vectors =
    {
        0x726fdb47dd0e0e31, 0x74f839c593dc67fd, 0x0d6c8009d9a94f5a, 0x85676696d7fb7e2d, 0xcf2794e0277187b7, 0x18765564cd99a68d,
        0xcbc9466e58fee3ce, 0xab0200f58b01d137, 0x93f5f5799a932462, 0x9e0082df0ba9e4b0, 0x7a5dbbc594ddb9f3, 0xf4b32f46226bada7,
        0x751e8fbc860ee5fb, 0x14ea5627c0843d90, 0xf723ca908e7af2ee, 0xa129ca6149be45e5, 0x3f2acc7f57c29bdb, 0x699ae9f52cbe4794,
        0x4bc1b3f0968dd39c, 0xbb6dc91da77961bd, 0xbed65cf21aa2ee98, 0xd0f2cbb02e3b67c7, 0x93536795e3a33e88, 0xa80c038ccd5ccec8,
        0xb8ad50c6f649af94, 0xbce192de8a85b8ea, 0x17d835b85bbb15f3, 0x2f2e6163076bcfad, 0xde4daaaca71dc9a5, 0xa6a2506687956571,
        0xad87a3535c49ef28, 0x32d892fad841c342, 0x7127512f72f27cce, 0xa7f32346f95978e3, 0x12e0b01abb051238, 0x15e034d40fa197ae,
        0x314dffbe0815a3b4, 0x027990f029623981, 0xcadcd4e59ef40c4d, 0x9abfd8766a33735c, 0x0e3ea96b5304a7d0, 0xad0c42d6fc585992,
        0x187306c89bc215a9, 0xd4a60abcf3792b95, 0xf935451de4f21df2, 0xa9538f0419755787, 0xdb9acddff56ca510, 0xd06c98cd5c0975eb,
        0xe612a3cb9ecba951, 0xc766e62cfcadaf96, 0xee64435a9752fe72, 0xa192d576b245165a, 0x0a8787bf8ecb74b2, 0x81b3e73d20b49b6f,
        0x7fa8220ba3b2ecea, 0x245731c13ca42499, 0xb78dbfaf3a8d83bd, 0xea1ad565322a1a0b, 0x60e61c23a3795013, 0x6606d7e446282b93,
        0x6ca4ecb15c5f91e1, 0x9f626da15c9625f3, 0xe51b38608ef25f57, 0x958a324ceb064572,
    };

    [Test]
    public async Task SipHashMatchesTheReferenceVectors()
    {
        byte[] message = Enumerable.Range(0, 64).Select(i => (byte)i).ToArray();
        for (int i = 0; i < 64; i++)
        {
            await Assert.That(SipHash.Hash(message.AsSpan(0, i), 0x0706050403020100, 0x0f0e0d0c0b0a0908, 2, 4)).IsEqualTo(SipHash24Vectors[i]);
        }
    }

    [Test]
    public async Task SipHash13OverCharsMatchesTheByteDefinition()
    {
        // Values from an independent implementation of the reference (key 00..0f, UTF-16LE bytes).
        (string Text, ulong Hash)[] known =
        {
            ("", 0xabac0158050fc4dc), ("a", 0x2c9ff5d5524e4e9f), ("abc", 0x283fd7684ca85010), ("hello", 0x7d6230e8cc5e2548),
            ("The quick brown fox", 0x496ca7e0fc606d90),
        };
        foreach ((string text, ulong hash) in known)
        {
            await Assert.That(SipHash.Hash13(text.AsSpan(), false, 0x0706050403020100, 0x0f0e0d0c0b0a0908)).IsEqualTo(hash);
        }

        Gen.String[Gen.Char, 0, 40].Sample(text =>
        {
            byte[] bytes = System.Text.Encoding.Unicode.GetBytes(text);
            byte[] upper = System.Text.Encoding.Unicode.GetBytes(new string(text.Select(c => char.ToUpperInvariant(c)).ToArray()));
            return SipHash.Hash13(text.AsSpan(), false, 1, 2) == SipHash.Hash(bytes, 1, 2, 1, 3)
                && SipHash.Hash13(text.AsSpan(), true, 1, 2) == SipHash.Hash(upper, 1, 2, 1, 3);
        }, iter: 2_000);
    }

    private static readonly string[] Tricky =
    {
        "a", "A", "b", "B", "i", "I", "\u0131", "\u0130", "s", "S", "\u017F", "k", "K", "\u212A", "\u00E9", "\u00C9", "\u00DF",
        "\uD801\uDC00", "\uD801\uDC28", "\uD801", "\uDC28", "x", "@", "`", "[", "{", "\0",
    };

    private static readonly Gen<string> TrickyKey = Gen.Int[0, Tricky.Length - 1].Array[0, 5].Select(ix => string.Concat(ix.Select(i => Tricky[i])));

    [Test]
    public async Task EqualKeysHashEqually()
    {
        Gen.Select(TrickyKey, TrickyKey).Sample((a, b) =>
        {
            foreach (bool ignoreCase in new[] { false, true })
            {
                if (!DictionaryHashing.Equal(a.AsSpan(), b.AsSpan(), ignoreCase)) continue;
                int fa = ignoreCase ? DictionaryHashing.FastIgnoreCase(a.AsSpan()) : DictionaryHashing.FastOrdinal(a.AsSpan());
                int fb = ignoreCase ? DictionaryHashing.FastIgnoreCase(b.AsSpan()) : DictionaryHashing.FastOrdinal(b.AsSpan());
                if (fa != fb) return false;
                if (DictionaryHashing.Randomized(a.AsSpan(), ignoreCase) != DictionaryHashing.Randomized(b.AsSpan(), ignoreCase)) return false;
            }
            return true;
        }, iter: 20_000);

        // The ignore-case fast hash takes the ASCII path for all-ASCII keys and another hash otherwise, so no
        // non-ASCII char may be equal to an ASCII one.
        int crossings = 0;
        for (int c = 0x80; c <= 0xFFFF; c++)
        {
            for (int a = 0; a < 0x80; a++)
            {
                ReadOnlySpan<char> x = new[] { (char)c }, y = new[] { (char)a };
                if (DictionaryHashing.Equal(x, y, true) && DictionaryHashing.FastIgnoreCase(x) != DictionaryHashing.FastIgnoreCase(y)) crossings++;
            }
        }
        await Assert.That(crossings).IsEqualTo(0);
    }

    // ---- Differential: same results as Dictionary<string, int> ----

    private static string Outcome<T>(Func<T> f)
    {
        try
        {
            return "=" + f();
        }
        catch (Exception e)
        {
            return "!" + e.GetType().Name;
        }
    }

    private static readonly Gen<(int Op, string Key, int Prefix, int Value)> Operation =
        Gen.Select(Gen.Int[0, 14], TrickyKey, Gen.Int[0, 3], Gen.Int[0, 99]).Select((op, key, prefix, value) => (op, key, prefix, value));

    // Applies one operation to both dictionaries and returns a description of any difference.
    private static string? Step(StringletDictionary<int> actual, Dictionary<string, int> expected, (int Op, string Key, int Prefix, int Value) o)
    {
        string source = new string('#', o.Prefix) + o.Key + "#";
        var key = new Stringlet(source, o.Prefix, o.Key.Length);
        string s = o.Key;
        (string Want, string Got) r = o.Op switch
        {
            0 => (Outcome(() => { expected.Add(s, o.Value); return 0; }), Outcome(() => { actual.Add(key, o.Value); return 0; })),
            1 => (Outcome(() => TryAdd(expected, s, o.Value)), Outcome(() => actual.TryAdd(key, o.Value))),
            2 => (Outcome(() => expected[s] = o.Value), Outcome(() => actual[key] = o.Value)),
            3 => (Outcome(() => expected[s]), Outcome(() => actual[key])),
            4 => (Outcome(() => expected.TryGetValue(s, out int v) + ":" + v), Outcome(() => actual.TryGetValue(key, out int v) + ":" + v)),
            5 => (Outcome(() => expected.TryGetValue(s, out int v) + ":" + v), Outcome(() => actual.TryGetValue(source.AsSpan(o.Prefix, s.Length), out int v) + ":" + v)),
            6 => (Outcome(() => expected.ContainsKey(s)), Outcome(() => actual.ContainsKey(key))),
            7 => (Outcome(() => expected.Remove(s)), Outcome(() => actual.Remove(key))),
            8 => (Outcome(() => Remove(expected, s)), Outcome(() => actual.Remove(key, out int v) + ":" + v)),
            9 => (Outcome(() => StoredKey(expected, s)), Outcome(() => actual.TryGetKey(key, out Stringlet k) ? k.ToString() : "-")),
            10 => (Outcome(() => expected.Count), Outcome(() => actual.Count)),
            11 => (Outcome(() => expected.ContainsValue(o.Value)), Outcome(() => actual.ContainsValue(o.Value))),
            12 => (Outcome(() => { if (o.Value < 10) expected.Clear(); return 0; }), Outcome(() => { if (o.Value < 10) actual.Clear(); return 0; })),
            13 => ("=0", Outcome(() => { if (o.Value < 30) actual.TrimExcess(); return 0; })),
            _ => ("=0", Outcome(() => { actual.EnsureCapacity(o.Value); return 0; })),
        };
        return r.Want == r.Got ? null : $"op {o.Op} key {Slice.Escape(s)}: expected {r.Want}, got {r.Got}";
    }

    private static bool TryAdd(Dictionary<string, int> d, string key, int value)
    {
        if (d.ContainsKey(key)) return false;
        d.Add(key, value);
        return true;
    }

    private static string Remove(Dictionary<string, int> d, string key) =>
        d.TryGetValue(key, out int v) ? d.Remove(key) + ":" + v : "False:0";

    private static string StoredKey(Dictionary<string, int> d, string key)
    {
        foreach (string k in d.Keys)
        {
            if (d.Comparer.Equals(k, key)) return k;
        }
        return "-";
    }

    private static string? Run(bool ignoreCase, (int Op, string Key, int Prefix, int Value)[] ops, bool forceSwitch)
    {
        var actual = new StringletDictionary<int>(ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        var expected = new Dictionary<string, int>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        if (forceSwitch)
        {
            // Every key collides under the fast hash, so the dictionary switches to its randomized hash early on.
            actual.FastHashOverride = _ => 42;
            for (int i = 0; i < 110; i++)
            {
                actual.Add("pad" + i, -i);
                expected.Add("pad" + i, -i);
            }
            if (!actual.IsRandomized) return "did not switch";
        }
        foreach (var o in ops)
        {
            if (Step(actual, expected, o) is { } diff) return diff;
        }
        if (actual.Count != expected.Count) return $"count {actual.Count} != {expected.Count}";
        foreach (KeyValuePair<Stringlet, int> pair in actual)
        {
            if (!expected.TryGetValue(pair.Key.ToString(), out int v) || v != pair.Value) return $"entry {Slice.Escape(pair.Key.ToString())}";
        }
        return null;
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(false, true)]
    [Arguments(true, true)]
    public async Task MatchesAStringDictionary(bool ignoreCase, bool forceSwitch)
    {
        string? failure = null;
        Operation.Array[0, 60].Sample(ops =>
        {
            failure = Run(ignoreCase, ops, forceSwitch);
            return failure is null;
        }, iter: forceSwitch ? 2_000 : 10_000);
        await Assert.That(failure).IsNull();
    }

    // ---- Slices and spans reach the same keys (change netframework-fast-path) ----

    // On .NET Framework, Stringlet keys are hashed and compared through their strings and span keys through spans.
    // Keys added one way must be found the other way, before and after the switch to the randomized hash.
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task SliceAndSpanCallsAgreeWithAStringDictionary(bool ignoreCase)
    {
        StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var random = new Random(5);
        string RandomKey()
        {
            int length = random.Next(0, 20);
            return string.Concat(Enumerable.Range(0, length).Select(_ => Tricky[random.Next(Tricky.Length)]));
        }

        foreach (bool flood in new[] { false, true })
        {
            var actual = new StringletDictionary<int>(comparison);
            if (flood) actual.FastHashOverride = _ => 3;
            var expected = new Dictionary<string, int>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            for (int i = 0; i < 400; i++)
            {
                string key = RandomKey();
                // Added as a slice from the middle of a longer string, or as a whole string.
                Stringlet added = i % 2 == 0 ? new Stringlet("<" + key + ">", 1, key.Length) : key;
                bool isNew = !expected.ContainsKey(key);
                if (isNew) expected.Add(key, i);
                await Assert.That(actual.TryAdd(added, i)).IsEqualTo(isNew);
            }
            await Assert.That(actual.IsRandomized).IsEqualTo(flood);

            for (int i = 0; i < 2_000; i++)
            {
                string probe = random.Next(3) == 0 ? RandomKey() : expected.Keys.ElementAt(random.Next(expected.Count));
                if (ignoreCase && random.Next(2) == 0) probe = probe.ToUpperInvariant();
                bool found = expected.TryGetValue(probe, out int value);
                var slice = new Stringlet("[[" + probe + "]]", 2, probe.Length);

                await Assert.That(actual.TryGetValue(slice, out int bySlice)).IsEqualTo(found);
                await Assert.That(actual.TryGetValue(probe.AsSpan(), out int bySpan)).IsEqualTo(found);
                await Assert.That(actual.ContainsKey(slice)).IsEqualTo(found);
                if (found)
                {
                    await Assert.That(bySlice).IsEqualTo(value);
                    await Assert.That(bySpan).IsEqualTo(value);
                }
            }

            foreach (string key in expected.Keys.ToList())
            {
                await Assert.That(actual.Remove(new Stringlet("(" + key + ")", 1, key.Length))).IsTrue();
            }
            await Assert.That(actual.Count).IsEqualTo(0);
        }
    }

    // ---- Hash flooding ----

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task ManyKeysWithOneHashSwitchToTheRandomizedHash(bool ignoreCase)
    {
        var d = new StringletDictionary<int>(ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) { FastHashOverride = _ => 7 };
        for (int i = 0; i < 100; i++) d.Add("key" + i, i);
        await Assert.That(d.IsRandomized).IsFalse();
        for (int i = 100; i < 150; i++) d.Add("key" + i, i);
        await Assert.That(d.IsRandomized).IsTrue();
        for (int i = 0; i < 150; i++)
        {
            await Assert.That(d[(ignoreCase ? "KEY" : "key") + i]).IsEqualTo(i);
        }
        for (int i = 0; i < 150; i++)
        {
            await Assert.That(d.Remove("key" + i)).IsTrue();
        }
        await Assert.That(d.Count).IsEqualTo(0);
    }

    [Test]
    public async Task RandomizedHashIsKeyedPerProcess()
    {
        // The key is drawn from a cryptographically secure source in a static initializer; it is not a constant.
        await Assert.That(SipHash.ProcessKey0 != 0 || SipHash.ProcessKey1 != 0).IsTrue();
        await Assert.That(SipHash.Hash13("abc".AsSpan(), false, SipHash.ProcessKey0, SipHash.ProcessKey1))
            .IsNotEqualTo(SipHash.Hash13("abc".AsSpan(), false, 0x0706050403020100, 0x0f0e0d0c0b0a0908));
    }
}
