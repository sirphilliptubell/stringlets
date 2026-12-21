using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

/// <summary>
/// Hashes and key equality for <see cref="StringletDictionary{TValue}"/>. Like <c>Dictionary&lt;string, T&gt;</c>, the
/// dictionary starts with a fast non-randomized hash and switches to a randomized one when it detects flooding.
/// </summary>
/// <remarks>
/// Every hash here only has to agree with <see cref="Equal"/>: equal keys get equal hashes. None of them has to equal
/// <c>string.GetHashCode()</c>.
/// <list type="bullet">
/// <item>Ordinal fast hash: a port of the runtime's <c>string.GetNonRandomizedHashCode</c> (dotnet/runtime, MIT),
/// changed to read a slice's last odd char on its own, where the original reads the string's terminating '\0'.</item>
/// <item>Ignore-case fast hash where the runtime does OrdinalIgnoreCase (.NET Core): the same hash over ASCII chars
/// with case folded, as the runtime's <c>GetNonRandomizedHashCodeOrdinalIgnoreCase</c> does. A key with a non-ASCII
/// char takes the runtime's own OrdinalIgnoreCase hash, which agrees with its equality by contract; this is sound
/// because ordinal ignore-case never makes an all-ASCII key equal to one with a non-ASCII char (tested).</item>
/// <item>.NET Framework, which has no span hash or span ignore-case comparison: ignore-case compares, and hashes, the
/// <c>char.ToUpperInvariant</c> of each char, as <see cref="StringletPool"/> does; the randomized hash is SipHash-1-3
/// with a per-process key.</item>
/// </list>
/// </remarks>
internal static class DictionaryHashing
{
#if !NET6_0_OR_GREATER
    /// <summary>True on .NET Core runtimes, where the netstandard2.0 build binds the runtime's span hashes.</summary>
    internal static readonly bool RuntimeHashes = StringletHashing.HasRuntimeSpanHashes;
#endif

    private const uint Seed = (5381 << 16) + 5381;
    private const uint Multiplier = 1_566_083_941;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Step(uint hash, uint value) => unchecked(((hash << 5) | (hash >> 27)) + hash) ^ value;

    /// <summary>The fast ordinal hash.</summary>
    internal static int FastOrdinal(ReadOnlySpan<char> text)
    {
        uint hash1 = Seed, hash2 = Seed;
        ReadOnlySpan<uint> pairs = MemoryMarshal.Cast<char, uint>(text);
        int i = 0;
        for (; i + 1 < pairs.Length; i += 2)
        {
            hash1 = Step(hash1, pairs[i]);
            hash2 = Step(hash2, pairs[i + 1]);
        }
        if (i < pairs.Length) hash1 = Step(hash1, pairs[i]);
        if ((text.Length & 1) != 0) hash2 = Step(hash2, text[text.Length - 1]);
        return unchecked((int)(hash1 + hash2 * Multiplier));
    }

    /// <summary>The fast ignore-case hash.</summary>
    internal static int FastIgnoreCase(ReadOnlySpan<char> text)
    {
#if !NET6_0_OR_GREATER
        if (!RuntimeHashes) return FastUpperInvariant(text);
#endif
        const uint NonAscii = 0xFF80_FF80;
        const uint Fold = 0x0020_0020;
        uint hash1 = Seed, hash2 = Seed;
        ReadOnlySpan<uint> pairs = MemoryMarshal.Cast<char, uint>(text);
        int i = 0;
        for (; i + 1 < pairs.Length; i += 2)
        {
            uint p0 = pairs[i], p1 = pairs[i + 1];
            if (((p0 | p1) & NonAscii) != 0) return Randomized(text, ignoreCase: true);
            hash1 = Step(hash1, p0 | Fold);
            hash2 = Step(hash2, p1 | Fold);
        }
        if (i < pairs.Length)
        {
            uint p = pairs[i];
            if ((p & NonAscii) != 0) return Randomized(text, ignoreCase: true);
            hash1 = Step(hash1, p | Fold);
        }
        if ((text.Length & 1) != 0)
        {
            char c = text[text.Length - 1];
            if (c >= 0x80) return Randomized(text, ignoreCase: true);
            hash2 = Step(hash2, (uint)c | 0x20);
        }
        return unchecked((int)(hash1 + hash2 * Multiplier));
    }

    /// <summary>The randomized hash the dictionary switches to when it detects flooding.</summary>
    internal static int Randomized(ReadOnlySpan<char> text, bool ignoreCase)
    {
#if NET6_0_OR_GREATER
        return ignoreCase ? string.GetHashCode(text, StringComparison.OrdinalIgnoreCase) : string.GetHashCode(text);
#else
        if (RuntimeHashes) return StringletHashing.RuntimeHash(text, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        return unchecked((int)SipHash.Hash13(text, ignoreCase, SipHash.ProcessKey0, SipHash.ProcessKey1));
#endif
    }

    /// <summary>Key equality: ordinal, or ordinal ignoring case as the runtime's <c>StringComparer.OrdinalIgnoreCase</c> does.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool Equal(ReadOnlySpan<char> a, ReadOnlySpan<char> b, bool ignoreCase)
    {
        if (!ignoreCase) return a.SequenceEqual(b);
#if NET6_0_OR_GREATER
        return a.Equals(b, StringComparison.OrdinalIgnoreCase);
#else
        if (RuntimeHashes) return a.Equals(b, StringComparison.OrdinalIgnoreCase);
        return EqualsUpperInvariant(a, b);
#endif
    }

#if !NET6_0_OR_GREATER
    private static bool EqualsUpperInvariant(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            char x = a[i], y = b[i];
            if (x != y && SipHash.Map(x, true) != SipHash.Map(y, true)) return false;
        }
        return true;
    }

    // The fast hash over the upper-cased chars, matching EqualsUpperInvariant.
    private static int FastUpperInvariant(ReadOnlySpan<char> text)
    {
        uint hash1 = Seed, hash2 = Seed;
        int i = 0;
        for (; i + 3 < text.Length; i += 4)
        {
            hash1 = Step(hash1, SipHash.Map(text[i], true) | ((uint)SipHash.Map(text[i + 1], true) << 16));
            hash2 = Step(hash2, SipHash.Map(text[i + 2], true) | ((uint)SipHash.Map(text[i + 3], true) << 16));
        }
        if (i + 1 < text.Length)
        {
            hash1 = Step(hash1, SipHash.Map(text[i], true) | ((uint)SipHash.Map(text[i + 1], true) << 16));
            i += 2;
        }
        if (i < text.Length) hash2 = Step(hash2, SipHash.Map(text[i], true));
        return unchecked((int)(hash1 + hash2 * Multiplier));
    }
#endif
}
