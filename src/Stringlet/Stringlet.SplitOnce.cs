using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

// Split-once, Before/After and affix-removal helpers (specs: split-once, affix-removal). These are additions beyond
// System.String, ordinal by default, and accept only Ordinal and OrdinalIgnoreCase. They search through the members in
// View/Search, so they allocate exactly when those do: never for ordinal work, and on netstandard2.0, for
// OrdinalIgnoreCase only when the text is not ASCII (see the header of Stringlet.IndexOf.cs).
public readonly partial struct Stringlet
{
    #region TrySplitFirst / TrySplitLast

    /// <summary>
    /// Splits this view at the first occurrence of <paramref name="separator"/> (ordinal): <paramref name="before"/> and
    /// <paramref name="after"/> are the views on either side of it. When it doesn't occur, returns <see langword="false"/>,
    /// with <paramref name="before"/> this view and <paramref name="after"/> the empty view at its end.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet line = "key=value=x";
    /// Console.WriteLine(line.TrySplitFirst('=', out Stringlet key, out Stringlet value)); // True
    /// Console.WriteLine(key); // key
    /// Console.WriteLine(value); // value=x
    /// </code>
    /// </example>
    public bool TrySplitFirst(char separator, out Stringlet before, out Stringlet after) =>
        SplitAt(IndexOf(separator), 1, out before, out after);

    /// <summary>
    /// Splits this view at the first occurrence of <paramref name="separator"/> (ordinal): <paramref name="before"/> and
    /// <paramref name="after"/> are the views on either side of it. When it doesn't occur, returns <see langword="false"/>,
    /// with <paramref name="before"/> this view and <paramref name="after"/> the empty view at its end. An empty separator
    /// matches at the start.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TrySplitFirst(Stringlet separator, out Stringlet before, out Stringlet after) =>
        TrySplitFirst(separator, StringComparison.Ordinal, out before, out after);

    /// <summary>
    /// Splits this view at the first occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/>, which must be <see cref="StringComparison.Ordinal"/> or
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>. See <see cref="TrySplitFirst(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TrySplitFirst(Stringlet separator, StringComparison comparisonType, out Stringlet before, out Stringlet after)
    {
        if (separator._value is null) ThrowHelper.ThrowArgumentNull(nameof(separator));
        CheckOrdinalComparison(comparisonType);
#if NET6_0_OR_GREATER
        int index = separator._length == 0 ? 0 : FindOrdinal(separator, comparisonType, last: false);
#else
        int index = comparisonType == StringComparison.Ordinal ? IndexOfOrdinalInRange(separator, 0, _length)
            : separator._length == 0 ? 0 : FindOrdinal(separator, comparisonType, last: false);
#endif
        return SplitAt(index, separator._length, out before, out after);
    }

    /// <summary>
    /// Splits this view at the last occurrence of <paramref name="separator"/> (ordinal). See
    /// <see cref="TrySplitFirst(char, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Stringlet file = "archive.tar.gz";
    /// Console.WriteLine(file.TrySplitLast('.', out Stringlet name, out Stringlet extension)); // True
    /// Console.WriteLine(name); // archive.tar
    /// Console.WriteLine(extension); // gz
    /// </code>
    /// </example>
    public bool TrySplitLast(char separator, out Stringlet before, out Stringlet after) =>
        SplitAt(LastIndexOf(separator), 1, out before, out after);

    /// <summary>
    /// Splits this view at the last occurrence of <paramref name="separator"/> (ordinal). See
    /// <see cref="TrySplitFirst(Stringlet, out Stringlet, out Stringlet)"/>. An empty separator matches at the end.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TrySplitLast(Stringlet separator, out Stringlet before, out Stringlet after) =>
        TrySplitLast(separator, StringComparison.Ordinal, out before, out after);

    /// <summary>
    /// Splits this view at the last occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/>, which must be <see cref="StringComparison.Ordinal"/> or
    /// <see cref="StringComparison.OrdinalIgnoreCase"/>. See <see cref="TrySplitLast(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TrySplitLast(Stringlet separator, StringComparison comparisonType, out Stringlet before, out Stringlet after)
    {
        if (separator._value is null) ThrowHelper.ThrowArgumentNull(nameof(separator));
        CheckOrdinalComparison(comparisonType);
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (comparisonType == StringComparison.Ordinal && _length < LastIndexOfScan && separator._length != 0 && !DictionaryHashing.RuntimeHashes)
        {
            return SplitAt(LastIndexOfShort(separator), separator._length, out before, out after);
        }
#endif
        int index = separator._length == 0 ? _length : FindOrdinal(separator, comparisonType, last: true);
        return SplitAt(index, separator._length, out before, out after);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool SplitAt(int index, int separatorLength, out Stringlet before, out Stringlet after)
    {
        if (index < 0)
        {
            before = this;
            after = SliceUnchecked(_length, 0);
            return false;
        }
        before = SliceUnchecked(0, index);
        after = SliceUnchecked(index + separatorLength);
        return true;
    }

    /// <summary>The index of a non-empty <paramref name="value"/> in this view, or -1.</summary>
#if NET10_0_OR_GREATER
    private int FindOrdinal(in Stringlet value, StringComparison comparisonType, bool last) // by reference: see FindBetween
#else
    private int FindOrdinal(Stringlet value, StringComparison comparisonType, bool last)
#endif
    {
        ReadOnlySpan<char> source = AsSpan();
        if (comparisonType == StringComparison.Ordinal)
            return last ? source.LastIndexOf(value.AsSpan()) : source.IndexOf(value.AsSpan());
#if NET6_0_OR_GREATER
        return last ? TextSearch.LastIndexOfIgnoreCase(source, value.AsSpan()) : source.IndexOf(value.AsSpan(), comparisonType);
#else
        return last ? LastIndexOf(value, comparisonType) : IndexOf(value, comparisonType);
#endif
    }

    #endregion

    #region Before / After / BeforeLast / AfterLast

    /// <summary>
    /// Returns the view before the first occurrence of <paramref name="separator"/>, or this view when it doesn't occur:
    /// the <c>before</c> result of <see cref="TrySplitFirst(char, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("key=value".AsStringlet().Before('=')); // key
    /// Console.WriteLine("no separator".AsStringlet().Before('=')); // no separator
    /// </code>
    /// </example>
    public Stringlet Before(char separator)
    {
        TrySplitFirst(separator, out Stringlet before, out _);
        return before;
    }

    /// <summary>
    /// Returns the view before the first occurrence of <paramref name="separator"/> (ordinal), or this view when it
    /// doesn't occur: the <c>before</c> result of <see cref="TrySplitFirst(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public Stringlet Before(Stringlet separator) => Before(separator, StringComparison.Ordinal);

    /// <summary>
    /// Returns the view before the first occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or this view when it doesn't occur.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet Before(Stringlet separator, StringComparison comparisonType)
    {
        TrySplitFirst(separator, comparisonType, out Stringlet before, out _);
        return before;
    }

    /// <summary>
    /// Returns the view after the first occurrence of <paramref name="separator"/>, or the empty view at the end of this
    /// view when it doesn't occur: the <c>after</c> result of <see cref="TrySplitFirst(char, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("key=value".AsStringlet().After('=')); // value
    /// Console.WriteLine("no separator".AsStringlet().After('=').Length); // 0
    /// </code>
    /// </example>
    public Stringlet After(char separator)
    {
        TrySplitFirst(separator, out _, out Stringlet after);
        return after;
    }

    /// <summary>
    /// Returns the view after the first occurrence of <paramref name="separator"/> (ordinal), or the empty view at the end
    /// of this view when it doesn't occur: the <c>after</c> result of
    /// <see cref="TrySplitFirst(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public Stringlet After(Stringlet separator) => After(separator, StringComparison.Ordinal);

    /// <summary>
    /// Returns the view after the first occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or the empty view at the end of this view when it
    /// doesn't occur.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet After(Stringlet separator, StringComparison comparisonType)
    {
        TrySplitFirst(separator, comparisonType, out _, out Stringlet after);
        return after;
    }

    /// <summary>
    /// Returns the view before the last occurrence of <paramref name="separator"/>, or this view when it doesn't occur:
    /// the <c>before</c> result of <see cref="TrySplitLast(char, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("docs/api/index.md".AsStringlet().BeforeLast('/')); // docs/api
    /// </code>
    /// </example>
    public Stringlet BeforeLast(char separator)
    {
        TrySplitLast(separator, out Stringlet before, out _);
        return before;
    }

    /// <summary>
    /// Returns the view before the last occurrence of <paramref name="separator"/> (ordinal), or this view when it doesn't
    /// occur: the <c>before</c> result of <see cref="TrySplitLast(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public Stringlet BeforeLast(Stringlet separator) => BeforeLast(separator, StringComparison.Ordinal);

    /// <summary>
    /// Returns the view before the last occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or this view when it doesn't occur.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet BeforeLast(Stringlet separator, StringComparison comparisonType)
    {
        TrySplitLast(separator, comparisonType, out Stringlet before, out _);
        return before;
    }

    /// <summary>
    /// Returns the view after the last occurrence of <paramref name="separator"/>, or the empty view at the end of this
    /// view when it doesn't occur: the <c>after</c> result of <see cref="TrySplitLast(char, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("docs/api/index.md".AsStringlet().AfterLast('/')); // index.md
    /// </code>
    /// </example>
    public Stringlet AfterLast(char separator)
    {
        TrySplitLast(separator, out _, out Stringlet after);
        return after;
    }

    /// <summary>
    /// Returns the view after the last occurrence of <paramref name="separator"/> (ordinal), or the empty view at the end
    /// of this view when it doesn't occur: the <c>after</c> result of
    /// <see cref="TrySplitLast(Stringlet, out Stringlet, out Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public Stringlet AfterLast(Stringlet separator) => AfterLast(separator, StringComparison.Ordinal);

    /// <summary>
    /// Returns the view after the last occurrence of <paramref name="separator"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or the empty view at the end of this view when it
    /// doesn't occur.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet AfterLast(Stringlet separator, StringComparison comparisonType)
    {
        TrySplitLast(separator, comparisonType, out _, out Stringlet after);
        return after;
    }

    #endregion

    #region TryBefore / TryAfter / TryBeforeLast / TryAfterLast

    /// <summary>
    /// Finds the view before the first <paramref name="separator"/> and returns whether it occurs. <paramref name="result"/>
    /// is always what <see cref="Before(char)"/> returns: this view when the separator doesn't occur.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("host:8080".AsStringlet().TryBefore(':', out Stringlet host)); // True
    /// Console.WriteLine(host); // host
    /// Console.WriteLine("localhost".AsStringlet().TryBefore(':', out host)); // False
    /// Console.WriteLine(host); // localhost
    /// </code>
    /// </example>
    public bool TryBefore(char separator, out Stringlet result) => TrySplitFirst(separator, out result, out _);

    /// <summary>
    /// Finds the view before the first <paramref name="separator"/> (ordinal) and returns whether it occurs.
    /// <paramref name="result"/> is always what <see cref="Before(Stringlet)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TryBefore(Stringlet separator, out Stringlet result) => TrySplitFirst(separator, out result, out _);

    /// <summary>
    /// Finds the view before the first <paramref name="separator"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and returns whether it occurs. <paramref name="result"/> is always what
    /// <see cref="Before(Stringlet, StringComparison)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryBefore(Stringlet separator, StringComparison comparisonType, out Stringlet result) =>
        TrySplitFirst(separator, comparisonType, out result, out _);

    /// <summary>
    /// Finds the view after the first <paramref name="separator"/> and returns whether it occurs. <paramref name="result"/>
    /// is always what <see cref="After(char)"/> returns: the empty view at its end when the separator doesn't occur.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("key=value".AsStringlet().TryAfter('=', out Stringlet value)); // True
    /// Console.WriteLine(value); // value
    /// Console.WriteLine("key".AsStringlet().TryAfter('=', out value)); // False
    /// Console.WriteLine(value.Length); // 0
    /// </code>
    /// </example>
    public bool TryAfter(char separator, out Stringlet result) => TrySplitFirst(separator, out _, out result);

    /// <summary>
    /// Finds the view after the first <paramref name="separator"/> (ordinal) and returns whether it occurs.
    /// <paramref name="result"/> is always what <see cref="After(Stringlet)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TryAfter(Stringlet separator, out Stringlet result) => TrySplitFirst(separator, out _, out result);

    /// <summary>
    /// Finds the view after the first <paramref name="separator"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and returns whether it occurs. <paramref name="result"/> is always what
    /// <see cref="After(Stringlet, StringComparison)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryAfter(Stringlet separator, StringComparison comparisonType, out Stringlet result) =>
        TrySplitFirst(separator, comparisonType, out _, out result);

    /// <summary>
    /// Finds the view before the last <paramref name="separator"/> and returns whether it occurs. <paramref name="result"/>
    /// is always what <see cref="BeforeLast(char)"/> returns: this view when the separator doesn't occur.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("archive.tar.gz".AsStringlet().TryBeforeLast('.', out Stringlet name)); // True
    /// Console.WriteLine(name); // archive.tar
    /// </code>
    /// </example>
    public bool TryBeforeLast(char separator, out Stringlet result) => TrySplitLast(separator, out result, out _);

    /// <summary>
    /// Finds the view before the last <paramref name="separator"/> (ordinal) and returns whether it occurs.
    /// <paramref name="result"/> is always what <see cref="BeforeLast(Stringlet)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TryBeforeLast(Stringlet separator, out Stringlet result) => TrySplitLast(separator, out result, out _);

    /// <summary>
    /// Finds the view before the last <paramref name="separator"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and returns whether it occurs. <paramref name="result"/> is always what
    /// <see cref="BeforeLast(Stringlet, StringComparison)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryBeforeLast(Stringlet separator, StringComparison comparisonType, out Stringlet result) =>
        TrySplitLast(separator, comparisonType, out result, out _);

    /// <summary>
    /// Finds the view after the last <paramref name="separator"/> and returns whether it occurs. <paramref name="result"/>
    /// is always what <see cref="AfterLast(char)"/> returns: the empty view at its end when the separator doesn't occur.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("archive.tar.gz".AsStringlet().TryAfterLast('.', out Stringlet extension)); // True
    /// Console.WriteLine(extension); // gz
    /// </code>
    /// </example>
    public bool TryAfterLast(char separator, out Stringlet result) => TrySplitLast(separator, out _, out result);

    /// <summary>
    /// Finds the view after the last <paramref name="separator"/> (ordinal) and returns whether it occurs.
    /// <paramref name="result"/> is always what <see cref="AfterLast(Stringlet)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    public bool TryAfterLast(Stringlet separator, out Stringlet result) => TrySplitLast(separator, out _, out result);

    /// <summary>
    /// Finds the view after the last <paramref name="separator"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and returns whether it occurs. <paramref name="result"/> is always what
    /// <see cref="AfterLast(Stringlet, StringComparison)"/> returns.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="separator"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryAfterLast(Stringlet separator, StringComparison comparisonType, out Stringlet result) =>
        TrySplitLast(separator, comparisonType, out _, out result);

    #endregion

    #region RemovePrefix / RemoveSuffix

    /// <summary>Returns this view without its first character when that is <paramref name="prefix"/>; otherwise this view.</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("Bearer abc123".AsStringlet().RemovePrefix("Bearer ")); // abc123
    /// Console.WriteLine("abc123".AsStringlet().RemovePrefix("Bearer ")); // abc123
    /// </code>
    /// </example>
    public Stringlet RemovePrefix(char prefix) => _length != 0 && _value![_start] == prefix ? SliceUnchecked(1) : this;

    /// <summary>
    /// Returns this view without <paramref name="prefix"/> when it starts with it (ordinal); otherwise this view. Only one
    /// occurrence is removed.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is the null state.</exception>
    public Stringlet RemovePrefix(Stringlet prefix)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: compared here, because passing the views on costs more there than comparing them.
        if (!DictionaryHashing.RuntimeHashes && prefix._value is not null)
        {
            return prefix._length <= _length && RangeEquals(0, prefix) ? SliceUnchecked(prefix._length) : this;
        }
#endif
        return RemovePrefix(prefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns this view without <paramref name="prefix"/> when it starts with it, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase); otherwise this view.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet RemovePrefix(Stringlet prefix, StringComparison comparisonType)
    {
        TryRemovePrefix(prefix, comparisonType, out Stringlet rest);
        return rest;
    }

    /// <summary>Returns this view without its last character when that is <paramref name="suffix"/>; otherwise this view.</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("report.txt".AsStringlet().RemoveSuffix(".txt")); // report
    /// </code>
    /// </example>
    public Stringlet RemoveSuffix(char suffix) =>
        _length != 0 && _value![_start + _length - 1] == suffix ? SliceUnchecked(0, _length - 1) : this;

    /// <summary>
    /// Returns this view without <paramref name="suffix"/> when it ends with it (ordinal); otherwise this view. Only one
    /// occurrence is removed.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="suffix"/> is the null state.</exception>
    public Stringlet RemoveSuffix(Stringlet suffix)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: compared here, because passing the views on costs more there than comparing them.
        if (!DictionaryHashing.RuntimeHashes && suffix._value is not null)
        {
            return suffix._length <= _length && RangeEquals(_length - suffix._length, suffix) ? SliceUnchecked(0, _length - suffix._length) : this;
        }
#endif
        return RemoveSuffix(suffix, StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns this view without <paramref name="suffix"/> when it ends with it, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase); otherwise this view.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="suffix"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public Stringlet RemoveSuffix(Stringlet suffix, StringComparison comparisonType)
    {
        TryRemoveSuffix(suffix, comparisonType, out Stringlet rest);
        return rest;
    }

    /// <summary>
    /// Returns whether this view starts with <paramref name="prefix"/>, and sets <paramref name="rest"/> to the view without
    /// it, or to this view when it doesn't.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("v1.2".AsStringlet().TryRemovePrefix('v', out Stringlet version)); // True
    /// Console.WriteLine(version); // 1.2
    /// </code>
    /// </example>
    public bool TryRemovePrefix(char prefix, out Stringlet rest)
    {
        rest = RemovePrefix(prefix);
        return rest._length != _length;
    }

    /// <summary>
    /// Returns whether this view starts with <paramref name="prefix"/> (ordinal), and sets <paramref name="rest"/> to the
    /// view without it, or to this view when it doesn't. An empty prefix is always present.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is the null state.</exception>
    public bool TryRemovePrefix(Stringlet prefix, out Stringlet rest) => TryRemovePrefix(prefix, StringComparison.Ordinal, out rest);

    /// <summary>
    /// Returns whether this view starts with <paramref name="prefix"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and sets <paramref name="rest"/> to the view without it, or to this view when it
    /// doesn't.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="prefix"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryRemovePrefix(Stringlet prefix, StringComparison comparisonType, out Stringlet rest)
    {
        if (prefix._value is null) ThrowHelper.ThrowArgumentNull(nameof(prefix));
        CheckOrdinalComparison(comparisonType);
#if NET6_0_OR_GREATER
        bool present = comparisonType == StringComparison.Ordinal
            ? AsSpan().StartsWith(prefix.AsSpan())
            : AsSpan().StartsWith(prefix.AsSpan(), StringComparison.OrdinalIgnoreCase);
#else
        // StartsWith reads the strings directly on .NET Framework (change perf-parity-round-1).
        bool present = StartsWith(prefix, comparisonType);
#endif
        rest = present ? SliceUnchecked(prefix._length) : this;
        return present;
    }

    /// <summary>
    /// Returns whether this view ends with <paramref name="suffix"/>, and sets <paramref name="rest"/> to the view without
    /// it, or to this view when it doesn't.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("10px".AsStringlet().TryRemoveSuffix("px", out Stringlet number)); // True
    /// Console.WriteLine(number); // 10
    /// </code>
    /// </example>
    public bool TryRemoveSuffix(char suffix, out Stringlet rest)
    {
        rest = RemoveSuffix(suffix);
        return rest._length != _length;
    }

    /// <summary>
    /// Returns whether this view ends with <paramref name="suffix"/> (ordinal), and sets <paramref name="rest"/> to the view
    /// without it, or to this view when it doesn't. An empty suffix is always present.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="suffix"/> is the null state.</exception>
    public bool TryRemoveSuffix(Stringlet suffix, out Stringlet rest) => TryRemoveSuffix(suffix, StringComparison.Ordinal, out rest);

    /// <summary>
    /// Returns whether this view ends with <paramref name="suffix"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase), and sets <paramref name="rest"/> to the view without it, or to this view when it
    /// doesn't.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="suffix"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public bool TryRemoveSuffix(Stringlet suffix, StringComparison comparisonType, out Stringlet rest)
    {
        if (suffix._value is null) ThrowHelper.ThrowArgumentNull(nameof(suffix));
        CheckOrdinalComparison(comparisonType);
#if NET6_0_OR_GREATER
        bool present = comparisonType == StringComparison.Ordinal
            ? AsSpan().EndsWith(suffix.AsSpan())
            : AsSpan().EndsWith(suffix.AsSpan(), StringComparison.OrdinalIgnoreCase);
#else
        // EndsWith reads the strings directly on .NET Framework (change perf-parity-round-1).
        bool present = EndsWith(suffix, comparisonType);
#endif
        rest = present ? SliceUnchecked(0, _length - suffix._length) : this;
        return present;
    }

    #endregion

    internal static void CheckOrdinalComparison(StringComparison comparisonType)
    {
        if (comparisonType is not (StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase))
            ThrowHelper.ThrowArgument("Only StringComparison.Ordinal and StringComparison.OrdinalIgnoreCase are supported.", nameof(comparisonType));
    }
}
