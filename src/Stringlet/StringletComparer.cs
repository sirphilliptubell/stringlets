using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

namespace Stringlets;

/// <summary>
/// Compares <see cref="Stringlet"/> values by content, mirroring <see cref="StringComparer"/>. Results match the
/// corresponding <see cref="StringComparer"/> applied to the equivalent strings. The null state sorts before everything else.
/// </summary>
/// <example>
/// <code>
/// var names = new HashSet&lt;Stringlet&gt;(StringletComparer.OrdinalIgnoreCase) { "Ada" };
/// Console.WriteLine(names.Contains("ADA")); // True
/// </code>
/// </example>
public abstract class StringletComparer : IComparer<Stringlet>, IEqualityComparer<Stringlet>, IComparer, IEqualityComparer
{
    private static readonly StringletComparer s_ordinal = new OrdinalStringletComparer(ignoreCase: false);
    private static readonly StringletComparer s_ordinalIgnoreCase = new OrdinalStringletComparer(ignoreCase: true);
    private static readonly StringletComparer s_invariant = new CultureStringletComparer(CultureInfo.InvariantCulture.CompareInfo, CompareOptions.None);
    private static readonly StringletComparer s_invariantIgnoreCase = new CultureStringletComparer(CultureInfo.InvariantCulture.CompareInfo, CompareOptions.IgnoreCase);

    private protected StringletComparer()
    {
    }

    /// <summary>Gets a comparer that performs a case-sensitive ordinal comparison.</summary>
    public static StringletComparer Ordinal => s_ordinal;

    /// <summary>Gets a comparer that performs a case-insensitive ordinal comparison.</summary>
    public static StringletComparer OrdinalIgnoreCase => s_ordinalIgnoreCase;

    /// <summary>Gets a comparer that performs a case-sensitive comparison using the current culture (as of this call).</summary>
    public static StringletComparer CurrentCulture => new CultureStringletComparer(CultureInfo.CurrentCulture.CompareInfo, CompareOptions.None);

    /// <summary>Gets a comparer that performs a case-insensitive comparison using the current culture (as of this call).</summary>
    public static StringletComparer CurrentCultureIgnoreCase => new CultureStringletComparer(CultureInfo.CurrentCulture.CompareInfo, CompareOptions.IgnoreCase);

    /// <summary>Gets a comparer that performs a case-sensitive comparison using the invariant culture.</summary>
    public static StringletComparer InvariantCulture => s_invariant;

    /// <summary>Gets a comparer that performs a case-insensitive comparison using the invariant culture.</summary>
    public static StringletComparer InvariantCultureIgnoreCase => s_invariantIgnoreCase;

    /// <summary>Creates a comparer that uses the rules of <paramref name="culture"/>.</summary>
    public static StringletComparer Create(CultureInfo culture, bool ignoreCase)
    {
        if (culture is null) ThrowHelper.ThrowArgumentNull(nameof(culture));
        return new CultureStringletComparer(culture.CompareInfo, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);
    }

    /// <summary>Creates a comparer that uses the rules of <paramref name="culture"/> and <paramref name="options"/>.</summary>
    public static StringletComparer Create(CultureInfo culture, CompareOptions options)
    {
        if (culture is null) ThrowHelper.ThrowArgumentNull(nameof(culture));
        return new CultureStringletComparer(culture.CompareInfo, options);
    }

    /// <summary>Returns the comparer for <paramref name="comparisonType"/>.</summary>
    public static StringletComparer FromComparison(StringComparison comparisonType) => comparisonType switch
    {
        StringComparison.CurrentCulture => CurrentCulture,
        StringComparison.CurrentCultureIgnoreCase => CurrentCultureIgnoreCase,
        StringComparison.InvariantCulture => InvariantCulture,
        StringComparison.InvariantCultureIgnoreCase => InvariantCultureIgnoreCase,
        StringComparison.Ordinal => Ordinal,
        StringComparison.OrdinalIgnoreCase => OrdinalIgnoreCase,
        _ => throw new ArgumentException("The string comparison type passed in is currently not supported.", nameof(comparisonType)),
    };

    /// <summary>Compares two views.</summary>
    public abstract int Compare(Stringlet x, Stringlet y);

    /// <summary>Determines whether two views are equal.</summary>
    public abstract bool Equals(Stringlet x, Stringlet y);

    /// <summary>Returns a hash code consistent with <see cref="Equals(Stringlet, Stringlet)"/>.</summary>
    public abstract int GetHashCode(Stringlet obj);

    /// <summary>Compares two objects that are <see cref="Stringlet"/> or <see cref="string"/> values; other objects must implement <see cref="IComparable"/>.</summary>
    public int Compare(object? x, object? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;
        if (TryView(x, out Stringlet sx) && TryView(y, out Stringlet sy)) return Compare(sx, sy);
        if (x is IComparable ia) return ia.CompareTo(y);
        throw new ArgumentException("At least one object must implement IComparable.");
    }

    /// <summary>Determines whether two objects that are <see cref="Stringlet"/> or <see cref="string"/> values are equal.</summary>
    public new bool Equals(object? x, object? y)
    {
        if (ReferenceEquals(x, y)) return true;
        if (x is null || y is null) return false;
        if (TryView(x, out Stringlet sx) && TryView(y, out Stringlet sy)) return Equals(sx, sy);
        return x.Equals(y);
    }

    /// <summary>Returns a hash code for an object that is a <see cref="Stringlet"/> or <see cref="string"/> value.</summary>
    public int GetHashCode(object obj)
    {
        if (obj is null) ThrowHelper.ThrowArgumentNull(nameof(obj));
        return TryView(obj, out Stringlet s) ? GetHashCode(s) : obj.GetHashCode();
    }

    private static bool TryView(object o, out Stringlet s)
    {
        switch (o)
        {
            case Stringlet v:
                s = v;
                return true;
            case string str:
                s = new Stringlet(str);
                return true;
            default:
                s = default;
                return false;
        }
    }

    private protected static int NullCompare(Stringlet x, Stringlet y) => x.IsNull ? (y.IsNull ? 0 : -1) : 1;
}

internal sealed class OrdinalStringletComparer : StringletComparer
#if NET9_0_OR_GREATER
    , IAlternateEqualityComparer<string, Stringlet>, IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>
#endif
{
    private readonly bool _ignoreCase;

    internal OrdinalStringletComparer(bool ignoreCase) => _ignoreCase = ignoreCase;

    public override int Compare(Stringlet x, Stringlet y)
    {
        if (x.IsNull || y.IsNull) return NullCompare(x, y);
        return _ignoreCase
            ? Stringlet.Compare(x, y, StringComparison.OrdinalIgnoreCase)
            : x.AsSpan().SequenceCompareTo(y.AsSpan());
    }

    public override bool Equals(Stringlet x, Stringlet y) =>
        _ignoreCase ? x.Equals(y, StringComparison.OrdinalIgnoreCase) : x.Equals(y);

    public override int GetHashCode(Stringlet obj)
    {
        if (obj.IsNull) return 0;
        return _ignoreCase ? obj.GetHashCode(StringComparison.OrdinalIgnoreCase) : obj.GetHashCode();
    }

    public override bool Equals(object? obj) => obj is OrdinalStringletComparer other && other._ignoreCase == _ignoreCase;

    public override int GetHashCode() => _ignoreCase ? 1 : 0;

#if NET9_0_OR_GREATER
    Stringlet IAlternateEqualityComparer<string, Stringlet>.Create(string alternate) => new(alternate);

    bool IAlternateEqualityComparer<string, Stringlet>.Equals(string alternate, Stringlet other) =>
        _ignoreCase ? other.Equals(alternate, StringComparison.OrdinalIgnoreCase) : other.Equals(alternate);

    int IAlternateEqualityComparer<string, Stringlet>.GetHashCode(string alternate)
    {
        ArgumentNullException.ThrowIfNull(alternate);
        return _ignoreCase ? string.GetHashCode(alternate.AsSpan(), StringComparison.OrdinalIgnoreCase) : alternate.GetHashCode();
    }

    Stringlet IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.Create(ReadOnlySpan<char> alternate) => new(alternate);

    bool IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.Equals(ReadOnlySpan<char> alternate, Stringlet other) =>
        !other.IsNull && (_ignoreCase ? other.AsSpan().Equals(alternate, StringComparison.OrdinalIgnoreCase) : other.AsSpan().SequenceEqual(alternate));

    int IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.GetHashCode(ReadOnlySpan<char> alternate) =>
        _ignoreCase ? string.GetHashCode(alternate, StringComparison.OrdinalIgnoreCase) : string.GetHashCode(alternate);
#endif
}

internal sealed class CultureStringletComparer : StringletComparer
#if NET9_0_OR_GREATER
    , IAlternateEqualityComparer<string, Stringlet>, IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>
#endif
{
    private readonly CompareInfo _compareInfo;
    private readonly CompareOptions _options;

    internal CultureStringletComparer(CompareInfo compareInfo, CompareOptions options)
    {
        _compareInfo = compareInfo;
        _options = options;
    }

    public override int Compare(Stringlet x, Stringlet y)
    {
        if (x.IsNull || y.IsNull) return NullCompare(x, y);
#if NET6_0_OR_GREATER
        return _compareInfo.Compare(x.AsSpan(), y.AsSpan(), _options);
#else
        return _compareInfo.Compare(x.ToString(), y.ToString(), _options);
#endif
    }

    public override bool Equals(Stringlet x, Stringlet y)
    {
        if (x.IsNull || y.IsNull) return x.IsNull && y.IsNull;
        return Compare(x, y) == 0;
    }

    public override int GetHashCode(Stringlet obj)
    {
        if (obj.IsNull) return 0;
#if NET6_0_OR_GREATER
        return _compareInfo.GetHashCode(obj.AsSpan(), _options);
#else
        return _compareInfo.GetHashCode(obj.ToString(), _options);
#endif
    }

    public override bool Equals(object? obj) =>
        obj is CultureStringletComparer other && other._options == _options && other._compareInfo.Equals(_compareInfo);

    public override int GetHashCode() => _compareInfo.GetHashCode() ^ (int)_options;

#if NET9_0_OR_GREATER
    Stringlet IAlternateEqualityComparer<string, Stringlet>.Create(string alternate) => new(alternate);

    bool IAlternateEqualityComparer<string, Stringlet>.Equals(string alternate, Stringlet other) =>
        !other.IsNull && alternate is not null && _compareInfo.Compare(alternate.AsSpan(), other.AsSpan(), _options) == 0;

    int IAlternateEqualityComparer<string, Stringlet>.GetHashCode(string alternate)
    {
        ArgumentNullException.ThrowIfNull(alternate);
        return _compareInfo.GetHashCode(alternate.AsSpan(), _options);
    }

    Stringlet IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.Create(ReadOnlySpan<char> alternate) => new(alternate);

    bool IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.Equals(ReadOnlySpan<char> alternate, Stringlet other) =>
        !other.IsNull && _compareInfo.Compare(alternate, other.AsSpan(), _options) == 0;

    int IAlternateEqualityComparer<ReadOnlySpan<char>, Stringlet>.GetHashCode(ReadOnlySpan<char> alternate) =>
        _compareInfo.GetHashCode(alternate, _options);
#endif
}
