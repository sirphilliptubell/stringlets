using System;
#if !NET6_0_OR_GREATER
using System.Reflection;
#endif

namespace Stringlets;

/// <summary>
/// Produces hash codes equal to <see cref="string.GetHashCode()"/> for the same characters, on every runtime.
/// </summary>
/// <remarks>
/// net6+ builds call <c>string.GetHashCode(ReadOnlySpan&lt;char&gt;)</c>. The netstandard2.0 build picks, once per process:
/// <list type="number">
/// <item>the same API bound through reflection (.NET Core 3.0+ runtimes);</item>
/// <item>a port of the .NET Framework legacy (non-randomized) algorithm, used only after it is verified against the running runtime;</item>
/// <item>otherwise, hashing a materialized string (exact, but allocates).</item>
/// </list>
/// </remarks>
internal static partial class StringletHashing
{
#if NET6_0_OR_GREATER
    public static int GetHashCode(string value, int start, int length) => string.GetHashCode(value.AsSpan(start, length));

    public static int GetHashCode(ReadOnlySpan<char> value) => string.GetHashCode(value);

    public static int GetHashCode(Stringlet value, StringComparison comparisonType) => string.GetHashCode(value.AsSpan(), comparisonType);
#else
    private delegate int SpanHasher(ReadOnlySpan<char> value);

    private delegate int SpanComparisonHasher(ReadOnlySpan<char> value, StringComparison comparisonType);

    internal enum Strategy
    {
        SpanApi,
        Legacy64,
        Legacy32,
        Materialize,
    }

    // Field initializers, not a static constructor: the class is then beforefieldinit, so .NET Framework's JIT runs them
    // once before compiling a caller and reads the fields with no initialization check per call (change
    // netframework-fast-path). They run in this order; s_probes must come before SelectedStrategy.
    private static readonly string[] s_probes =
    {
        "", "a", "ab", "abc", "abcd", "abcde", "abcdef", "Hello, World!", "a\0b", "\0", "\u00e9\u4e2d\ud83d\ude00", "The quick brown fox jumps over the lazy dog",
        "\u00e9\u00c9\u00ff", "stra\u00dfe \u0131\u0130 \u0436\u03c3\u03c2 \u4e2d",
    };

    private static readonly SpanHasher? s_spanHasher = Bind<SpanHasher>(typeof(ReadOnlySpan<char>));
    private static readonly SpanComparisonHasher? s_spanComparisonHasher = Bind<SpanComparisonHasher>(typeof(ReadOnlySpan<char>), typeof(StringComparison));
    internal static readonly Strategy SelectedStrategy = Select();

    /// <summary>True when the 64-bit legacy port was verified; lets callers skip the strategy switch.</summary>
    internal static readonly bool IsLegacy64 = SelectedStrategy == Strategy.Legacy64;

    private static T? Bind<T>(params Type[] parameters) where T : Delegate
    {
        try
        {
            MethodInfo? m = typeof(string).GetMethod("GetHashCode", BindingFlags.Public | BindingFlags.Static, null, parameters, null);
            return m is null ? null : (T)Delegate.CreateDelegate(typeof(T), m);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Strategy Select()
    {
        if (s_spanHasher is not null && Verify(static s => s_spanHasher!(s.AsSpan()))) return Strategy.SpanApi;
        if (Verify(static s => Legacy64(s.AsSpan()))) return Strategy.Legacy64;
        if (Verify(static s => Legacy32(s.AsSpan()))) return Strategy.Legacy32;
        return Strategy.Materialize;
    }

    // The upper case of characters outside ASCII, in pages of 256, each filled when it is first needed.
    // Before CanHashIgnoreCase, whose initializer uses it.
    private static readonly char[]?[] s_upperPages = new char[]?[256];

    // For each high surrogate: 0 not known yet, 1 none of its pairs has another upper case, 2 some do.
    private static readonly byte[] s_pairCase = new byte[0x400];

    /// <summary>
    /// Whether this runtime's <c>StringComparer.OrdinalIgnoreCase</c> hashes text as <see cref="TryHashIgnoreCase"/> does.
    /// .NET Framework does, on 32 and 64 bits, unless it is set to randomize string hashes.
    /// </summary>
    internal static readonly bool CanHashIgnoreCase = Verify(static s => TryHashIgnoreCase(s, 0, s.Length, out int hash) ? hash : StringComparer.OrdinalIgnoreCase.GetHashCode(s), StringComparer.OrdinalIgnoreCase);

    private const int IgnoreCaseSeed = 5381;

    /// <summary>
    /// The hash of .NET Framework's <c>StringComparer.OrdinalIgnoreCase</c>: each character in upper case, up to the first
    /// '\0'. False when it first meets a high surrogate with pairs that have an upper case, which their halves don't show.
    /// </summary>
    internal static bool TryHashIgnoreCase(string text, int start, int length, out int hash)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return TryHashIgnoreCasePinned(text, start, length, out hash);
#else
        hash = IgnoreCaseSeed;
        for (int i = start; i < start + length; i++)
        {
            char c = text[i];
            if (c == 0) break;
            if (c > 0x7F)
            {
                if (char.IsHighSurrogate(c) && PairsHaveCase(c)) return false;
                c = (s_upperPages[c >> 8] ?? UpperPage(c >> 8))[c & 0xFF];
            }
            else if ((uint)(c - 'a') <= 'z' - 'a')
            {
                c = (char)(c - 0x20);
            }
            hash = unchecked(((hash << 5) + hash) ^ c);
        }
        return true;
#endif
    }

    /// <summary>
    /// Fills a page of upper-case characters from the runtime's own hashes of single characters, which are the seed's part
    /// with the upper-case character over its low 16 bits. So the characters are those the runtime hashes, whichever
    /// casing table it has.
    /// </summary>
    private static char[] UpperPage(int page)
    {
        char[] upper = new char[256];
        for (int i = 0; i < upper.Length; i++)
        {
            char c = (char)((page << 8) | i);
            upper[i] = (char)(StringComparer.OrdinalIgnoreCase.GetHashCode(c.ToString()) ^ (IgnoreCaseSeed * 33));
        }
        System.Threading.Volatile.Write(ref s_upperPages[page], upper);
        return upper;
    }

    private static bool PairsHaveCase(char high)
    {
        byte known = s_pairCase[high & 0x3FF];
        return known == 0 ? FindPairCase(high) : known == 2;
    }

    /// <summary>Asks the runtime for the hash of all 1024 pairs, once for each high surrogate that occurs.</summary>
    private static bool FindPairCase(char high)
    {
        bool found = false;
        int first = unchecked(((IgnoreCaseSeed * 33) ^ high) * 33);
        for (int low = 0xDC00; low <= 0xDFFF && !found; low++)
        {
            found = StringComparer.OrdinalIgnoreCase.GetHashCode(new string([high, (char)low])) != (first ^ low);
        }
        s_pairCase[high & 0x3FF] = found ? (byte)2 : (byte)1;
        return found;
    }

    private static bool Verify(Func<string, int> candidate, StringComparer? comparer = null)
    {
        foreach (string probe in s_probes)
        {
            if (candidate(probe) != (comparer is null ? probe.GetHashCode() : comparer.GetHashCode(probe))) return false;
        }
        return true;
    }

    // The legacy ports read the view's own string through the string indexer: on .NET Framework, where they run, it costs
    // about half a portable span read (change netframework-fast-path). They return what the span ports return.
    public static int GetHashCode(string value, int start, int length) =>
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        !IsLegacy64 ? GetHashCodeOther(value, start, length) : length < PinnedHash ? Legacy64(value, start, length) : Legacy64Pinned(value, start, length);
#else
        IsLegacy64 ? Legacy64(value, start, length) : GetHashCodeOther(value, start, length);
#endif

    private static int GetHashCodeOther(string value, int start, int length) => SelectedStrategy switch
    {
        Strategy.SpanApi => s_spanHasher!(value.AsSpan(start, length)),
        Strategy.Legacy64 => Legacy64(value, start, length),
        Strategy.Legacy32 => Legacy32(value, start, length),
        _ => value.Substring(start, length).GetHashCode(),
    };

    /// <summary>True when the runtime's own span hashes, plain and by comparison, were bound (.NET Core 3.0+ runtimes).</summary>
    internal static bool HasRuntimeSpanHashes => SelectedStrategy == Strategy.SpanApi && s_spanComparisonHasher is not null;

    /// <summary>The runtime's <c>string.GetHashCode(ReadOnlySpan&lt;char&gt;, StringComparison)</c>. Only valid when <see cref="HasRuntimeSpanHashes"/>.</summary>
    internal static int RuntimeHash(ReadOnlySpan<char> value, StringComparison comparisonType) => s_spanComparisonHasher!(value, comparisonType);

    public static int GetHashCode(ReadOnlySpan<char> value) => SelectedStrategy switch
    {
        Strategy.SpanApi => s_spanHasher!(value),
        Strategy.Legacy64 => Legacy64(value),
        Strategy.Legacy32 => Legacy32(value),
        _ => value.ToString().GetHashCode(),
    };

    public static int GetHashCode(Stringlet value, StringComparison comparisonType)
    {
        if (s_spanComparisonHasher is not null) return HashSpan(value, comparisonType);
        string s = value.ToString();
        return comparisonType switch
        {
            StringComparison.CurrentCulture => StringComparer.CurrentCulture.GetHashCode(s),
            StringComparison.CurrentCultureIgnoreCase => StringComparer.CurrentCultureIgnoreCase.GetHashCode(s),
            StringComparison.InvariantCulture => StringComparer.InvariantCulture.GetHashCode(s),
            StringComparison.InvariantCultureIgnoreCase => StringComparer.InvariantCultureIgnoreCase.GetHashCode(s),
            StringComparison.Ordinal => s.GetHashCode(),
            StringComparison.OrdinalIgnoreCase => StringComparer.OrdinalIgnoreCase.GetHashCode(s),
            _ => throw new ArgumentException("The string comparison type passed in is currently not supported.", nameof(comparisonType)),
        };
    }

    // Out of line, so GetHashCode has no span locals for .NET Framework to clear.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static int HashSpan(in Stringlet value, StringComparison comparisonType) => s_spanComparisonHasher!(value.AsSpan(), comparisonType);

    /// <summary>Port of the .NET Framework 64-bit legacy string hash. It stops at the first '\0', like the original, which reads a null-terminated buffer.</summary>
    internal static int Legacy64(ReadOnlySpan<char> s)
    {
        unchecked
        {
            int hash1 = 5381;
            int hash2 = hash1;
            int i = 0;
            int c;
            while ((c = At(s, i)) != 0)
            {
                hash1 = ((hash1 << 5) + hash1) ^ c;
                c = At(s, i + 1);
                if (c == 0) break;
                hash2 = ((hash2 << 5) + hash2) ^ c;
                i += 2;
            }
            return hash1 + (hash2 * 1566083941);
        }
    }

    /// <summary>Port of the .NET Framework 32-bit legacy string hash, which reads pairs of characters as 32-bit integers (including the terminator).</summary>
    internal static int Legacy32(ReadOnlySpan<char> s)
    {
        unchecked
        {
            int hash1 = (5381 << 16) + 5381;
            int hash2 = hash1;
            int len = s.Length;
            int i = 0;
            while (len > 2)
            {
                hash1 = ((hash1 << 5) + hash1 + (hash1 >> 27)) ^ Pair(s, i);
                hash2 = ((hash2 << 5) + hash2 + (hash2 >> 27)) ^ Pair(s, i + 2);
                i += 4;
                len -= 4;
            }
            if (len > 0)
            {
                hash1 = ((hash1 << 5) + hash1 + (hash1 >> 27)) ^ Pair(s, i);
            }
            return hash1 + (hash2 * 1566083941);
        }
    }

    /// <summary><see cref="Legacy64(ReadOnlySpan{char})"/> over <c>s[start..start+length]</c>.</summary>
    internal static int Legacy64(string s, int start, int length)
    {
        unchecked
        {
            int hash1 = 5381;
            int hash2 = hash1;
            int end = start + length;
            int i = start;
            // Pairs of chars, stopping at the first '\0' like the original.
            for (; i + 1 < end; i += 2)
            {
                int c = s[i];
                if (c == 0) return hash1 + (hash2 * 1566083941);
                hash1 = ((hash1 << 5) + hash1) ^ c;
                c = s[i + 1];
                if (c == 0) return hash1 + (hash2 * 1566083941);
                hash2 = ((hash2 << 5) + hash2) ^ c;
            }
            // An odd last char goes to hash1; the terminator after it ends the loop.
            if (i < end)
            {
                int c = s[i];
                if (c != 0) hash1 = ((hash1 << 5) + hash1) ^ c;
            }
            return hash1 + (hash2 * 1566083941);
        }
    }

    /// <summary><see cref="Legacy32(ReadOnlySpan{char})"/> over <c>s[start..start+length]</c>.</summary>
    internal static int Legacy32(string s, int start, int length)
    {
        unchecked
        {
            int hash1 = (5381 << 16) + 5381;
            int hash2 = hash1;
            int i = start;
            int len = length;
            for (; len >= 4; i += 4, len -= 4)
            {
                hash1 = ((hash1 << 5) + hash1 + (hash1 >> 27)) ^ (s[i] | (s[i + 1] << 16));
                hash2 = ((hash2 << 5) + hash2 + (hash2 >> 27)) ^ (s[i + 2] | (s[i + 3] << 16));
            }
            // The original reads the terminator as the high half of the last pair.
            if (len == 3)
            {
                hash1 = ((hash1 << 5) + hash1 + (hash1 >> 27)) ^ (s[i] | (s[i + 1] << 16));
                hash2 = ((hash2 << 5) + hash2 + (hash2 >> 27)) ^ s[i + 2];
            }
            else if (len > 0)
            {
                hash1 = ((hash1 << 5) + hash1 + (hash1 >> 27)) ^ (len == 2 ? s[i] | (s[i + 1] << 16) : s[i]);
            }
            return hash1 + (hash2 * 1566083941);
        }
    }

    private static int At(ReadOnlySpan<char> s, int i) => i < s.Length ? s[i] : 0;

    // Little-endian: the first char is the low 16 bits.
    private static int Pair(ReadOnlySpan<char> s, int i) => At(s, i) | (At(s, i + 1) << 16);
#endif
}
