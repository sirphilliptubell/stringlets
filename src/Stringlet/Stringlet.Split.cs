using System;
using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
#endif

namespace Stringlets;

public readonly partial struct Stringlet
{
    // StringSplitOptions.TrimEntries does not exist in netstandard2.0's enum, but its value is honored on every target.
    internal const StringSplitOptions TrimEntriesOption = (StringSplitOptions)2;

    #region Split

    /// <summary>Splits at each <paramref name="separator"/>. Pieces are zero-copy views over the original string.</summary>
    public Stringlet[] Split(char separator, StringSplitOptions options = StringSplitOptions.None)
    {
        // Straight to the array builder, without building and copying the lazy enumerable (change perf-parity-round-1).
#if NET8_0_OR_GREATER
        if (options == StringSplitOptions.None)
        {
            Stringlet self = this; // one copy: the searched text and the returned piece are the same view, even if torn
            if (self._length != 0 && self._length < CharNoSeparatorCheck && self.AsSpan().IndexOf(separator) < 0) return [self];
        }
#endif
        ValidateSplit(int.MaxValue, options);
        return SplitArray.TryBuild(this, SplitMode.Char, separator, null, default, int.MaxValue, options)
            ?? EnumerateToArray(EnumerateSplit(separator, int.MaxValue, options));
    }

    /// <summary>Splits at each <paramref name="separator"/> into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        ToArray(EnumerateSplit(separator, count, options));

    /// <summary>Splits at each of the <paramref name="separator"/> characters (white-space when null or empty).</summary>
    public Stringlet[] Split(params char[]? separator) => SplitAnyChar(separator);

#if NET8_0_OR_GREATER
    // Below this length, Split(char) first checks whether the separator occurs at all: text without it is returned as
    // one piece without running the array builder.
    private const int CharNoSeparatorCheck = 16;

    // Below this length, Split(char[]) with two or three separators first checks whether any occurs at all: text that
    // has none is returned as one piece without building the enumerable and running the array builder. 16 is where the
    // array builder's own vectorized pass starts; at or above it the check would only repeat that pass.
    private const int AnyCharNoSeparatorCheck = 16;
#endif

    private Stringlet[] SplitAnyChar(char[]? separator)
    {
#if NET8_0_OR_GREATER
        Stringlet self = this; // one copy: the searched text and the returned piece are the same view, even if torn
        if (separator is { Length: 2 or 3 } && self._length != 0 && self._length < AnyCharNoSeparatorCheck)
        {
            ReadOnlySpan<char> text = self.AsSpan();
            int found = separator.Length == 2
                ? text.IndexOfAny(separator[0], separator[1])
                : text.IndexOfAny(separator[0], separator[1], separator[2]);
            if (found < 0) return [self];
        }
#endif
        return ToArray(EnumerateSplit(separator, int.MaxValue, StringSplitOptions.None));
    }

    /// <summary>Splits at each of the <paramref name="separator"/> characters (white-space when empty).</summary>
    public Stringlet[] Split(params ReadOnlySpan<char> separator) =>
        ToArray(EnumerateSplit(separator.Length == 0 ? null : separator.ToArray(), int.MaxValue, StringSplitOptions.None));

    /// <summary>Splits at each of the <paramref name="separator"/> characters into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char[]? separator, int count) => ToArray(EnumerateSplit(separator, count, StringSplitOptions.None));

    /// <summary>Splits at each of the <paramref name="separator"/> characters.</summary>
    public Stringlet[] Split(char[]? separator, StringSplitOptions options) => ToArray(EnumerateSplit(separator, int.MaxValue, options));

    /// <summary>Splits at each of the <paramref name="separator"/> characters into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char[]? separator, int count, StringSplitOptions options) => ToArray(EnumerateSplit(separator, count, options));

    /// <summary>Splits at each occurrence of <paramref name="separator"/> (ordinal). A null or empty separator yields the whole view.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public Stringlet[] Split(Stringlet separator, StringSplitOptions options = StringSplitOptions.None)
    {
#if NET8_0_OR_GREATER
        if (options == StringSplitOptions.None) return SplitString(separator);
#endif
        return ToArray(EnumerateSplit(separator, int.MaxValue, options));
    }

#if NET8_0_OR_GREATER
    // Below this length, Split(Stringlet) first checks whether the separator occurs at all: text without it is
    // returned as one piece without building the enumerable and running the array builder.
    private const int StringNoSeparatorCheck = 16;

    private Stringlet[] SplitString(Stringlet separator)
    {
        Stringlet self = this; // one copy: the searched text and the returned piece are the same view, even if torn
        if (self._length != 0 && self._length < StringNoSeparatorCheck && separator._length != 0
            && self.AsSpan().IndexOf(separator.AsSpan()) < 0)
        {
            return [self];
        }
        return ToArray(EnumerateSplit(separator, int.MaxValue, StringSplitOptions.None));
    }
#endif

    /// <summary>Splits at each occurrence of <paramref name="separator"/> into at most <paramref name="count"/> pieces.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public Stringlet[] Split(Stringlet separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        ToArray(EnumerateSplit(separator, count, options));

    /// <summary>Splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty).</summary>
    public Stringlet[] Split(Stringlet[]? separator, StringSplitOptions options) => ToArray(EnumerateSplit(separator, int.MaxValue, options));

    /// <summary>Splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(Stringlet[]? separator, int count, StringSplitOptions options) => ToArray(EnumerateSplit(separator, count, options));

    /// <summary>Splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty).</summary>
    public Stringlet[] Split(string?[]? separator, StringSplitOptions options) => ToArray(EnumerateSplit(separator, int.MaxValue, options));

    /// <summary>Splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(string?[]? separator, int count, StringSplitOptions options) => ToArray(EnumerateSplit(separator, count, options));

    private static Stringlet[] ToArray(SplitEnumerable pieces) => pieces.ToArray();

    /// <summary>General path for <see cref="SplitEnumerable.ToArray"/> (cases <see cref="SplitArray"/> does not handle).</summary>
    internal static Stringlet[] EnumerateToArray(SplitEnumerable pieces)
    {
        SplitEnumerator e = pieces.GetEnumerator();
        if (!e.MoveNext()) return Array.Empty<Stringlet>();
        Stringlet first = e.Current;
        if (!e.MoveNext()) return new[] { first };

        Stringlet[] buffer = ArrayPool<Stringlet>.Shared.Rent(16);
        try
        {
            buffer[0] = first;
            buffer[1] = e.Current;
            int n = 2;
            while (e.MoveNext())
            {
                if (n == buffer.Length)
                {
                    Stringlet[] bigger = ArrayPool<Stringlet>.Shared.Rent(buffer.Length * 2);
                    Array.Copy(buffer, bigger, n);
                    ArrayPool<Stringlet>.Shared.Return(buffer, clearArray: true);
                    buffer = bigger;
                }
                buffer[n++] = e.Current;
            }
            Stringlet[] result = new Stringlet[n];
            Array.Copy(buffer, result, n);
            return result;
        }
        finally
        {
            ArrayPool<Stringlet>.Shared.Return(buffer, clearArray: true);
        }
    }

    #endregion

    #region EnumerateSplit

    /// <summary>Lazily splits at each <paramref name="separator"/> without allocating. Produces the same pieces as <see cref="Split(char, StringSplitOptions)"/>.</summary>
    /// <example>
    /// <code>
    /// Stringlet csv = "a,b,,c";
    /// Console.WriteLine(string.Join("|", csv.EnumerateSplit(','))); // a|b||c
    /// </code>
    /// </example>
    public SplitEnumerable EnumerateSplit(char separator, StringSplitOptions options = StringSplitOptions.None) =>
        EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each <paramref name="separator"/> into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(char separator, int count, StringSplitOptions options = StringSplitOptions.None)
    {
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.Char, separator, null, default, null, null, count, options);
    }

    /// <summary>Lazily splits at each of the <paramref name="separator"/> characters (white-space when null or empty) without allocating.</summary>
    public SplitEnumerable EnumerateSplit(char[]? separator, StringSplitOptions options = StringSplitOptions.None) =>
        EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each of the <paramref name="separator"/> characters into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(char[]? separator, int count, StringSplitOptions options)
    {
        ValidateSplit(count, options);
        if (separator is null || separator.Length == 0)
        {
            // Compat quirk of string.Split: with white-space separators and more pieces allowed than characters, TrimEntries is ignored.
            if (count > _length) options &= ~TrimEntriesOption;
            return new SplitEnumerable(this, SplitMode.WhiteSpace, default, null, default, null, null, count, options);
        }
        if (separator.Length == 1) return new SplitEnumerable(this, SplitMode.Char, separator[0], null, default, null, null, count, options);
        return new SplitEnumerable(this, SplitMode.AnyChar, default, separator, default, null, null, count, options);
    }

    /// <summary>Lazily splits at each occurrence of <paramref name="separator"/> without allocating. A null or empty separator yields the whole view.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public SplitEnumerable EnumerateSplit(Stringlet separator, StringSplitOptions options = StringSplitOptions.None) =>
        EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of <paramref name="separator"/> into at most <paramref name="count"/> pieces without allocating.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public SplitEnumerable EnumerateSplit(Stringlet separator, int count, StringSplitOptions options = StringSplitOptions.None)
    {
        ValidateSplit(count, options);
        // A null or empty separator never matches, so the whole view is the sole piece.
        return new SplitEnumerable(this, separator._length == 0 ? SplitMode.None : SplitMode.String, default, null, separator, null, null, count, options);
    }

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty) without allocating.</summary>
    public SplitEnumerable EnumerateSplit(Stringlet[]? separator, StringSplitOptions options) => EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(Stringlet[]? separator, int count, StringSplitOptions options)
    {
        if (separator is null || separator.Length == 0) return EnumerateSplit((char[]?)null, count, options);
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.AnyString, default, null, default, separator, null, count, options);
    }

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty) without allocating.</summary>
    public SplitEnumerable EnumerateSplit(string?[]? separator, StringSplitOptions options) => EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(string?[]? separator, int count, StringSplitOptions options)
    {
        if (separator is null || separator.Length == 0) return EnumerateSplit((char[]?)null, count, options);
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.AnyString, default, null, default, null, separator, count, options);
    }

    private static void ValidateSplit(int count, StringSplitOptions options)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if ((options & ~(StringSplitOptions.RemoveEmptyEntries | TrimEntriesOption)) != 0)
        {
            ThrowHelper.ThrowArgument("Value of flags is invalid.", nameof(options));
        }
    }

    #endregion

    #region EnumerateLines

    /// <summary>
    /// Lazily enumerates the lines of this view without allocating. Lines end at CR, LF, CRLF, NEL, LS, PS or FF,
    /// matching <c>MemoryExtensions.EnumerateLines</c>; text after the last terminator (even if empty) is the final line.
    /// </summary>
    public LineEnumerable EnumerateLines() => new(this);

    #endregion
}

internal enum SplitMode : byte
{
    None,
    Char,
    AnyChar,
    WhiteSpace,
    String,
    AnyString,
}

/// <summary>A non-allocating sequence of the pieces of a <see cref="Stringlet"/> split by separators.</summary>
public readonly struct SplitEnumerable : IEnumerable<Stringlet>
{
    private readonly Stringlet _source;
    private readonly SplitMode _mode;
    private readonly char _char;
    private readonly char[]? _chars;
    private readonly Stringlet _separator;
    private readonly Stringlet[]? _separators;
    private readonly string?[]? _stringSeparators;
    private readonly int _count;
    private readonly StringSplitOptions _options;

    internal SplitEnumerable(Stringlet source, SplitMode mode, char c, char[]? chars, Stringlet separator, Stringlet[]? separators, string?[]? stringSeparators, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _chars = chars;
        _separator = separator;
        _separators = separators;
        _stringSeparators = stringSeparators;
        _count = count;
        _options = options;
    }

    /// <summary>Returns the enumerator.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SplitEnumerator GetEnumerator() => new(_source, _mode, _char, _chars, _separator, _separators, _stringSeparators, _count, _options);

    /// <summary>The pieces as an array (what <c>Split</c> returns).</summary>
    internal Stringlet[] ToArray() =>
        SplitArray.TryBuild(_source, _mode, _char, _chars, _separator, _count, _options) ?? Stringlet.EnumerateToArray(this);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the pieces of a <see cref="Stringlet"/> split by separators, producing the same pieces as <see cref="Stringlet.Split(char, StringSplitOptions)"/> and its overloads.</summary>
public struct SplitEnumerator : IEnumerator<Stringlet>
{
    private readonly Stringlet _source;
    private readonly SplitMode _mode;
    private readonly char _char;
    private readonly char[]? _chars;
    private readonly Stringlet _separator;
    private readonly Stringlet[]? _separators;
    private readonly string?[]? _stringSeparators;
    private readonly int _count;
    private readonly bool _removeEmpty;
    private readonly bool _trim;
    private readonly bool _direct;   // Char mode, no trimming, no count limit: MoveNext's direct path applies

    private int _position;   // start of the next piece within _source
    private int _emitted;
    private int _state;      // 0 = not started, 1 = splitting, 2 = sole value pending, 3 = done
    private Stringlet _current;
    private int _scan;       // direct path: where NextCharSeparator's next IndexOf starts (past the cached block)
#if NET8_0_OR_GREATER
    private int _maskBase;   // direct path: source index of bit 0 of _mask
    private uint _mask;      // direct path: separators found but not yet returned, one bit per char from _maskBase
#endif

    // Inlined, so foreach builds the enumerator in place instead of in a temporary it then copies (.NET 8).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SplitEnumerator(Stringlet source, SplitMode mode, char c, char[]? chars, Stringlet separator, Stringlet[]? separators, string?[]? stringSeparators, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _chars = chars;
        _separator = separator;
        _separators = separators;
        _stringSeparators = stringSeparators;
        _count = count;
        _removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
        _trim = (options & Stringlet.TrimEntriesOption) != 0;
        _direct = mode == SplitMode.Char && !_trim && count == int.MaxValue;
        _position = 0;
        _emitted = 0;
        _state = 0;
        _current = default;
        _scan = 0;
#if NET8_0_OR_GREATER
        _maskBase = 0;
        _mask = 0;
#endif
    }

    /// <summary>Gets the current piece.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next piece.</summary>
    public bool MoveNext()
    {
        if (_direct && _state <= 1)
        {
            // Same pieces as the general path for a single char separator without trimming or a count limit (the
            // count can never be reached), minus its machinery. On the first call only an empty source needs the
            // general single-value rules; a source without a separator comes out of EmitLast as the whole source.
            if (_state == 0)
            {
                if (_source.Length == 0) return SoleValue(_count);
                _state = 1;
            }

            while (true)
            {
                int separator = NextCharSeparator();
                if (separator < 0)
                {
                    return EmitLast();
                }
                int length = separator - _position;
                Stringlet piece = _source.SliceUnchecked(_position, length);
                _position = separator + 1;
                if (length != 0 || !_removeEmpty)
                {
                    _current = piece;
                    return true;
                }
            }
        }

        switch (_state)
        {
            case 0:
                if (_count <= 1 || _source.Length == 0 || _mode == SplitMode.None)
                {
                    return SoleValue(_count);
                }
                int first = FindSeparator(0, out int firstLength);
                if (first < 0)
                {
                    return SoleValue(1);
                }
                _state = 1;
                return NextPiece(first, firstLength);
            case 1:
                return NextPiece(NotSearched, 0);
            default:
                _current = default;
                return false;
        }
    }

    private bool SoleValue(int count)
    {
        _state = 3;
        if (count != 0)
        {
            Stringlet candidate = _source.IsNull ? Stringlet.Empty : _source;
            if (_trim) candidate = candidate.Trim();
            if (!_removeEmpty || candidate.Length != 0)
            {
                _current = candidate;
                return true;
            }
        }
        _current = default;
        return false;
    }

    private const int NotSearched = -2;

    /// <param name="knownIndex">The next separator's index when the caller already found it, else <see cref="NotSearched"/>.</param>
    /// <param name="knownLength">That separator's length.</param>
    private bool NextPiece(int knownIndex, int knownLength)
    {
        while (true)
        {
            if (_emitted == _count - 1)
            {
                // Last allowed piece: the rest of the source, after skipping leading empty pieces when removing empties.
                if (_removeEmpty)
                {
                    while (true)
                    {
                        int sep = FindSeparator(_position, out int sepLength);
                        if (sep < 0) break;
                        Stringlet entry = _source.SliceUnchecked(_position, sep - _position);
                        if (_trim) entry = entry.Trim();
                        if (entry.Length != 0) break;
                        _position = sep + sepLength;
                    }
                }
                return EmitLast();
            }

            int index;
            int length;
            if (knownIndex != NotSearched)
            {
                index = knownIndex;
                length = knownLength;
                knownIndex = NotSearched;
            }
            else
            {
                index = FindSeparator(_position, out length);
            }
            if (index < 0)
            {
                return EmitLast();
            }

            Stringlet piece = _source.SliceUnchecked(_position, index - _position);
            _position = index + length;
            if (_trim) piece = piece.Trim();
            if (piece.Length != 0 || !_removeEmpty)
            {
                _emitted++;
                _current = piece;
                return true;
            }
        }
    }

    private bool EmitLast()
    {
        _state = 3;
        Stringlet piece = _source.SliceUnchecked(_position);
        if (_trim) piece = piece.Trim();
        if (piece.Length != 0 || !_removeEmpty)
        {
            _current = piece;
            return true;
        }
        _current = default;
        return false;
    }

    /// <summary>
    /// The direct path's search: the index (within the source) of the next <c>_char</c> at or after <c>_scan</c>, or -1.
    /// </summary>
    /// <remarks>
    /// <c>IndexOf</c> jumps to the next separator, which is fast across long pieces. On net8.0+ one vector comparison at
    /// that point then caches every other separator in the following block as a bitmask, so short pieces (words, CSV
    /// fields) cost one <c>IndexOf</c> per block instead of one per piece, as in <see cref="SplitArray"/>.
    /// </remarks>
    // Below this many characters left to search, a scalar scan beats IndexOf's setup. Swept one length at a time,
    // scalar against IndexOf on text without the separator (x64, AVX2).
#if NET10_0_OR_GREATER
    private const int ShortSeparatorScan = 8;   // at 7: 6.4 against 7.2 ns; at 8: 6.9 against 5.2 ns
#else
    private const int ShortSeparatorScan = 10;  // .NET 8: at 9, 6.9 against 7.2 ns; at 10, 7.4 against 7.2 ns
#endif

    private int NextCharSeparator()
    {
#if NET8_0_OR_GREATER
        if (_mask != 0)
        {
            int cached = _maskBase + BitOperations.TrailingZeroCount(_mask);
            _mask &= _mask - 1;
            return cached;
        }
#endif
        ReadOnlySpan<char> span = _source.AsSpan();
        ReadOnlySpan<char> rest = span.Slice(_scan);
        int relative;
        if (rest.Length < ShortSeparatorScan)
        {
            // Short remainder: a scalar scan beats setting up the vectorized search.
            relative = -1;
            for (int i = 0; i < rest.Length; i++)
            {
                if (rest[i] == _char) { relative = i; break; }
            }
        }
        else
        {
            relative = rest.IndexOf(_char);
        }
        if (relative < 0)
        {
            _scan = span.Length;
            return -1;
        }
        int found = _scan + relative;
#if NET8_0_OR_GREATER
        ref ushort first = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(span));
        if (Vector256.IsHardwareAccelerated && found <= span.Length - Vector256<ushort>.Count)
        {
            uint mask = Vector256.Equals(Vector256.LoadUnsafe(ref first, (nuint)found), Vector256.Create((ushort)_char)).ExtractMostSignificantBits();
            _mask = mask & (mask - 1);   // bit 0 is the separator just found
            _maskBase = found;
            _scan = found + Vector256<ushort>.Count;
            return found;
        }
        if (Vector128.IsHardwareAccelerated && found <= span.Length - Vector128<ushort>.Count)
        {
            uint mask = Vector128.Equals(Vector128.LoadUnsafe(ref first, (nuint)found), Vector128.Create((ushort)_char)).ExtractMostSignificantBits();
            _mask = mask & (mask - 1);
            _maskBase = found;
            _scan = found + Vector128<ushort>.Count;
            return found;
        }
#endif
        _scan = found + 1;
        return found;
    }

    /// <summary>Returns the index (within the source) of the next separator at or after <paramref name="from"/>, or -1.</summary>
    private readonly int FindSeparator(int from, out int length)
    {
        ReadOnlySpan<char> span = _source.AsSpan().Slice(from);
        int idx;
        length = 1;
        switch (_mode)
        {
            case SplitMode.Char:
                idx = span.IndexOf(_char);
                break;
            case SplitMode.AnyChar:
                idx = SearchHelpers.IndexOfAny(span, _chars);
                break;
            case SplitMode.WhiteSpace:
                idx = -1;
                for (int i = 0; i < span.Length; i++)
                {
                    if (char.IsWhiteSpace(span[i]))
                    {
                        idx = i;
                        break;
                    }
                }
                break;
            case SplitMode.String:
                idx = span.IndexOf(_separator.AsSpan());
                length = _separator.Length;
                break;
            case SplitMode.AnyString:
                idx = FindAnyString(span, out length);
                break;
            default:
                idx = -1;
                break;
        }
        return idx < 0 ? -1 : from + idx;
    }

    private readonly int FindAnyString(ReadOnlySpan<char> span, out int length)
    {
        int count = _separators?.Length ?? _stringSeparators!.Length;
        length = 0;
        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            for (int j = 0; j < count; j++)
            {
                ReadOnlySpan<char> sep = _separators is not null ? _separators[j].AsSpan() : _stringSeparators![j].AsSpan();
                if (sep.Length == 0) continue;
                if (c == sep[0] && sep.Length <= span.Length - i)
                {
                    if (sep.Length == 1 || span.Slice(i, sep.Length).SequenceEqual(sep))
                    {
                        length = sep.Length;
                        return i;
                    }
                }
            }
        }
        return -1;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}

/// <summary>A non-allocating sequence of the lines of a <see cref="Stringlet"/>.</summary>
public readonly struct LineEnumerable : IEnumerable<Stringlet>
{
    private readonly Stringlet _source;

    internal LineEnumerable(Stringlet source) => _source = source;

    /// <summary>Returns the enumerator.</summary>
    public LineEnumerator GetEnumerator() => new(_source);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the lines of a <see cref="Stringlet"/>.</summary>
public struct LineEnumerator : IEnumerator<Stringlet>
{
    private const string NewLineChars = "\r\n\f\u0085\u2028\u2029";
#if NET8_0_OR_GREATER
    // Six values: plain IndexOfAny falls back to a slow probabilistic search above five, so use a static SearchValues
    // (as MemoryExtensions.EnumerateLines does).
    private static readonly System.Buffers.SearchValues<char> s_newLineChars = System.Buffers.SearchValues.Create(NewLineChars);
#endif
#if !NET6_0_OR_GREATER
    private static readonly char[] s_newLineArray = NewLineChars.ToCharArray();
#endif

    private Stringlet _remaining;
    private Stringlet _current;
    private bool _active;

    internal LineEnumerator(Stringlet source)
    {
        _remaining = source;
        _current = default;
        _active = true;
    }

    /// <summary>Gets the current line, without its terminator.</summary>
    public readonly Stringlet Current => _current;

    readonly object IEnumerator.Current => _current;

    /// <summary>Advances to the next line.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool MoveNext()
    {
        if (!_active)
        {
            _current = default;
            return false;
        }

        ReadOnlySpan<char> remaining = _remaining.AsSpan();
#if NET8_0_OR_GREATER
        int idx = remaining.IndexOfAny(s_newLineChars);
#elif NET6_0_OR_GREATER
        int idx = remaining.IndexOfAny(NewLineChars.AsSpan());
#else
        int idx;
        if (!DictionaryHashing.RuntimeHashes)
        {
            // .NET Framework: string's own search over the remaining range (change perf-parity-round-1).
            idx = remaining.Length == 0 ? -1 : _remaining.OriginalString!.IndexOfAny(s_newLineArray, _remaining.Start, remaining.Length);
            if (idx >= 0) idx -= _remaining.Start;
        }
        else
        {
            idx = remaining.IndexOfAny(NewLineChars.AsSpan());
        }
#endif
        if ((uint)idx < (uint)remaining.Length)
        {
            int stride = 1;
            if (remaining[idx] == '\r' && (uint)(idx + 1) < (uint)remaining.Length && remaining[idx + 1] == '\n')
            {
                stride = 2;
            }
            _current = _remaining.SliceUnchecked(0, idx);
            _remaining = _remaining.SliceUnchecked(idx + stride);
        }
        else
        {
            _current = _remaining;
            _remaining = default;
            _active = false;
        }
        return true;
    }

    /// <summary>Not supported.</summary>
    public void Reset() => throw new NotSupportedException();

    /// <inheritdoc />
    public readonly void Dispose()
    {
    }
}
