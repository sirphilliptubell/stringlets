using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Stringlets;

/// <summary>
/// Hands out one shared string per distinct character sequence, so text that is kept, such as tokens a parser sees
/// again and again, holds one copy instead of many. A lookup that finds its value never allocates.
/// </summary>
/// <remarks>
/// <para>
/// Pooling is slower than allocating a short string: use it when the strings are kept, to save memory and GC work,
/// not for speed.
/// </para>
/// <para>
/// The pool has no size limit: it grows with every distinct value and keeps each one until <see cref="Clear"/>. A pool
/// fed untrusted input should be bounded or cleared by the caller. It is not thread-safe; callers that share a pool
/// across threads must synchronize access.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// var pool = new StringletPool();
/// Stringlet pair = "red,red";
/// string first = pool.GetOrAdd(pair.Before(',')), second = pool.GetOrAdd(pair.After(','));
/// Console.WriteLine(ReferenceEquals(first, second)); // True
/// </code>
/// </example>
public sealed class StringletPool
{
    private const int DefaultCapacity = 16;

    private struct Entry
    {
        public int Hash;
        public string? Value;
    }

    private readonly bool _ignoreCase;
#if !NET6_0_OR_GREATER
    private readonly bool _runtimeHash = StringletHashing.HasRuntimeSpanHashes;
    private readonly uint _seed = (uint)Guid.NewGuid().GetHashCode();
#endif
    private Entry[] _entries;
    private int _count;

    /// <summary>Creates an empty pool that compares ordinally.</summary>
    public StringletPool()
        : this(0, StringComparison.Ordinal)
    {
    }

    /// <summary>Creates an empty pool that compares with <paramref name="comparisonType"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not <see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</exception>
    public StringletPool(StringComparison comparisonType)
        : this(0, comparisonType)
    {
    }

    /// <summary>Creates an empty pool with room for <paramref name="capacity"/> strings before it grows.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is negative.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not <see cref="StringComparison.Ordinal"/> or <see cref="StringComparison.OrdinalIgnoreCase"/>.</exception>
    public StringletPool(int capacity, StringComparison comparisonType = StringComparison.Ordinal)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity));
        if (comparisonType is not (StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase))
        {
            ThrowHelper.ThrowArgument("Only StringComparison.Ordinal and StringComparison.OrdinalIgnoreCase are supported.", nameof(comparisonType));
        }

        _ignoreCase = comparisonType == StringComparison.OrdinalIgnoreCase;
        _entries = new Entry[SizeFor(capacity)];
    }

    /// <summary>Gets the number of distinct strings in the pool.</summary>
    public int Count => _count;

    /// <summary>
    /// Returns the pool's string equal to <paramref name="value"/>, adding one if there is none. A value that covers its
    /// whole string is added as that string; a slice is added as a new string holding only its characters. Returns
    /// <see cref="string.Empty"/>, without adding, for an empty value or the null state.
    /// </summary>
    public string GetOrAdd(Stringlet value)
    {
        if (value.Length == 0) return string.Empty;
#if !NET6_0_OR_GREATER
        if (!_runtimeHash)
        {
            // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
            int stringHash = SeededHash(value.OriginalString!, value.Start, value.Length);
            int stringSlot = Find(value, stringHash);
            return _entries[stringSlot].Value ?? Add(stringSlot, stringHash, value.IsWholeString ? value.OriginalString! : value.ToString());
        }
#endif
        ReadOnlySpan<char> span = value.AsSpan();
        int hash = Hash(span);
        int slot = Find(span, hash);
        string? found = _entries[slot].Value;
        if (found is not null) return found;
        return Add(slot, hash, value.IsWholeString ? value.OriginalString! : span.ToString());
    }

    /// <summary>
    /// Returns the pool's string equal to <paramref name="value"/>, adding <paramref name="value"/> itself if there is
    /// none, like <see cref="string.Intern(string)"/>. Returns <see cref="string.Empty"/>, without adding, for an empty or
    /// null string.
    /// </summary>
    public string GetOrAdd(string? value)
    {
        if (value is null || value.Length == 0) return string.Empty;
        ReadOnlySpan<char> span = value.AsSpan();
        int hash = Hash(span);
        int slot = Find(span, hash);
        return _entries[slot].Value ?? Add(slot, hash, value);
    }

    /// <summary>
    /// Returns the pool's string equal to <paramref name="value"/>, adding a new string with those characters if there
    /// is none. Returns <see cref="string.Empty"/>, without adding, for an empty span.
    /// </summary>
    public string GetOrAdd(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return string.Empty;
        int hash = Hash(value);
        int slot = Find(value, hash);
        return _entries[slot].Value ?? Add(slot, hash, value.ToString());
    }

    /// <summary>
    /// Gets the pool's string equal to <paramref name="value"/>, without adding. An empty value or the null state finds
    /// <see cref="string.Empty"/>.
    /// </summary>
    public bool TryGetValue(Stringlet value, [MaybeNullWhen(false)] out string actualValue)
    {
        if (value.Length == 0)
        {
            actualValue = string.Empty;
            return true;
        }

#if !NET6_0_OR_GREATER
        if (!_runtimeHash)
        {
            actualValue = _entries[Find(value, SeededHash(value.OriginalString!, value.Start, value.Length))].Value;
            return actualValue is not null;
        }
#endif
        ReadOnlySpan<char> span = value.AsSpan();
        actualValue = _entries[Find(span, Hash(span))].Value;
        return actualValue is not null;
    }

    /// <summary>Removes every string from the pool.</summary>
    public void Clear()
    {
        Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
    }

    // Open addressing with linear probing. Returns the slot holding an equal value, or the empty slot where it belongs.
    private int Find(ReadOnlySpan<char> value, int hash)
    {
        Entry[] entries = _entries;
        int mask = entries.Length - 1;
        int i = hash & mask;
        while (true)
        {
            ref Entry e = ref entries[i];
            if (e.Value is null || (e.Hash == hash && Equal(value, e.Value.AsSpan()))) return i;
            i = (i + 1) & mask;
        }
    }

#if !NET6_0_OR_GREATER
    // Find for a view, reading its string and the stored strings through the string indexer.
    private int Find(Stringlet value, int hash)
    {
        Entry[] entries = _entries;
        int mask = entries.Length - 1;
        int i = hash & mask;
        string source = value.OriginalString!;
        int start = value.Start, length = value.Length;
        while (true)
        {
            ref Entry e = ref entries[i];
            string? stored = e.Value;
            if (stored is null) return i;
            if (e.Hash == hash && stored.Length == length && EqualAt(source, start, stored, length)) return i;
            i = (i + 1) & mask;
        }
    }

    private bool EqualAt(string source, int start, string stored, int length)
    {
        if (!_ignoreCase) return DictionaryHashing.Equal(source, start, stored, 0, length, ignoreCase: false);
        for (int i = 0; i < length; i++)
        {
            char x = source[start + i], y = stored[i];
            if (x != y && char.ToUpperInvariant(x) != char.ToUpperInvariant(y)) return false;
        }
        return true;
    }
#endif

    private string Add(int slot, int hash, string value)
    {
        _entries[slot] = new Entry { Hash = hash, Value = value };
        // Keep the table at most three quarters full, so probes stay short and there is always an empty slot.
        if (++_count > _entries.Length / 4 * 3) Grow();
        return value;
    }

    private void Grow()
    {
        Entry[] old = _entries;
        var entries = new Entry[old.Length * 2];
        int mask = entries.Length - 1;
        foreach (Entry e in old)
        {
            if (e.Value is null) continue;
            int i = e.Hash & mask;
            while (entries[i].Value is not null) i = (i + 1) & mask;
            entries[i] = e;
        }
        _entries = entries;
    }

    private static int SizeFor(int capacity)
    {
        int size = DefaultCapacity;
        // Smallest power of two that holds capacity at three quarters full.
        while (size / 4 * 3 < capacity)
        {
            if (size >= 1 << 30) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity));
            size <<= 1;
        }
        return size;
    }

    // The hash only has to agree with Equal inside this pool; it need not match string.GetHashCode.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int Hash(ReadOnlySpan<char> value)
    {
#if NET6_0_OR_GREATER
        return _ignoreCase ? string.GetHashCode(value, StringComparison.OrdinalIgnoreCase) : string.GetHashCode(value);
#else
        if (_runtimeHash) return StringletHashing.RuntimeHash(value, _ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        return SeededHash(value);
#endif
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Equal(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        if (!_ignoreCase) return a.SequenceEqual(b);
#if NET6_0_OR_GREATER
        return a.Equals(b, StringComparison.OrdinalIgnoreCase);
#else
        if (_runtimeHash) return a.Equals(b, StringComparison.OrdinalIgnoreCase);
        return EqualsUpperInvariant(a, b);
#endif
    }

#if !NET6_0_OR_GREATER
    // .NET Framework: OrdinalIgnoreCase compares each char by its invariant upper case. The portable span
    // comparison copies both spans to strings, so the pool compares, and hashes, char by char itself.
    private static bool EqualsUpperInvariant(ReadOnlySpan<char> a, ReadOnlySpan<char> b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            char x = a[i], y = b[i];
            if (x != y && char.ToUpperInvariant(x) != char.ToUpperInvariant(y)) return false;
        }
        return true;
    }

    // A seeded multiply-xor hash with a final mix, used only where the runtime has no span hash.
    internal int SeededHash(ReadOnlySpan<char> value)
    {
        unchecked
        {
            uint h = _seed ^ (uint)value.Length;
            foreach (char ch in value)
            {
                char c = _ignoreCase && ch >= 'a' ? char.ToUpperInvariant(ch) : ch;
                h = (h ^ c) * 0x9E3779B1u;
                h ^= h >> 15;
            }
            return Finish(h);
        }
    }

    // The same hash over value[start..start+length], read through the string indexer, which on .NET Framework costs
    // about half a portable span read (change netframework-fast-path).
    internal int SeededHash(string value, int start, int length)
    {
        unchecked
        {
            uint h = _seed ^ (uint)length;
            for (int i = start, end = start + length; i < end; i++)
            {
                char ch = value[i];
                char c = _ignoreCase && ch >= 'a' ? char.ToUpperInvariant(ch) : ch;
                h = (h ^ c) * 0x9E3779B1u;
                h ^= h >> 15;
            }
            return Finish(h);
        }
    }

    private static int Finish(uint h)
    {
        unchecked
        {
            h ^= h >> 16;
            h *= 0x85EBCA6Bu;
            h ^= h >> 13;
            return (int)h;
        }
    }
#endif
}
