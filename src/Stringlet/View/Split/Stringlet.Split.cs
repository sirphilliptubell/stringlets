using System;
using System.Numerics;
using System.Buffers;
using System.Runtime.CompilerServices;
#if NETCOREAPP3_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

public readonly partial struct Stringlet
{
    // StringSplitOptions.TrimEntries does not exist in netstandard2.0's enum, but its value is honored on every target.
    internal const StringSplitOptions TrimEntriesOption = (StringSplitOptions)2;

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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (options == StringSplitOptions.None && _length != 0 && !DictionaryHashing.RuntimeHashes)
        {
            if (_length < CountedSplit) return SplitPinned(_value!, _start, _length, separator);
            if (Vector.IsHardwareAccelerated) return SplitCounted(_value!, _start, _length, separator, separator, separator);
        }
        if (options == StringSplitOptions.RemoveEmptyEntries) return SplitPinned(separator, int.MaxValue, options) ?? SplitLong(separator, int.MaxValue, options);
#endif
#if NETCOREAPP3_0_OR_GREATER
        ValidateSplit(int.MaxValue, options);
        return SplitArray.TryBuild(this, SplitMode.Char, separator, null, default, int.MaxValue, options)
            ?? EnumerateToArray(EnumerateSplit(separator, int.MaxValue, options));
#else
        return SplitLong(separator, int.MaxValue, options);
#endif
    }

#if !NETCOREAPP3_0_OR_GREATER
    // Out of line, so the overloads that split short text on the pinned string have no large locals: .NET Framework clears
    // them on every call, whichever branch runs.

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet[] SplitLong(char separator, int count, StringSplitOptions options)
    {
        ValidateSplit(count, options);
        return SplitArray.TryBuild(this, SplitMode.Char, separator, null, default, count, options)
            ?? EnumerateToArray(EnumerateSplit(separator, count, options));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet[] SplitLong(char[]? separator, int count, StringSplitOptions options) => ToArray(EnumerateSplit(separator, count, options));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet[] SplitLong(in Stringlet separator, StringSplitOptions options)
    {
#if STRINGLET_UNSAFE
        if (options == StringSplitOptions.RemoveEmptyEntries && _length != 0 && separator._length != 0 && _length < PinnedSplit && !DictionaryHashing.RuntimeHashes)
        {
            return SplitNonEmptyText(_value!, _start, _length, separator._value!, separator._start, separator._length);
        }
#endif
        return SplitToArray(separator, options);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private Stringlet[] SplitToArray(in Stringlet separator, StringSplitOptions options) => ToArray(EnumerateSplit(separator, int.MaxValue, options));
#endif

    /// <summary>Splits at each <paramref name="separator"/> into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char separator, int count, StringSplitOptions options = StringSplitOptions.None)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return SplitPinned(separator, count, options) ?? SplitLong(separator, count, options);
#else
        return ToArray(EnumerateSplit(separator, count, options));
#endif
    }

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
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (separator is { Length: 1 or 2 or 3 } && _length != 0 && !DictionaryHashing.RuntimeHashes)
        {
            char a = separator[0], b = separator[separator.Length >> 1], c = separator[separator.Length - 1];
            if (_length >= CountedSplitAny && Vector.IsHardwareAccelerated) return SplitCounted(_value!, _start, _length, a, b, c);
            if (_length < PinnedSplit) return SplitPinned(_value!, _start, _length, a, b, c);
        }
        if (separator is null || separator.Length == 0) return SplitPinned(separator, int.MaxValue, StringSplitOptions.None) ?? SplitLong(separator, int.MaxValue, StringSplitOptions.None);
#endif
#if NETCOREAPP3_0_OR_GREATER
        return ToArray(EnumerateSplit(separator, int.MaxValue, StringSplitOptions.None));
#else
        return SplitLong(separator, int.MaxValue, StringSplitOptions.None);
#endif
    }

    /// <summary>Splits at each of the <paramref name="separator"/> characters (white-space when empty).</summary>
    public Stringlet[] Split(params ReadOnlySpan<char> separator)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return SplitAnyChar(separator.Length == 0 ? null : separator.ToArray());
#else
        return ToArray(EnumerateSplit(separator.Length == 0 ? null : separator.ToArray(), int.MaxValue, StringSplitOptions.None));
#endif
    }

    /// <summary>Splits at each of the <paramref name="separator"/> characters into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char[]? separator, int count)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return SplitPinned(separator, count, StringSplitOptions.None) ?? SplitLong(separator, count, StringSplitOptions.None);
#else
        return ToArray(EnumerateSplit(separator, count, StringSplitOptions.None));
#endif
    }

    /// <summary>Splits at each of the <paramref name="separator"/> characters.</summary>
    public Stringlet[] Split(char[]? separator, StringSplitOptions options)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (options == StringSplitOptions.None) return SplitAnyChar(separator);
        return SplitPinned(separator, int.MaxValue, options) ?? SplitLong(separator, int.MaxValue, options);
#else
        return ToArray(EnumerateSplit(separator, int.MaxValue, options));
#endif
    }

    /// <summary>Splits at each of the <paramref name="separator"/> characters into at most <paramref name="count"/> pieces.</summary>
    public Stringlet[] Split(char[]? separator, int count, StringSplitOptions options)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        return SplitPinned(separator, count, options) ?? SplitLong(separator, count, options);
#else
        return ToArray(EnumerateSplit(separator, count, options));
#endif
    }

    /// <summary>Splits at each occurrence of <paramref name="separator"/> (ordinal). A null or empty separator yields the whole view.</summary>
    // A string argument converts to both Stringlet and ReadOnlySpan<char> (C# 14); bind it as System.String would.
    [OverloadResolutionPriority(1)]
    public Stringlet[] Split(Stringlet separator, StringSplitOptions options = StringSplitOptions.None)
    {
#if NET8_0_OR_GREATER
        if (options == StringSplitOptions.None) return SplitString(separator);
#elif STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (options == StringSplitOptions.None && _length != 0 && separator._length != 0 && !DictionaryHashing.RuntimeHashes)
        {
            if (separator._length == 2 && _length >= CountedSplitAny && Vector.IsHardwareAccelerated && separator[0] != separator[1])
            {
                return SplitCountedPair(_value!, _start, _length, separator[0], separator[1]);
            }
            if (_length < PinnedSplitText) return SplitPinned(_value!, _start, _length, separator._value!, separator._start, separator._length);
        }
#endif
#if NETCOREAPP3_0_OR_GREATER
        return ToArray(EnumerateSplit(separator, int.MaxValue, options));
#else
        return SplitLong(separator, options);
#endif
    }

#if NET8_0_OR_GREATER
    // Below this length, Split(Stringlet) first checks whether the separator occurs at all: text without it is
    // returned as one piece without building the enumerable and running the array builder.
    private const int StringNoSeparatorCheck = 16;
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
    public Stringlet[] Split(string?[]? separator, StringSplitOptions options)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (options == StringSplitOptions.None && separator is { Length: > 0 } && _length != 0 && !DictionaryHashing.RuntimeHashes)
        {
            return SplitPinned(_value!, _start, _length, separator);
        }
#elif NET8_0_OR_GREATER
        if (options == StringSplitOptions.None && separator is { Length: > 0 } && _length != 0) return SplitStrings(separator);
#endif
        return ToArray(EnumerateSplit(separator, int.MaxValue, options));
    }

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

#if NETCOREAPP3_0_OR_GREATER
    /// <summary>Splits this view at each occurrence of <paramref name="separator"/>; the pieces share this view's source.</summary>
    public Stringlet[] Split(Rune separator, StringSplitOptions options = StringSplitOptions.None) => Split(separator, int.MaxValue, options);

    /// <summary>Splits this view into at most <paramref name="count"/> pieces at each occurrence of <paramref name="separator"/>.</summary>
    public Stringlet[] Split(Rune separator, int count, StringSplitOptions options = StringSplitOptions.None) =>
        separator.IsBmp
            ? Split((char)separator.Value, count, options)
            : Split(new Stringlet(separator.ToString()), count, options);
#endif
}
