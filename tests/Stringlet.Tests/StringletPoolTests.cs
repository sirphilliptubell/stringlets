using System.Collections.Generic;
using System.Runtime.CompilerServices;
using CsCheck;

namespace Stringlets.Tests;

/// <summary>String pooling (spec: string-pooling). Results must be the instances a <see cref="HashSet{T}"/> would hold.</summary>
public class StringletPoolTests
{
    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task RepeatedSlicesShareOneString()
    {
        var pool = new StringletPool();
        string a = pool.GetOrAdd(new Stringlet("the cat sat", 4, 3));
        string b = pool.GetOrAdd(new Stringlet("a cat", 2, 3));
        await Assert.That(a).IsEqualTo("cat");
        await Assert.That(ReferenceEquals(a, b)).IsTrue();
    }

    [Test]
    public async Task DifferentTextGetsDifferentStrings()
    {
        var pool = new StringletPool();
        await Assert.That(pool.GetOrAdd(new Stringlet("cat cab", 0, 3))).IsEqualTo("cat");
        await Assert.That(pool.GetOrAdd(new Stringlet("cat cab", 4, 3))).IsEqualTo("cab");
        await Assert.That(pool.Count).IsEqualTo(2);
    }

    [Test]
    public async Task SpanAndStringOverloadsShareThePool()
    {
        var pool = new StringletPool();
        string first = pool.GetOrAdd(new Stringlet("a cat", 2, 3));
        await Assert.That(ReferenceEquals(pool.GetOrAdd("xcat".AsSpan(1)), first)).IsTrue();
        await Assert.That(ReferenceEquals(pool.GetOrAdd(new string('c', 1) + "at"), first)).IsTrue();
        await Assert.That(pool.Count).IsEqualTo(1);
    }

    [Test]
    public async Task StringLiteralBindsToTheStringOverload()
    {
        var pool = new StringletPool();
        string literal = "cat";
        // A string argument must pick GetOrAdd(string), which adds the instance itself.
        await Assert.That(ReferenceEquals(pool.GetOrAdd("cat"), literal)).IsTrue();
    }

    [Test]
    public async Task WholeStringIsAddedAsIs()
    {
        string s = new('x', 5);
        var pool = new StringletPool();
        await Assert.That(ReferenceEquals(pool.GetOrAdd(s), s)).IsTrue();

        string t = new('y', 5);
        await Assert.That(ReferenceEquals(new StringletPool().GetOrAdd((Stringlet)t), t)).IsTrue();
    }

    [Test]
    public async Task SliceDoesNotRetainItsSource()
    {
        string big = new string('-', 1 << 20) + "cat";
        string pooled = new StringletPool().GetOrAdd(new Stringlet(big, big.Length - 3, 3));
        await Assert.That(pooled.Length).IsEqualTo(3);
        await Assert.That(ReferenceEquals(pooled, big)).IsFalse();
    }

    [Test]
    public async Task TryGetValueDoesNotAdd()
    {
        var pool = new StringletPool();
        string cat = pool.GetOrAdd(new Stringlet("a cat", 2, 3));
        await Assert.That(pool.TryGetValue(new Stringlet("a dog", 2, 3), out _)).IsFalse();
        await Assert.That(pool.Count).IsEqualTo(1);
        await Assert.That(pool.TryGetValue(new Stringlet("my cat", 3, 3), out string? found)).IsTrue();
        await Assert.That(ReferenceEquals(found, cat)).IsTrue();
    }

    [Test]
    public async Task IgnoreCaseKeepsTheFirstSpelling()
    {
        var pool = new StringletPool(StringComparison.OrdinalIgnoreCase);
        string first = pool.GetOrAdd(new Stringlet("[Content-Type]", 1, 12));
        await Assert.That(ReferenceEquals(pool.GetOrAdd(new Stringlet("content-type:", 0, 12)), first)).IsTrue();
        await Assert.That(first).IsEqualTo("Content-Type");
    }

    [Test]
    public async Task OrdinalDistinguishesCase()
    {
        var pool = new StringletPool();
        await Assert.That(pool.GetOrAdd("Cat")).IsEqualTo("Cat");
        await Assert.That(pool.GetOrAdd("cat")).IsEqualTo("cat");
        await Assert.That(pool.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(StringComparison.CurrentCulture)]
    [Arguments(StringComparison.CurrentCultureIgnoreCase)]
    [Arguments(StringComparison.InvariantCulture)]
    [Arguments(StringComparison.InvariantCultureIgnoreCase)]
    [Arguments((StringComparison)42)]
    public async Task OtherComparisonsAreRejected(StringComparison comparison)
    {
        await Assert.That(() => new StringletPool(comparison)).Throws<ArgumentException>();
        await Assert.That(() => new StringletPool(4, comparison)).Throws<ArgumentException>();
    }

    [Test]
    public async Task NegativeCapacityIsRejected()
    {
        await Assert.That(() => new StringletPool(-1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task EmptyAndNullValuesAreNotStored()
    {
        var pool = new StringletPool();
        await Assert.That(ReferenceEquals(pool.GetOrAdd(default(Stringlet)), string.Empty)).IsTrue();
        await Assert.That(ReferenceEquals(pool.GetOrAdd(new Stringlet("abc", 1, 0)), string.Empty)).IsTrue();
        await Assert.That(ReferenceEquals(pool.GetOrAdd((string?)null), string.Empty)).IsTrue();
        await Assert.That(ReferenceEquals(pool.GetOrAdd(ReadOnlySpan<char>.Empty), string.Empty)).IsTrue();
        await Assert.That(pool.Count).IsEqualTo(0);
        await Assert.That(pool.TryGetValue(default, out string? empty)).IsTrue();
        await Assert.That(ReferenceEquals(empty, string.Empty)).IsTrue();
    }

    [Test]
    public async Task ClearEmptiesThePool()
    {
        var pool = new StringletPool();
        foreach (string s in new[] { "a", "b", "c" }) pool.GetOrAdd(s);
        pool.Clear();
        await Assert.That(pool.Count).IsEqualTo(0);
        await Assert.That(pool.TryGetValue("a", out _) || pool.TryGetValue("b", out _) || pool.TryGetValue("c", out _)).IsFalse();
        string again = new('a', 1);
        await Assert.That(ReferenceEquals(pool.GetOrAdd(again), again)).IsTrue();
    }

    [Test]
    public async Task CapacityPresizesThePool()
    {
        var pool = new StringletPool(1000);
        for (int i = 0; i < 1000; i++) pool.GetOrAdd(i.ToString());
        await Assert.That(pool.Count).IsEqualTo(1000);
    }

    // ---- Properties ----

    private const string Alphabet = "aAbBzZ0-_éÉßǅǆǄİıi\u00b5\u039c\u03bc\ud83d\ude00\ud801\udc28\ud801\udc00";

    private enum Kind { Slice, Span, String }

    /// <summary>A value to pool: its text, how it is passed in, and padding that makes it a slice.</summary>
    private static readonly Gen<(string Text, Kind Kind, string Pre, string Post)> Values =
        Gen.Select(Gen.String[Gen.Char[Alphabet], 0, 4], Gen.Enum<Kind>(), Gen.String[Gen.Char[Alphabet], 0, 2], Gen.String[Gen.Char[Alphabet], 0, 2]);

    private static readonly Gen<((string Text, Kind Kind, string Pre, string Post)[] Ops, bool IgnoreCase, int ClearAt)> Sequences =
        Gen.Select(Values.Array[0, 300], Gen.Bool, Gen.Int[-1, 300]);

    [Test]
    public async Task ResultsMatchAHashSet()
    {
        int checks = 0;
        Sequences.Sample(c =>
        {
            var pool = new StringletPool(c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
            var set = new HashSet<string>(c.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            for (int i = 0; i < c.Ops.Length; i++)
            {
                if (i == c.ClearAt)
                {
                    pool.Clear();
                    set.Clear();
                }

                (string text, Kind kind, string pre, string post) = c.Ops[i];
                string padded = pre + text + post;
                Stringlet view = new(padded, pre.Length, text.Length);

                // The oracle: the set's instance, or a new one that the pool is expected to add.
                bool present = pool.TryGetValue(view, out string? before);
                string result = kind switch
                {
                    Kind.Slice => pool.GetOrAdd(view),
                    Kind.Span => pool.GetOrAdd(view.AsSpan()),
                    _ => pool.GetOrAdd(text),
                };

                if (!string.Equals(result, text, c.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    throw new InvalidOperationException($"{Slice.Escape(text)}: got {Slice.Escape(result)}");

                if (text.Length == 0)
                {
                    if (!ReferenceEquals(result, string.Empty) || !present) throw new InvalidOperationException("empty value");
                    continue;
                }

                if (set.TryGetValue(text, out string? held))
                {
                    if (!present || !ReferenceEquals(result, held) || !ReferenceEquals(before, held))
                        throw new InvalidOperationException($"{Slice.Escape(text)}: not the held instance {Slice.Escape(held)}");
                }
                else
                {
                    if (present) throw new InvalidOperationException($"{Slice.Escape(text)}: found {Slice.Escape(before)} the set lacks");
                    if (kind == Kind.String && !ReferenceEquals(result, text)) throw new InvalidOperationException("string not added as-is");
                    set.Add(result);
                }

                if (pool.Count != set.Count) throw new InvalidOperationException($"Count {pool.Count}, set {set.Count}");
                checks++;
            }
        }, iter: 200);
        await Assert.That(checks).IsGreaterThan(0);
    }

    [Test]
    public async Task ManyDistinctValuesSurviveGrowth()
    {
        var pool = new StringletPool();
        var held = new List<string>();
        for (int i = 0; i < 5000; i++) held.Add(pool.GetOrAdd("k" + i.ToString()));
        for (int i = 0; i < 5000; i++)
        {
            string probe = "xk" + i.ToString();
            if (!ReferenceEquals(pool.GetOrAdd(new Stringlet(probe, 1, probe.Length - 1)), held[i])) throw new InvalidOperationException(probe);
        }
        await Assert.That(pool.Count).IsEqualTo(5000);
    }

#if NET8_0_OR_GREATER && !STRINGLET_NETSTANDARD
    // ---- Allocation ----

    private static readonly Stringlet Line = new("GET /index.html 200 GET /about 404");
    private static string? s_sink;

    [Test]
    [Arguments(StringComparison.Ordinal)]
    [Arguments(StringComparison.OrdinalIgnoreCase)]
    public async Task HitsDoNotAllocate(StringComparison comparison)
    {
        var pool = new StringletPool(comparison);
        pool.GetOrAdd(Line.Slice(0, 3));
        long bytes = Allocations.Measure(() =>
        {
            Stringlet verb = Line.Slice(20, 3); // the second "GET"
            s_sink = pool.GetOrAdd(verb);
            if (!pool.TryGetValue(verb, out s_sink)) throw new InvalidOperationException();
            s_sink = pool.GetOrAdd(verb.AsSpan());
        });
        await Assert.That(bytes).IsEqualTo(0);
        await Assert.That(pool.Count).IsEqualTo(1);
    }
#endif
}
