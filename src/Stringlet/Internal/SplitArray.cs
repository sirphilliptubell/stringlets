using System;
using System.Buffers;
#if NET8_0_OR_GREATER
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
#endif

namespace Stringlets;

/// <summary>
/// The array-returning <c>Split</c> path. Like <c>string.Split</c>, it finds every separator in one pass, then allocates
/// the exact result array; this avoids per-piece enumerator overhead and a pooled growth buffer.
/// Produces exactly the pieces <see cref="SplitEnumerator"/> produces (the differential tests compare both with string).
/// </summary>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
// Stack buffers here are only read where they were written, so they needn't be zeroed first (ADR 0004). On the type,
// unlike elsewhere (see CLAUDE.md): every member is on the split path, and with it on TryBuild alone Split by a char
// at 32 characters was 3-5 ns slower.
[System.Runtime.CompilerServices.SkipLocalsInit]
#endif
internal static class SplitArray
{
    private const int StackPositions = 128;

    /// <summary>
    /// Returns the pieces, or null when the caller should use the general path: count &lt;= 1, an empty source, or
    /// several string separators.
    /// </summary>
    public static Stringlet[]? TryBuild(Stringlet source, SplitMode mode, char c, char[]? chars, Stringlet separator, int count, StringSplitOptions options)
    {
        if (count <= 1 || source.Length == 0) return null;

        int separatorLength = 1;
        switch (mode)
        {
            case SplitMode.Char:
            case SplitMode.AnyChar:
            case SplitMode.WhiteSpace:
                break;
            case SplitMode.String:
                separatorLength = separator.Length;
                break;
            default:
                return null;
        }

        ReadOnlySpan<char> span = source.AsSpan();
        // A source has at most one separator per character: size the stack buffer to it, so a short source does not
        // zero 512 bytes it never uses (change perf-parity-round-1).
        var positions = new PositionBuffer(stackalloc int[Math.Min(span.Length, StackPositions)]);
        try
        {
            switch (mode)
            {
                case SplitMode.Char:
                    CollectChar(span, c, ref positions);
                    break;
                case SplitMode.AnyChar:
                    CollectAnyChar(span, chars, ref positions);
                    break;
                case SplitMode.WhiteSpace:
                    CollectWhiteSpace(span, ref positions);
                    break;
                default:
                    CollectString(span, separator.AsSpan(), ref positions);
                    break;
            }

            if (positions.Count == 0) return Whole(source, options);
            return Build(source, positions.AsSpan(), separatorLength, count, options);
        }
        finally
        {
            positions.Dispose();
        }
    }

    /// <summary>
    /// The result when no separator occurs: the whole source as one piece, trimmed with TrimEntries and dropped when
    /// that leaves it empty under RemoveEmptyEntries, as the general path does, without enumerating the source a
    /// second time.
    /// </summary>
    private static Stringlet[] Whole(Stringlet source, StringSplitOptions options)
    {
        Stringlet only = (options & Stringlet.TrimEntriesOption) != 0 ? source.Trim() : source;
        if ((options & StringSplitOptions.RemoveEmptyEntries) != 0 && only.Length == 0) return Array.Empty<Stringlet>();
        return new[] { only };
    }

    private static Stringlet[] Build(Stringlet source, ReadOnlySpan<int> separators, int separatorLength, int count, StringSplitOptions options)
    {
        bool removeEmpty = (options & StringSplitOptions.RemoveEmptyEntries) != 0;
        bool trim = (options & Stringlet.TrimEntriesOption) != 0;
        int separatorCount = separators.Length;
        int position = 0;

        if (!removeEmpty && !trim && count > separatorCount)
        {
            // Common case: every separator splits, nothing is dropped.
            var all = new Stringlet[separatorCount + 1];
            for (int k = 0; k < separatorCount; k++)
            {
                all[k] = source.SliceUnchecked(position, separators[k] - position);
                position = separators[k] + separatorLength;
            }
            all[separatorCount] = source.SliceUnchecked(position);
            return all;
        }

        if (removeEmpty && !trim && count > separatorCount)
        {
            // RemoveEmptyEntries alone: a piece is dropped exactly when it has length 0. Count, then fill.
            int kept = separators[0] != 0 ? 1 : 0;
            for (int k = 1; k < separatorCount; k++)
            {
                if (separators[k] - separators[k - 1] != separatorLength) kept++;
            }
            int tail = separators[separatorCount - 1] + separatorLength;
            if (tail != source.Length) kept++;
            if (kept == 0) return Array.Empty<Stringlet>();

            var nonEmpty = new Stringlet[kept];
            int written = 0;
            for (int k = 0; k < separatorCount; k++)
            {
                int length = separators[k] - position;
                if (length != 0) nonEmpty[written++] = source.SliceUnchecked(position, length);
                position = separators[k] + separatorLength;
            }
            if (position != source.Length) nonEmpty[written] = source.SliceUnchecked(position);
            return nonEmpty;
        }

        int maxPieces = Math.Min(count, separatorCount + 1);
        if (!removeEmpty)
        {
            // Nothing is dropped, so the count is known: one pass, trimming each piece once.
            var pieces = new Stringlet[maxPieces];
            Emit(source, separators, separatorLength, count, removeEmpty: false, trim, pieces);
            return pieces;
        }

        if (!trim)
        {
            // Without trimming a piece is dropped exactly when its length is 0, so counting first is cheap.
            int n = Emit(source, separators, separatorLength, count, removeEmpty: true, trim: false, null);
            if (n == 0) return Array.Empty<Stringlet>();
            var exact = new Stringlet[n];
            Emit(source, separators, separatorLength, count, removeEmpty: true, trim: false, exact);
            return exact;
        }

        // Trim + remove empties: whether a piece survives depends on its trim. Trim once into the largest possible
        // array and shrink when something was dropped (as string.Split does).
        var trimmed = new Stringlet[maxPieces];
        int trimmedCount = Emit(source, separators, separatorLength, count, removeEmpty: true, trim: true, trimmed);
        if (trimmedCount == trimmed.Length) return trimmed;
        if (trimmedCount == 0) return Array.Empty<Stringlet>();
        Array.Resize(ref trimmed, trimmedCount);
        return trimmed;
    }

    /// <summary>
    /// Mirrors SplitEnumerator.NextPiece/EmitLast: at most <paramref name="count"/> pieces, the last holding the rest of
    /// the source. Writes into <paramref name="target"/> when given; returns the number of pieces either way.
    /// </summary>
    private static int Emit(Stringlet source, ReadOnlySpan<int> separators, int separatorLength, int count, bool removeEmpty, bool trim, Stringlet[]? target)
    {
        int separatorCount = separators.Length;
        int position = 0;
        int n = 0;
        int i = 0;
        for (; i < separatorCount && n < count - 1; i++)
        {
            int length = separators[i] - position;
            if (target is null && !trim)
            {
                // Counting without trimming: a piece is empty exactly when its length is 0.
                if (length != 0 || !removeEmpty) n++;
            }
            else
            {
                Stringlet piece = source.SliceUnchecked(position, length);
                if (trim) piece = piece.Trim();
                if (piece.Length != 0 || !removeEmpty)
                {
                    if (target is not null) target[n] = piece;
                    n++;
                }
            }
            position = separators[i] + separatorLength;
        }

        if (removeEmpty)
        {
            // Before the last allowed piece, skip leading empty pieces (no-op when every separator was consumed).
            for (; i < separatorCount; i++)
            {
                Stringlet entry = source.SliceUnchecked(position, separators[i] - position);
                if (trim) entry = entry.Trim();
                if (entry.Length != 0) break;
                position = separators[i] + separatorLength;
            }
        }

        Stringlet last = source.SliceUnchecked(position);
        if (trim) last = last.Trim();
        if (last.Length != 0 || !removeEmpty)
        {
            if (target is not null) target[n] = last;
            n++;
        }
        return n;
    }

#if NET8_0_OR_GREATER
    /// <summary>Adds the index of every <paramref name="a"/> or <paramref name="b"/> in <paramref name="span"/>, in one vectorized pass.</summary>
    internal static void CollectEitherChar(ReadOnlySpan<char> span, char a, char b, ref PositionBuffer positions)
    {
        int i = 0;
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(span));
        if (Vector256.IsHardwareAccelerated && span.Length >= Vector256<ushort>.Count)
        {
            Vector256<ushort> va = Vector256.Create((ushort)a), vb = Vector256.Create((ushort)b);
            for (; i <= span.Length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> chars = Vector256.LoadUnsafe(ref source, (nuint)i);
                uint mask = (Vector256.Equals(chars, va) | Vector256.Equals(chars, vb)).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    positions.Add(i + BitOperations.TrailingZeroCount(mask));
                    mask &= mask - 1;
                }
            }
        }
        else if (Vector128.IsHardwareAccelerated && span.Length >= Vector128<ushort>.Count)
        {
            Vector128<ushort> va = Vector128.Create((ushort)a), vb = Vector128.Create((ushort)b);
            for (; i <= span.Length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
            {
                Vector128<ushort> chars = Vector128.LoadUnsafe(ref source, (nuint)i);
                uint mask = (Vector128.Equals(chars, va) | Vector128.Equals(chars, vb)).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    positions.Add(i + BitOperations.TrailingZeroCount(mask));
                    mask &= mask - 1;
                }
            }
        }
        for (; i < span.Length; i++)
        {
            if (span[i] == a || span[i] == b) positions.Add(i);
        }
    }
#endif

    /// <summary>Adds the index of every <paramref name="separator"/> in <paramref name="span"/>, in one vectorized pass.</summary>
    internal static void CollectChar(ReadOnlySpan<char> span, char separator, ref PositionBuffer positions)
    {
        int i = 0;
#if NET8_0_OR_GREATER
        // One vectorized pass; each match is taken from the comparison bitmask, so short pieces cost no extra calls.
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(span));
        if (Vector256.IsHardwareAccelerated && span.Length >= Vector256<ushort>.Count)
        {
            Vector256<ushort> target = Vector256.Create((ushort)separator);
            for (; i <= span.Length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                uint mask = Vector256.Equals(Vector256.LoadUnsafe(ref source, (nuint)i), target).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    positions.Add(i + BitOperations.TrailingZeroCount(mask));
                    mask &= mask - 1;
                }
            }
        }
        else if (Vector128.IsHardwareAccelerated && span.Length >= Vector128<ushort>.Count)
        {
            Vector128<ushort> target = Vector128.Create((ushort)separator);
            for (; i <= span.Length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
            {
                uint mask = Vector128.Equals(Vector128.LoadUnsafe(ref source, (nuint)i), target).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    positions.Add(i + BitOperations.TrailingZeroCount(mask));
                    mask &= mask - 1;
                }
            }
        }

        for (; i < span.Length; i++)
        {
            if (span[i] == separator) positions.Add(i);
        }
#else
        while (true)
        {
            int index = span.Slice(i).IndexOf(separator);
            if (index < 0) return;
            positions.Add(i + index);
            i += index + 1;
        }
#endif
    }

    private static void CollectAnyChar(ReadOnlySpan<char> span, char[]? separators, ref PositionBuffer positions)
    {
        int i = 0;
#if NET8_0_OR_GREATER
        // Two or three separators: one vectorized pass, as CollectChar makes for one (change perf-parity-round-1).
        if (separators is { Length: 2 or 3 } && Vector256.IsHardwareAccelerated && span.Length >= Vector256<ushort>.Count)
        {
            ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(span));
            Vector256<ushort> a = Vector256.Create((ushort)separators[0]);
            Vector256<ushort> b = Vector256.Create((ushort)separators[1]);
            Vector256<ushort> c = Vector256.Create((ushort)separators[separators.Length - 1]);
            for (; i <= span.Length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> chars = Vector256.LoadUnsafe(ref source, (nuint)i);
                uint mask = (Vector256.Equals(chars, a) | Vector256.Equals(chars, b) | Vector256.Equals(chars, c)).ExtractMostSignificantBits();
                while (mask != 0)
                {
                    positions.Add(i + BitOperations.TrailingZeroCount(mask));
                    mask &= mask - 1;
                }
            }
        }
#endif
        while (true)
        {
            int index = SearchHelpers.IndexOfAny(span.Slice(i), separators);
            if (index < 0) return;
            positions.Add(i + index);
            i += index + 1;
        }
    }

    private static void CollectWhiteSpace(ReadOnlySpan<char> span, ref PositionBuffer positions)
    {
        for (int i = 0; i < span.Length; i++)
        {
            if (char.IsWhiteSpace(span[i])) positions.Add(i);
        }
    }

    private static void CollectString(ReadOnlySpan<char> span, ReadOnlySpan<char> separator, ref PositionBuffer positions)
    {
        int i = 0;
        while (true)
        {
            int index = span.Slice(i).IndexOf(separator);
            if (index < 0) return;
            positions.Add(i + index);
            i += index + separator.Length;
        }
    }

    /// <summary>Growable list of ints that starts on the stack and grows into pooled arrays.</summary>
    internal ref struct PositionBuffer
    {
        private Span<int> _items;
        private int[]? _rented;

        public PositionBuffer(Span<int> initial)
        {
            _items = initial;
            _rented = null;
            Count = 0;
        }

        public int Count { get; private set; }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        public void Add(int value)
        {
            if (Count == _items.Length) Grow();
            _items[Count++] = value;
        }

        public readonly ReadOnlySpan<int> AsSpan() => _items.Slice(0, Count);

        private void Grow()
        {
            int[] bigger = ArrayPool<int>.Shared.Rent(_items.Length * 2);
            _items.CopyTo(bigger);
            if (_rented is not null) ArrayPool<int>.Shared.Return(_rented);
            _rented = bigger;
            _items = bigger;
        }

        public void Dispose()
        {
            if (_rented is not null)
            {
                ArrayPool<int>.Shared.Return(_rented);
                _rented = null;
            }
        }
    }
}
