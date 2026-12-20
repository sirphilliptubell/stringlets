using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using CsCheck;
#if NET8_0_OR_GREATER
using System.Collections.Frozen;
using System.Collections.Immutable;
#endif

namespace Stringlets.Tests;

/// <summary>
/// Stringlet-keyed lookups on string collections (spec: string-collection-lookups). Each result, or exception, must equal
/// the same lookup with <c>(string)key</c> on the same collection.
/// </summary>
public class StringCollectionLookupTests
{
    /// <summary>A comparer that does not support span alternate lookup, so lookups take the string fallback.</summary>
    private sealed class CustomComparer : StringComparer
    {
        public override int Compare(string? x, string? y) => string.Compare(x, y, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

        public override int GetHashCode(string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }

    private static readonly (string Name, StringComparer? Comparer)[] Comparers =
    {
        ("default", null),
        ("Ordinal", StringComparer.Ordinal),
        ("OrdinalIgnoreCase", StringComparer.OrdinalIgnoreCase),
        ("InvariantCulture", StringComparer.InvariantCulture),
        ("InvariantCultureIgnoreCase", StringComparer.InvariantCultureIgnoreCase),
        ("tr-TR IgnoreCase", StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true)),
        ("custom", new CustomComparer()),
    };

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

    // What TryGetValue, ContainsKey and both GetValueOrDefault overloads should return, from the string lookup.
    private static string Expected(IReadOnlyDictionary<string, int> d, string? key) => Outcome(() =>
    {
        bool found = d.TryGetValue(key!, out int v);
        return (found ? v : -1, found, found ? v : 0, found ? v : -1).ToString();
    });

    private static string Actual(Dictionary<string, int> d, Stringlet k) =>
        Outcome(() => (d.TryGetValue(k, out int v) ? v : -1, d.ContainsKey(k), d.GetValueOrDefault(k), d.GetValueOrDefault(k, -1)).ToString());

    private static string Actual(ConcurrentDictionary<string, int> d, Stringlet k) =>
        Outcome(() => (d.TryGetValue(k, out int v) ? v : -1, d.ContainsKey(k), d.GetValueOrDefault(k), d.GetValueOrDefault(k, -1)).ToString());

    private static string Actual(IReadOnlyDictionary<string, int> d, Stringlet k) =>
        Outcome(() => (d.TryGetValue(k, out int v) ? v : -1, d.ContainsKey(k), d.GetValueOrDefault(k), d.GetValueOrDefault(k, -1)).ToString());

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    private static string Actual(FrozenDictionary<string, int> d, Stringlet k) =>
        Outcome(() => (d.TryGetValue(k, out int v) ? v : -1, d.ContainsKey(k), d.GetValueOrDefault(k), d.GetValueOrDefault(k, -1)).ToString());
#endif

    /// <summary>Every dictionary shape, each checked with its own static type (and so its own overload).</summary>
    private static IEnumerable<(string Shape, IReadOnlyDictionary<string, int> Oracle, Func<Stringlet, string> Lookup)> Dictionaries(string[] keys, StringComparer? comparer)
    {
        var dict = new Dictionary<string, int>(comparer);
        var sorted = new SortedDictionary<string, int>(comparer);
        for (int i = 0; i < keys.Length; i++)
        {
            dict[keys[i]] = i;
            sorted[keys[i]] = i;
        }

        var concurrent = new ConcurrentDictionary<string, int>(dict, comparer ?? (IEqualityComparer<string>)EqualityComparer<string>.Default);
        var readOnly = new ReadOnlyDictionary<string, int>(dict);

        yield return ("Dictionary", dict, k => Actual(dict, k));
        yield return ("ConcurrentDictionary", concurrent, k => Actual(concurrent, k));
        yield return ("IReadOnlyDictionary: Dictionary", dict, k => Actual((IReadOnlyDictionary<string, int>)dict, k));
        yield return ("IReadOnlyDictionary: ConcurrentDictionary", concurrent, k => Actual((IReadOnlyDictionary<string, int>)concurrent, k));
        yield return ("IReadOnlyDictionary: SortedDictionary", sorted, k => Actual((IReadOnlyDictionary<string, int>)sorted, k));
        yield return ("IReadOnlyDictionary: ReadOnlyDictionary", readOnly, k => Actual((IReadOnlyDictionary<string, int>)readOnly, k));
#if NET8_0_OR_GREATER
        ImmutableDictionary<string, int> immutable = dict.ToImmutableDictionary(comparer);
        yield return ("IReadOnlyDictionary: ImmutableDictionary", immutable, k => Actual((IReadOnlyDictionary<string, int>)immutable, k));
#endif
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        FrozenDictionary<string, int> frozen = dict.ToFrozenDictionary(comparer);
        yield return ("FrozenDictionary", frozen, k => Actual(frozen, k));
        yield return ("IReadOnlyDictionary: FrozenDictionary", frozen, k => Actual((IReadOnlyDictionary<string, int>)frozen, k));
#endif
    }

    /// <summary>Every set shape: the string lookup, and the Stringlet lookup through the shape's own static type.</summary>
    private static IEnumerable<(string Shape, Func<string?, bool> Oracle, Func<Stringlet, string> Lookup)> Sets(string?[] items, StringComparer? comparer)
    {
        var hash = new HashSet<string>(items!, comparer);
        yield return ("HashSet", s => hash.Contains(s!), k => Outcome(() => hash.Contains(k)));
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        FrozenSet<string> frozen = items.Where(s => s is not null).ToFrozenSet(comparer)!;
        var sorted = new SortedSet<string>(items.Where(s => s is not null)!, comparer);
        ImmutableHashSet<string> immutable = items.Where(s => s is not null).ToImmutableHashSet(comparer)!;
        yield return ("FrozenSet", s => frozen.Contains(s!), k => Outcome(() => frozen.Contains(k)));
        yield return ("IReadOnlySet: HashSet", s => hash.Contains(s!), k => Outcome(() => ((IReadOnlySet<string>)hash).Contains(k)));
        yield return ("IReadOnlySet: FrozenSet", s => frozen.Contains(s!), k => Outcome(() => ((IReadOnlySet<string>)frozen).Contains(k)));
        yield return ("IReadOnlySet: SortedSet", s => sorted.Contains(s!), k => Outcome(() => ((IReadOnlySet<string>)sorted).Contains(k)));
        yield return ("IReadOnlySet: ImmutableHashSet", s => immutable.Contains(s!), k => Outcome(() => ((IReadOnlySet<string>)immutable).Contains(k)));
#endif
    }

    /// <summary>Keys, plus a probe that is often one of the keys (sometimes uppercased), as a slice or a whole string.</summary>
    private static readonly Gen<(string[] Keys, Slice Probe)> Cases =
        Gen.Select(Inputs.Text.Array[0, 6], Inputs.Slice, Gen.Int[0, 7], Gen.Bool, Gen.Bool).Select((keys, slice, pick, upper, whole) =>
        {
            string mid = pick < keys.Length ? keys[pick] : slice.Str;
            if (upper) mid = mid.ToUpperInvariant();
            string pre = slice.Source.Substring(0, slice.Start);
            string post = slice.Source.Substring(slice.Start + slice.Length);
            Slice probe = whole ? new Slice(mid, 0, mid.Length) : new Slice(pre + mid + post, pre.Length, mid.Length);
            return (keys, probe);
        });

    [Test]
    public async Task DictionaryLookupsMatchStringLookups()
    {
        int checks = 0;
        Cases.Sample(c =>
        {
            foreach ((string name, StringComparer? comparer) in Comparers)
            {
                foreach ((string shape, IReadOnlyDictionary<string, int> oracle, Func<Stringlet, string> lookup) in Dictionaries(c.Keys, comparer))
                {
                    string expected = Expected(oracle, c.Probe.Str);
                    string actual = lookup(c.Probe.View);
                    if (expected != actual) throw new InvalidOperationException($"{shape}, {name}, {c.Probe}: expected {expected}, got {actual}");
                    checks++;
                }
            }
        }, iter: 300);
        await Assert.That(checks).IsGreaterThan(0);
    }

    [Test]
    public async Task SetLookupsMatchStringLookups()
    {
        int checks = 0;
        Cases.Sample(c =>
        {
            foreach ((string name, StringComparer? comparer) in Comparers)
            {
                foreach ((string shape, Func<string?, bool> oracle, Func<Stringlet, string> lookup) in Sets(c.Keys, comparer))
                {
                    string expected = Outcome(() => oracle(c.Probe.Str));
                    string actual = lookup(c.Probe.View);
                    if (expected != actual) throw new InvalidOperationException($"{shape}, {name}, {c.Probe}: expected {expected}, got {actual}");
                    checks++;
                }
            }
        }, iter: 300);
        await Assert.That(checks).IsGreaterThan(0);
    }

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    // The set's instance, or the exception, identified by reference rather than by value.
    private static string Instance(Func<(bool Found, string? Value)> f) => Outcome(() =>
    {
        (bool found, string? value) = f();
        return found + ":" + (value is null ? "null" : RuntimeHelpers.GetHashCode(value).ToString());
    });

    [Test]
    public async Task SetTryGetValueMatchesStringLookups()
    {
        int checks = 0;
        Cases.Sample(c =>
        {
            foreach ((string name, StringComparer? comparer) in Comparers)
            {
                var hash = new HashSet<string>(c.Keys, comparer);
                FrozenSet<string> frozen = c.Keys.ToFrozenSet(comparer);
                string? probe = c.Probe.Str;
                Stringlet view = c.Probe.View;
                Check("HashSet", Instance(() => (hash.TryGetValue(probe!, out string? v), v)), Instance(() => (hash.TryGetValue(view, out string? v), v)));
                Check("FrozenSet", Instance(() => (frozen.TryGetValue(probe!, out string? v), v)), Instance(() => (frozen.TryGetValue(view, out string? v), v)));

                void Check(string shape, string expected, string actual)
                {
                    if (expected != actual) throw new InvalidOperationException($"{shape}, {name}, {c.Probe}: expected {expected}, got {actual}");
                    checks++;
                }
            }
        }, iter: 300);
        await Assert.That(checks).IsGreaterThan(0);
    }

    [Test]
    public async Task SetTryGetValueReturnsTheSetsInstance()
    {
        string sat = new string('s', 1) + "at";
        var set = new HashSet<string> { sat };
        Stringlet slice = new("the cat sat", 8, 3);
        await Assert.That(set.TryGetValue(slice, out string? actual)).IsTrue();
        await Assert.That(ReferenceEquals(actual, sat)).IsTrue();
        await Assert.That(set.ToFrozenSet().TryGetValue(slice, out string? frozenActual)).IsTrue();
        await Assert.That(ReferenceEquals(frozenActual, sat)).IsTrue();
    }

    [Test]
    public async Task SetTryGetValueHonorsTheComparer()
    {
        string sat = new string('S', 1) + "at";
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { sat };
        await Assert.That(set.TryGetValue(new Stringlet("THE SAT", 4, 3), out string? actual)).IsTrue();
        await Assert.That(ReferenceEquals(actual, sat)).IsTrue();
    }

    [Test]
    public async Task SetTryGetValueMissingItem()
    {
        var set = new HashSet<string> { "cat" };
        await Assert.That(set.TryGetValue(new Stringlet("a dog", 2, 3), out string? actual)).IsFalse();
        await Assert.That(actual).IsNull();
        await Assert.That(set.ToFrozenSet().TryGetValue(new Stringlet("a dog", 2, 3), out _)).IsFalse();
    }
#endif

    [Test]
    public async Task SliceAndWholeStringFindTheKey()
    {
        var dict = new Dictionary<string, int> { ["cat"] = 1 };
        var set = new HashSet<string> { "sat" };
        Stringlet text = "the cat sat";

        await Assert.That(dict.TryGetValue(text.Slice(4, 3), out int v)).IsTrue();
        await Assert.That(v).IsEqualTo(1);
        await Assert.That(dict.ContainsKey(new Stringlet("cat"))).IsTrue();
        await Assert.That(set.Contains(text.Slice(8, 3))).IsTrue();
        await Assert.That(dict.GetValueOrDefault(text.Slice(0, 3), 42)).IsEqualTo(42);
        await Assert.That(dict.GetValueOrDefault(text.Slice(0, 3))).IsEqualTo(0);
    }

    [Test]
    public async Task ReadmeExample()
    {
        var keywords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["select"] = 1, ["from"] = 2 };
        Stringlet query = "SELECT name FROM users";
        var found = new List<string>();

        foreach (Stringlet word in query.Split(' '))
        {
            if (keywords.TryGetValue(word, out int id)) found.Add($"{word}: {id}");
        }

        await Assert.That(found).IsEquivalentTo(new[] { "SELECT: 1", "FROM: 2" });
    }

    [Test]
    public async Task ComparerIsHonored()
    {
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Cat"] = 1 };
        await Assert.That(dict.ContainsKey(new Stringlet("a CAT", 2, 3))).IsTrue();

        var custom = new Dictionary<string, int>(new CustomComparer()) { ["Cat"] = 1 };
        await Assert.That(custom.ContainsKey(new Stringlet("a CAT", 2, 3))).IsTrue();
    }

    [Test]
    public async Task EmptyKeyIsNotNull()
    {
        var dict = new Dictionary<string, int> { [""] = 5 };
        var set = new HashSet<string> { "" };
        Stringlet empty = new Stringlet("abc", 1, 0);

        await Assert.That(dict.GetValueOrDefault(empty)).IsEqualTo(5);
        await Assert.That(set.Contains(empty)).IsTrue();
        await Assert.That(set.Contains(default(Stringlet))).IsFalse();
    }

    [Test]
    public async Task NullStateKeyBehavesLikeNullString()
    {
        Stringlet none = default;
        var dict = new Dictionary<string, int> { ["a"] = 1 };
        var concurrent = new ConcurrentDictionary<string, int>(dict);

        await Assert.That(() => dict.ContainsKey(none)).Throws<ArgumentNullException>();
        await Assert.That(() => dict.TryGetValue(none, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => dict.GetValueOrDefault(none)).Throws<ArgumentNullException>();
        await Assert.That(() => dict.GetValueOrDefault(none, 1)).Throws<ArgumentNullException>();
        await Assert.That(() => concurrent.ContainsKey(none)).Throws<ArgumentNullException>();
        await Assert.That(() => ((IReadOnlyDictionary<string, int>)dict).ContainsKey(none)).Throws<ArgumentNullException>();
        await Assert.That(() => ((IReadOnlyDictionary<string, int>)new SortedDictionary<string, int>(dict)).ContainsKey(none)).Throws<ArgumentNullException>();

        var withNull = new HashSet<string> { null!, "a" };
        await Assert.That(withNull.Contains(none)).IsTrue();
        await Assert.That(new HashSet<string> { "a" }.Contains(none)).IsFalse();
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        await Assert.That(withNull.TryGetValue(none, out string? nullInstance) && nullInstance is null).IsTrue();
        await Assert.That(new HashSet<string> { "a" }.TryGetValue(none, out _)).IsFalse();
#endif
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        await Assert.That(() => dict.ToFrozenDictionary().ContainsKey(none)).Throws<ArgumentNullException>();
        await Assert.That(((IReadOnlySet<string>)withNull).Contains(none)).IsTrue();
#endif
    }

    [Test]
    public async Task NullCollectionThrows()
    {
        Stringlet key = "a";
        await Assert.That(() => ((Dictionary<string, int>)null!).TryGetValue(key, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => ((ConcurrentDictionary<string, int>)null!).ContainsKey(key)).Throws<ArgumentNullException>();
        await Assert.That(() => ((IReadOnlyDictionary<string, int>)null!).GetValueOrDefault(key)).Throws<ArgumentNullException>();
        await Assert.That(() => ((HashSet<string>)null!).Contains(key)).Throws<ArgumentNullException>();
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        await Assert.That(() => ((HashSet<string>)null!).TryGetValue(key, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => ((FrozenSet<string>)null!).TryGetValue(key, out _)).Throws<ArgumentNullException>();
#endif
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        await Assert.That(() => ((FrozenDictionary<string, int>)null!).ContainsKey(key)).Throws<ArgumentNullException>();
        await Assert.That(() => ((FrozenSet<string>)null!).Contains(key)).Throws<ArgumentNullException>();
        await Assert.That(() => ((IReadOnlySet<string>)null!).Contains(key)).Throws<ArgumentNullException>();
#endif
    }

    /// <summary>
    /// These calls compile only by binding to the Stringlet lookups: Stringlet has no implicit conversion to string, so the
    /// instance methods don't apply, and type inference fails for Enumerable.Contains and CollectionExtensions.GetValueOrDefault
    /// (System.Linq is imported by this file). Types that implement both read-write and read-only interfaces must not be
    /// ambiguous.
    /// </summary>
    [Test]
    public async Task CallsBindToTheStringletLookups()
    {
        Stringlet k = new Stringlet("xax", 1, 1);
        var dict = new Dictionary<string, int> { ["a"] = 1 };
        var set = new HashSet<string> { "a" };
        var sortedDict = new SortedDictionary<string, int> { ["a"] = 1 };
        var readOnly = new ReadOnlyDictionary<string, int>(dict);

        bool all = set.Contains(k) && dict.ContainsKey(k) && dict.TryGetValue(k, out _) && dict.GetValueOrDefault(k) == 1
            && sortedDict.ContainsKey(k) && sortedDict.TryGetValue(k, out _) && sortedDict.GetValueOrDefault(k, 0) == 1
            && readOnly.ContainsKey(k);
#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
        var sortedSet = new SortedSet<string> { "a" };
        ImmutableDictionary<string, int> immutable = dict.ToImmutableDictionary();
        ImmutableHashSet<string> immutableSet = set.ToImmutableHashSet();
        all = all && sortedSet.Contains(k) && immutable.ContainsKey(k) && immutableSet.Contains(k)
            && dict.ToFrozenDictionary().ContainsKey(k) && set.ToFrozenSet().Contains(k)
            && set.TryGetValue(k, out string? fromSet) && fromSet == "a" && set.ToFrozenSet().TryGetValue(k, out _);
#endif
        await Assert.That(all).IsTrue();
    }

#if NET8_0_OR_GREATER
    // Every lookup should succeed; the result goes to a field because GC.KeepAlive(bool) would box it.
    private static bool s_sink;

    private static async Task AssertNoAllocation(Func<bool> lookups)
    {
        await Assert.That(Allocations.Measure(() => s_sink = lookups())).IsEqualTo(0);
        await Assert.That(lookups()).IsTrue();
    }

    private static readonly Dictionary<string, int> Keywords = new() { ["select"] = 1, ["from"] = 2, ["where"] = 3 };
    private static readonly Dictionary<string, int> KeywordsIgnoreCase = new(Keywords, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> KeywordSet = new(Keywords.Keys);
    private static readonly string WholeKey = "where";

    [Test]
    public Task WholeStringLookupsDoNotAllocate() => AssertNoAllocation(() =>
    {
        Stringlet whole = WholeKey;
        return Keywords.TryGetValue(whole, out int v) && Keywords.ContainsKey(whole) && KeywordSet.Contains(whole) && v == 3
#if !STRINGLET_NETSTANDARD
            && KeywordSet.TryGetValue(whole, out _)
#endif
            ;
    });

    [Test]
    public Task WholeStringLookupsThroughInterfacesDoNotAllocate()
    {
        IReadOnlyDictionary<string, int> asInterface = Keywords;
        return AssertNoAllocation(() =>
        {
            Stringlet whole = WholeKey;
            return asInterface.GetValueOrDefault(whole) == 3 && KeywordsIgnoreCase.ContainsKey(whole);
        });
    }
#endif

#if NET10_0_OR_GREATER && !STRINGLET_NETSTANDARD
    private static readonly Stringlet Query = new("select name from users where id = 1");

    [Test]
    public Task SliceLookupsDoNotAllocate()
    {
        var concurrent = new ConcurrentDictionary<string, int>(Keywords);
        FrozenDictionary<string, int> frozen = Keywords.ToFrozenDictionary();
        FrozenSet<string> frozenSet = KeywordSet.ToFrozenSet();
        return AssertNoAllocation(() =>
        {
            Stringlet slice = Query.Slice(23, 5); // "where"
            bool found = Keywords.TryGetValue(slice, out int v) && KeywordsIgnoreCase.ContainsKey(slice) && concurrent.ContainsKey(slice)
                && frozen.GetValueOrDefault(slice) == 3 && KeywordSet.Contains(slice) && frozenSet.Contains(slice) && v == 3
                && KeywordSet.TryGetValue(slice, out _) && frozenSet.TryGetValue(slice, out _);
            return found;
        });
    }

    [Test]
    public Task SliceLookupsThroughInterfacesDoNotAllocate()
    {
        IReadOnlyDictionary<string, int> dict = Keywords;
        IReadOnlyDictionary<string, int> frozen = Keywords.ToFrozenDictionary();
        IReadOnlyDictionary<string, int> concurrent = new ConcurrentDictionary<string, int>(Keywords);
        IReadOnlySet<string> set = KeywordSet;
        IReadOnlySet<string> frozenSet = KeywordSet.ToFrozenSet();
        return AssertNoAllocation(() =>
        {
            Stringlet slice = Query.Slice(23, 5);
            return dict.ContainsKey(slice) && frozen.ContainsKey(slice) && concurrent.ContainsKey(slice) && set.Contains(slice) && frozenSet.Contains(slice);
        });
    }

    [Test]
    public async Task SliceLookupsMatchQuery()
    {
        await Assert.That(Query.Slice(23, 5).ToString()).IsEqualTo("where");
        await Assert.That(Keywords.GetValueOrDefault(Query.Slice(23, 5))).IsEqualTo(3);
    }
#endif
}
