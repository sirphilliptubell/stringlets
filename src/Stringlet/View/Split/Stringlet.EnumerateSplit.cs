using System;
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
    // Building the enumerable in the caller saves .NET Framework about 17 ns of copying it. .NET 8 and 10 gain nothing.
#if NETCOREAPP3_0_OR_GREATER
    private const MethodImplOptions InlineOnFramework = 0;
#else
    private const MethodImplOptions InlineOnFramework = MethodImplOptions.AggressiveInlining;
#endif

    /// <summary>Lazily splits at each <paramref name="separator"/> without allocating. Produces the same pieces as <see cref="Split(char, StringSplitOptions)"/>.</summary>
    /// <example>
    /// <code>
    /// Stringlet csv = "a,b,,c";
    /// Console.WriteLine(string.Join("|", csv.EnumerateSplit(','))); // a|b||c
    /// </code>
    /// </example>
    [MethodImpl(InlineOnFramework)]
    public SplitEnumerable EnumerateSplit(char separator, StringSplitOptions options = StringSplitOptions.None) =>
        EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each <paramref name="separator"/> into at most <paramref name="count"/> pieces without allocating.</summary>
    [MethodImpl(InlineOnFramework)]
    public SplitEnumerable EnumerateSplit(char separator, int count, StringSplitOptions options = StringSplitOptions.None)
    {
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.Char, separator, null, default, count, options);
    }

    /// <summary>Lazily splits at each of the <paramref name="separator"/> characters (white-space when null or empty) without allocating.</summary>
    [MethodImpl(InlineOnFramework)]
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
            return new SplitEnumerable(this, SplitMode.WhiteSpace, default, null, default, count, options);
        }
        if (separator.Length == 1) return new SplitEnumerable(this, SplitMode.Char, separator[0], null, default, count, options);
        return new SplitEnumerable(this, SplitMode.AnyChar, default, separator, default, count, options);
    }

    /// <summary>Lazily splits at each occurrence of <paramref name="separator"/> without allocating. A null or empty separator yields the whole view.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    [MethodImpl(InlineOnFramework)]
    public SplitEnumerable EnumerateSplit(Stringlet separator, StringSplitOptions options = StringSplitOptions.None) =>
        EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of <paramref name="separator"/> into at most <paramref name="count"/> pieces without allocating.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    [MethodImpl(InlineOnFramework)]
    public SplitEnumerable EnumerateSplit(Stringlet separator, int count, StringSplitOptions options = StringSplitOptions.None)
    {
        ValidateSplit(count, options);
        // A null or empty separator never matches, so the whole view is the sole piece.
        return new SplitEnumerable(this, separator._length == 0 ? SplitMode.None : SplitMode.String, default, null, separator, count, options);
    }

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty) without allocating.</summary>
    public SplitEnumerable EnumerateSplit(Stringlet[]? separator, StringSplitOptions options) => EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(Stringlet[]? separator, int count, StringSplitOptions options)
    {
        if (separator is null || separator.Length == 0) return EnumerateSplit((char[]?)null, count, options);
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.AnyString, default, separator, default, count, options);
    }

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings (white-space when null or empty) without allocating.</summary>
    public SplitEnumerable EnumerateSplit(string?[]? separator, StringSplitOptions options) => EnumerateSplit(separator, int.MaxValue, options);

    /// <summary>Lazily splits at each occurrence of any of the <paramref name="separator"/> strings into at most <paramref name="count"/> pieces without allocating.</summary>
    public SplitEnumerable EnumerateSplit(string?[]? separator, int count, StringSplitOptions options)
    {
        if (separator is null || separator.Length == 0) return EnumerateSplit((char[]?)null, count, options);
        ValidateSplit(count, options);
        return new SplitEnumerable(this, SplitMode.AnyString, default, separator, default, count, options);
    }

    private static void ValidateSplit(int count, StringSplitOptions options)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if ((options & ~(StringSplitOptions.RemoveEmptyEntries | TrimEntriesOption)) != 0)
        {
            ThrowHelper.ThrowArgument("Value of flags is invalid.", nameof(options));
        }
    }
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
public readonly partial struct SplitEnumerable : IEnumerable<Stringlet>
{
    private readonly Stringlet _source;
    private readonly SplitMode _mode;
    private readonly char _char;
    private readonly object? _any;   // the char[], Stringlet[] or string[] of AnyChar and AnyString
    private readonly Stringlet _separator;
    private readonly int _count;
    private readonly StringSplitOptions _options;

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    internal SplitEnumerable(Stringlet source, SplitMode mode, char c, object? any, Stringlet separator, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _any = any;
        _separator = separator;
        _count = count;
        _options = options;
    }
#endif

    /// <summary>Returns the enumerator.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public SplitEnumerator GetEnumerator() => new(_source, _mode, _char, _any, _separator, _count, _options);

    /// <summary>The pieces as an array (what <c>Split</c> returns).</summary>
    internal Stringlet[] ToArray() =>
        SplitArray.TryBuild(_source, _mode, _char, _any as char[], _separator, _count, _options) ?? Stringlet.EnumerateToArray(this);

    IEnumerator<Stringlet> IEnumerable<Stringlet>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>Enumerates the pieces of a <see cref="Stringlet"/> split by separators, producing the same pieces as <see cref="Stringlet.Split(char, StringSplitOptions)"/> and its overloads.</summary>
public partial struct SplitEnumerator : IEnumerator<Stringlet>
{
    private readonly Stringlet _source;
    private readonly SplitMode _mode;
    private readonly char _char;
    private readonly object? _any;   // the char[], Stringlet[] or string[] of AnyChar and AnyString
    private readonly Stringlet _separator;
    private readonly int _count;
    private readonly bool _removeEmpty;
    private readonly bool _trim;
    private readonly bool _direct;   // Char mode (on .NET Framework others too), no trimming, no count limit: MoveNext's direct path applies

    private int _position;   // start of the next piece within _source
    private int _emitted;
    private int _state;      // 0 = not started, 1 = splitting, 2 = sole value pending, 3 = done
    // The current piece is numbers over the source: storing a view stores a reference, which costs a GC write barrier.
    private string? _pieceText; // the source's string from the first piece to the last, else null
    private int _pieceStart;
    private int _pieceLength;
#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    private int _scan;       // direct path: where NextCharSeparator's next IndexOf starts (past the cached block)
#endif
#if NET8_0_OR_GREATER
    private int _maskBase;   // direct path: source index of bit 0 of _mask
    private uint _mask;      // direct path: separators found but not yet returned, one bit per char from _maskBase
#endif

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    // Inlined, so foreach builds the enumerator in place instead of in a temporary it then copies (.NET 8).
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal SplitEnumerator(Stringlet source, SplitMode mode, char c, object? any, Stringlet separator, int count, StringSplitOptions options)
    {
        _source = source;
        _mode = mode;
        _char = c;
        _any = any;
        _separator = separator;
        _count = count;
        _removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
        _trim = (options & Stringlet.TrimEntriesOption) != 0;
        _direct = mode == SplitMode.Char && !_trim && count == int.MaxValue;
        _position = 0;
        _emitted = 0;
        _state = 0;
        _pieceText = null;
        _pieceStart = 0;
        _pieceLength = 0;
        _scan = 0;
#if NET8_0_OR_GREATER
        _maskBase = 0;
        _mask = 0;
#endif
    }
#endif

    /// <summary>Gets the current piece.</summary>
    public readonly Stringlet Current => Stringlet.CreateUnchecked(_pieceText, _pieceStart, _pieceLength);

    readonly object IEnumerator.Current => Current;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool End()
    {
        _pieceText = null;
        _pieceStart = _pieceLength = 0;
        return false;
    }

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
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
                _pieceText = _source.OriginalString;
            }

            while (true)
            {
                int separator = NextCharSeparator();
                if (separator < 0)
                {
                    return EmitLast();
                }
                int length = separator - _position;
                int start = _position;
                _position = separator + 1;
                if (length != 0 || !_removeEmpty)
                {
                    _pieceStart = _source.Start + start;
                    _pieceLength = length;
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
                _pieceText = _source.OriginalString;
                return NextPiece(first, firstLength);
            case 1:
                return NextPiece(NotSearched, 0);
            default:
                return End();
        }
    }
#endif

    private bool SoleValue(int count)
    {
        _state = 3;
        if (count != 0)
        {
            Stringlet candidate = _source;
            if (_trim) candidate = candidate.Trim();
            if (!_removeEmpty || candidate.Length != 0)
            {
                _pieceText = _source.OriginalString ?? string.Empty;
                _pieceStart = candidate.Start;
                _pieceLength = candidate.Length;
                return true;
            }
        }
        return End();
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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
                        int sep = FindOnFramework(_position, out int sepLength);
#else
                        int sep = FindSeparator(_position, out int sepLength);
#endif
                        if (sep < 0) break;
                        int entryStart = _source.Start + _position, entryLength = sep - _position;
                        if (_trim && entryLength != 0) entryLength = TrimPiece(_pieceText!, ref entryStart, entryLength);
                        if (entryLength != 0) break;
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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
                index = FindOnFramework(_position, out length);
#else
                index = FindSeparator(_position, out length);
#endif
            }
            if (index < 0)
            {
                return EmitLast();
            }

            int start = _source.Start + _position, pieceLength = index - _position;
            _position = index + length;
            if (_trim && pieceLength != 0) pieceLength = TrimPiece(_pieceText!, ref start, pieceLength);
            if (pieceLength != 0 || !_removeEmpty)
            {
                _emitted++;
                _pieceStart = start;
                _pieceLength = pieceLength;
                return true;
            }
        }
    }

    private bool EmitLast()
    {
        _state = 3;
        int start = _source.Start + _position, length = _source.Length - _position;
        if (_trim && length != 0) length = TrimPiece(_pieceText!, ref start, length);
        if (length == 0 && _removeEmpty) return End();
        _pieceStart = start;
        _pieceLength = length;
        return true;
    }

    /// <summary>The length without white-space at both ends, and in <paramref name="start"/> where that starts.</summary>
    private static int TrimPiece(string text, ref int start, int length)
    {
#if NET10_0_OR_GREATER
        Stringlet piece = Stringlet.CreateUnchecked(text, start, length).Trim(); // faster here than the loops below
        start = piece.Start;
        return piece.Length;
#else
        int first = start, last = first + length - 1;
        while (first <= last && char.IsWhiteSpace(text[first])) first++;
        while (last > first && char.IsWhiteSpace(text[last])) last--;
        start = first;
        return last - first + 1;
#endif
    }

#if !(STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    // Below this many characters left to search, a scalar scan beats IndexOf's setup. Swept one length at a time,
    // scalar against IndexOf on text without the separator (x64, AVX2).
#if NET10_0_OR_GREATER
    private const int ShortSeparatorScan = 8;   // at 7: 6.4 against 7.2 ns; at 8: 6.9 against 5.2 ns
#else
    private const int ShortSeparatorScan = 10;  // .NET 8: at 9, 6.9 against 7.2 ns; at 10, 7.4 against 7.2 ns
#endif

    /// <summary>
    /// The direct path's search: the index (within the source) of the next <c>_char</c> at or after <c>_scan</c>, or -1.
    /// </summary>
    /// <remarks>
    /// <c>IndexOf</c> jumps to the next separator, which is fast across long pieces. On net8.0+ one vector comparison at
    /// that point then caches every other separator in the following block as a bitmask, so short pieces (words, CSV
    /// fields) cost one <c>IndexOf</c> per block instead of one per piece, as in <see cref="SplitArray"/>.
    /// </remarks>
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
#endif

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
                idx = SearchHelpers.IndexOfAny(span, (char[]?)_any);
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
        Stringlet[]? views = _any as Stringlet[];
        string?[]? strings = _any as string?[];
        int count = views?.Length ?? strings!.Length;
        length = 0;
        for (int i = 0; i < span.Length; i++)
        {
            char c = span[i];
            for (int j = 0; j < count; j++)
            {
                ReadOnlySpan<char> sep = views is not null ? views[j].AsSpan() : strings![j].AsSpan();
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
