using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    #region Equality

    /// <summary>Determines whether this view and <paramref name="value"/> have the same characters (ordinal). The null state equals only the null state.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(Stringlet value)
    {
        if (_value is null) return value._value is null;
        if (value._value is null || _length != value._length) return false;
        if (ReferenceEquals(_value, value._value) && _start == value._start) return true;
#if !NET6_0_OR_GREATER
        // .NET Framework: string's own comparison over the two ranges, not portable spans (changes netframework-fast-path,
        // perf-parity-round-1).
        // An empty range is not compared: .NET Framework's CompareOrdinal does not report two of them equal. Long views
        // compare faster as spans.
        if (!DictionaryHashing.RuntimeHashes)
        {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            return _length == 0 || EqualsPinned(_value, _start, value._value, value._start, _length);
#else
            if (_length >= DictionaryHashing.CompareCutoff) return SequenceEqualSpan(value);
            return _length == 0 || string.CompareOrdinal(_value, _start, value._value, value._start, _length) == 0;
#endif
        }
#endif
        return AsSpan().SequenceEqual(value.AsSpan());
    }

    /// <summary>Determines whether this view has the same characters as <paramref name="value"/> (ordinal). The null state equals only <see langword="null"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(string? value)
    {
        if (_value is null) return value is null;
        if (value is null || _length != value.Length) return false;
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            return _length == 0 || EqualsPinned(_value, _start, value, 0, _length);
#else
            if (_length >= DictionaryHashing.CompareCutoff) return SequenceEqualSpan(value);
            return _length == 0 || string.CompareOrdinal(_value, _start, value, 0, _length) == 0;
#endif
        }
#endif
        return AsSpan().SequenceEqual(value.AsSpan());
    }

    /// <summary>
    /// Determines whether <paramref name="obj"/> is a <see cref="Stringlet"/> or a <see cref="string"/> with the same characters (ordinal).
    /// </summary>
    public override bool Equals(object? obj) => obj switch
    {
        Stringlet s => Equals(s),
        string str => Equals(str),
        null => false,
        _ => false,
    };

    /// <summary>Determines whether this view and <paramref name="value"/> have the same characters under <paramref name="comparisonType"/>.</summary>
    public bool Equals(Stringlet value, StringComparison comparisonType)
    {
        if (_value is null || value._value is null)
        {
            CheckStringComparison(comparisonType);
            return _value is null && value._value is null;
        }
        return EqualsCore(this, value, comparisonType);
    }

    /// <summary>Determines whether two views have the same characters (ordinal).</summary>
    public static bool Equals(Stringlet a, Stringlet b) => a.Equals(b);

    /// <summary>Determines whether two views have the same characters under <paramref name="comparisonType"/>.</summary>
    public static bool Equals(Stringlet a, Stringlet b, StringComparison comparisonType) => a.Equals(b, comparisonType);

#if NET6_0_OR_GREATER
    // The netstandard2.0 one is in Stringlet.Equality.Framework.cs.
    private static bool EqualsCore(Stringlet a, Stringlet b, StringComparison comparisonType)
    {
        switch (comparisonType)
        {
            case StringComparison.Ordinal:
                CheckStringComparison(comparisonType);
                return a._length == b._length && a.AsSpan().SequenceEqual(b.AsSpan());
            default:
                return a.AsSpan().Equals(b.AsSpan(), comparisonType);
        }
    }
#endif

    /// <summary>Determines whether two views have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(Stringlet left, Stringlet right) => left.Equals(right);

    /// <summary>Determines whether two views have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(Stringlet left, Stringlet right) => !left.Equals(right);

    /// <summary>Determines whether a view and a string have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(Stringlet left, string? right) => left.Equals(right);

    /// <summary>Determines whether a view and a string have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(Stringlet left, string? right) => !left.Equals(right);

    /// <summary>Determines whether a string and a view have the same characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator ==(string? left, Stringlet right) => right.Equals(left);

    /// <summary>Determines whether a string and a view have different characters (ordinal).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool operator !=(string? left, Stringlet right) => !right.Equals(left);

    #endregion

    #region Hashing

    /// <summary>
    /// Returns the hash code for this view's characters. It equals <see cref="string.GetHashCode()"/> of the equivalent string
    /// in the same process, on every supported runtime. The null state returns 0.
    /// </summary>
    public override int GetHashCode()
    {
        string? value = _value;
        if (value is null) return 0;
        if (_length == value.Length) return value.GetHashCode();
        return StringletHashing.GetHashCode(value, _start, _length);
    }

    /// <summary>Returns the hash code for this view's characters under <paramref name="comparisonType"/>, matching <c>string.GetHashCode(StringComparison)</c>.</summary>
    public int GetHashCode(StringComparison comparisonType)
    {
        if (comparisonType == StringComparison.Ordinal) return GetHashCode();
#if !NET6_0_OR_GREATER
        if (comparisonType == StringComparison.OrdinalIgnoreCase && StringletHashing.CanHashIgnoreCase && _value is { } text
            && StringletHashing.TryHashIgnoreCase(text, _start, _length, out int hash))
        {
            return hash;
        }
#endif
        return StringletHashing.GetHashCode(this, comparisonType);
    }

    /// <summary>Returns the hash code of <paramref name="value"/>, matching <c>string.GetHashCode()</c> for the same characters.</summary>
    public static int GetHashCode(ReadOnlySpan<char> value) => StringletHashing.GetHashCode(value);

    /// <summary>Returns the hash code of <paramref name="value"/> under <paramref name="comparisonType"/>.</summary>
    public static int GetHashCode(ReadOnlySpan<char> value, StringComparison comparisonType) =>
        comparisonType == StringComparison.Ordinal
            ? StringletHashing.GetHashCode(value)
            : StringletHashing.GetHashCode(new Stringlet(value), comparisonType);

    #endregion
}
