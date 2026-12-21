using System;
using System.Runtime.CompilerServices;
using System.Buffers;
using System.Text;

namespace Stringlets;

public sealed partial class StringletBuilder
{
    #region Insert

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, referencing it instead of copying when it is long.</summary>
    public StringletBuilder Insert(int index, string? value)
    {
        CheckInsertIndex(index);
        if (value is null || value.Length == 0) return this;
        int at = BeginInsert(index);
        try { Append(value); }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, referencing its source instead of copying when it is long.</summary>
    public StringletBuilder Insert(int index, Stringlet value)
    {
        CheckInsertIndex(index);
        if (value.Length == 0) return this;
        int at = BeginInsert(index);
        try { Append(value); }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public StringletBuilder Insert(int index, string? value, Casing casing)
    {
        CheckInsertIndex(index);
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged) return Insert(index, value);
        return InsertCased(index, value.AsSpan(), casing);
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public StringletBuilder Insert(int index, Stringlet value, Casing casing)
    {
        CheckInsertIndex(index);
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged) return Insert(index, value);
        return InsertCased(index, value.AsSpan(), casing);
    }

    private StringletBuilder InsertCased(int index, ReadOnlySpan<char> value, Casing casing)
    {
        if (value.IsEmpty) return this;
        int at = BeginInsert(index);
        try { AppendCased(value, casing); }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, string? value, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Non-negative number required.");
        CheckInsertIndex(index);
        if (value is null || value.Length == 0 || count == 0) return this;
        return InsertRepeated(index, value, 0, value.Length, count);
    }

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, Stringlet value, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Non-negative number required.");
        CheckInsertIndex(index);
        if (value.Length == 0 || count == 0) return this;
        return InsertRepeated(index, value.OriginalString!, value.Start, value.Length, count);
    }

    private StringletBuilder InsertRepeated(int index, string value, int start, int length, int count)
    {
        if ((long)length * count > _maxCapacity - _length) ThrowHelper.ThrowOutOfMemory();
        int at = BeginInsert(index);
        try
        {
            for (int i = 0; i < count; i++) AppendReference(value, start, length);
        }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, char value)
    {
        CheckInsertIndex(index);
        int at = BeginInsert(index);
        try { Append(value); }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts a copy of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, char[]? value)
    {
        CheckInsertIndex(index);
        if (value is null || value.Length == 0) return this;
        return InsertSpan(index, value);
    }

    /// <summary>Inserts a copy of <paramref name="charCount"/> characters of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, char[]? value, int startIndex, int charCount)
    {
        CheckInsertIndex(index);
        if (value is null)
        {
            if (startIndex == 0 && charCount == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (charCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Value must be positive.");
        if (startIndex > value.Length - charCount) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        if (charCount == 0) return this;
        return InsertSpan(index, value.AsSpan(startIndex, charCount));
    }

    /// <summary>Inserts a copy of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, ReadOnlySpan<char> value)
    {
        CheckInsertIndex(index);
        if (value.IsEmpty) return this;
        return InsertSpan(index, value);
    }

    private StringletBuilder InsertSpan(int index, ReadOnlySpan<char> value)
    {
        int at = BeginInsert(index);
        try { AppendCopy(value); }
        finally { EndInsert(at); }
        return this;
    }

    /// <summary>Inserts <c>"True"</c> or <c>"False"</c> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, bool value) => Insert(index, value ? bool.TrueString : bool.FalseString);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, sbyte value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, byte value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, short value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, ushort value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, int value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, uint value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, long value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, ulong value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, float value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, double value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public StringletBuilder Insert(int index, decimal value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/> (nothing when it is null).</summary>
    public StringletBuilder Insert(int index, object? value) => value switch
    {
        null => this,
        Stringlet s => Insert(index, s),
        _ => Insert(index, value.ToString()),
    };

#if NET6_0_OR_GREATER
    private StringletBuilder InsertNumber<T>(int index, T value) where T : ISpanFormattable
#else
    private StringletBuilder InsertNumber<T>(int index, T value) where T : IFormattable
#endif
    {
        CheckInsertIndex(index);
        int at = BeginInsert(index);
        try { AppendNumber(value); }
        finally { EndInsert(at); }
        return this;
    }

    private void CheckInsertIndex(int index)
    {
        if ((uint)index > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
    }

    #endregion

    #region Remove

    /// <summary>Removes <paramref name="length"/> characters starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Remove(int startIndex, int length)
    {
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Length cannot be less than zero.");
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (length > _length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index was out of range. Must be non-negative and less than the size of the collection.");
        RemoveRange(startIndex, length);
        return this;
    }

    #endregion

    #region Replace

    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/>.</summary>
    public StringletBuilder Replace(char oldChar, char newChar) => Replace(oldChar, newChar, 0, _length);

    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/> within a range.</summary>
    public StringletBuilder Replace(char oldChar, char newChar, int startIndex, int count)
    {
        CheckReplaceRange(startIndex, count);
        int position = startIndex, end = startIndex + count;
        while (position < end)
        {
            int i = FindSegment(position, out int segStart);
            BuilderSegment seg = _segments[i];
            int pieceEnd = Math.Min(segStart + seg.Length, end);
            int offset = position - segStart;
            int pieceLength = pieceEnd - position;
            if (seg.Source is string s)
            {
                if (s.AsSpan(seg.Start + offset, pieceLength).IndexOf(oldChar) >= 0)
                {
                    i = MakeWritable(i, segStart, position, pieceLength);
                    segStart = SegmentStartOf(i);
                    seg = _segments[i];
                    // The writable copy may be a window that starts before or ends before the piece.
                    offset = position - segStart;
                    pieceEnd = Math.Min(segStart + seg.Length, end);
                    pieceLength = pieceEnd - position;
                    ReplaceChars(new Span<char>((char[])seg.Source, seg.Start + offset, pieceLength), oldChar, newChar);
                }
            }
            else
            {
                ReplaceChars(new Span<char>((char[])seg.Source, seg.Start + offset, pieceLength), oldChar, newChar);
            }
            position = pieceEnd;
        }
        return this;
    }

    private static void ReplaceChars(Span<char> span, char oldChar, char newChar)
    {
#if NET8_0_OR_GREATER
        span.Replace(oldChar, newChar);
#else
        int i;
        while ((i = span.IndexOf(oldChar)) >= 0)
        {
            span[i] = newChar;
            span = span.Slice(i + 1);
        }
#endif
    }

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>, referencing a long replacement instead of copying it.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public StringletBuilder Replace(string oldValue, string? newValue) => Replace(oldValue, newValue, 0, _length);

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public StringletBuilder Replace(string oldValue, string? newValue, int startIndex, int count)
    {
        if (oldValue is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        newValue ??= string.Empty;
        return ReplaceCore(oldValue.AsSpan(), newValue, 0, newValue.Length, startIndex, count);
    }

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>, referencing a long replacement instead of copying it.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public StringletBuilder Replace(Stringlet oldValue, Stringlet newValue) => Replace(oldValue, newValue, 0, _length);

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public StringletBuilder Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count)
    {
        if (oldValue.IsNull) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        return ReplaceCore(oldValue.AsSpan(), newValue.OriginalString ?? string.Empty, newValue.Start, newValue.Length, startIndex, count);
    }

    /// <summary>Replaces every <paramref name="oldValue"/> with a copy of <paramref name="newValue"/>.</summary>
    public StringletBuilder Replace(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue) => Replace(oldValue, newValue, 0, _length);

    /// <summary>Replaces every <paramref name="oldValue"/> with a copy of <paramref name="newValue"/> within a range.</summary>
    public StringletBuilder Replace(ReadOnlySpan<char> oldValue, ReadOnlySpan<char> newValue, int startIndex, int count)
    {
        if (oldValue.IsEmpty) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));
        CheckReplaceRange(startIndex, count);
        if (count < oldValue.Length) return this;
        char[] text = ArrayPool<char>.Shared.Rent(count);
        try
        {
            Span<char> range = text.AsSpan(0, count);
            CopyRange(startIndex, range);
            int first = range.IndexOf(oldValue);
            if (first < 0) return this;
            // The replacement can alias this builder's own chunks; copy it before the segments are rebuilt.
            char[]? copy = null;
            try
            {
                if (!newValue.IsEmpty)
                {
                    copy = ArrayPool<char>.Shared.Rent(newValue.Length);
                    newValue.CopyTo(copy);
                }
                Rebuild(range, first, oldValue, null, copy, 0, newValue.Length, startIndex, count);
            }
            finally
            {
                if (copy is not null) ArrayPool<char>.Shared.Return(copy);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(text);
        }
        return this;
    }

    private StringletBuilder ReplaceCore(ReadOnlySpan<char> oldValue, string newSource, int newStart, int newLength, int startIndex, int count,
        StringComparison comparison = StringComparison.Ordinal)
    {
        if (oldValue.IsEmpty) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));
        CheckReplaceRange(startIndex, count);
        if (count < oldValue.Length) return this;
        char[] text = ArrayPool<char>.Shared.Rent(count);
        try
        {
            Span<char> range = text.AsSpan(0, count);
            CopyRange(startIndex, range);
            int first = TextSearch.Find(range, oldValue, comparison);
            if (first >= 0) Rebuild(range, first, oldValue, newSource, null, newStart, newLength, startIndex, count, comparison);
        }
        finally
        {
            ArrayPool<char>.Shared.Return(text);
        }
        return this;
    }

    /// <summary>
    /// Rebuilds the segments of [startIndex, startIndex + count) (whose text is <paramref name="range"/>) with every
    /// non-overlapping <paramref name="oldValue"/> replaced. Unchanged runs keep pointing at their original text.
    /// </summary>
    private void Rebuild(ReadOnlySpan<char> range, int first, ReadOnlySpan<char> oldValue, string? newSource, char[]? newCopy, int newStart, int newLength, int startIndex, int count,
        StringComparison comparison = StringComparison.Ordinal)
    {
        // Under Ordinal and OrdinalIgnoreCase a match is always oldValue.Length characters long.
        int matches = 0;
        for (int p = first; p >= 0;)
        {
            matches++;
            int next = p + oldValue.Length;
            int found = TextSearch.Find(range.Slice(next), oldValue, comparison);
            p = found < 0 ? -1 : next + found;
        }
        long finalLength = _length + (long)matches * (newLength - oldValue.Length);
        if (finalLength > _maxCapacity) ThrowCapacityExceeded();

        int a = SplitAt(startIndex);
        int b = SplitAt(startIndex + count);
        int saved = _count - a;
        BuilderSegment[] old = ArrayPool<BuilderSegment>.Shared.Rent(saved);
        try
        {
            Array.Copy(_segments, a, old, 0, saved);
            int middle = b - a;
            _segments.AsSpan(a, saved).Clear();
            _count = a;
            _length = startIndex;
            InvalidateCache();

            var cursor = new SegmentCursor(old, middle);
            int position = 0;
            for (int p = first; p >= 0;)
            {
                AppendSaved(ref cursor, p - position);
                cursor.Skip(oldValue.Length);
                if (newSource is not null) AppendReference(newSource, newStart, newLength);
                else if (newCopy is not null) AppendCopy(new ReadOnlySpan<char>(newCopy, 0, newLength));
                position = p + oldValue.Length;
                int found = TextSearch.Find(range.Slice(position), oldValue, comparison);
                p = found < 0 ? -1 : position + found;
            }
            AppendSaved(ref cursor, count - position);
            for (int i = middle; i < saved; i++)
            {
                AddSegment(old[i]);
                _length += old[i].Length;
            }
        }
        finally
        {
            ArrayPool<BuilderSegment>.Shared.Return(old, clearArray: true);
        }
        InvalidateCache();
    }

    /// <summary>Appends the next <paramref name="count"/> characters of saved segments, keeping their sources.</summary>
    private void AppendSaved(ref SegmentCursor cursor, int count)
    {
        while (count > 0)
        {
            BuilderSegment seg = cursor.Current;
            int n = Math.Min(seg.Length - cursor.Offset, count);
            if (seg.Source is string s) AppendReference(s, seg.Start + cursor.Offset, n);
            else
            {
                // Each original chunk range is reused at most once, so it stays referenced by a single segment.
                AddSegment(new BuilderSegment(seg.Source, seg.Start + cursor.Offset, n));
                _length += n;
            }
            cursor.Skip(n);
            count -= n;
        }
    }

    private struct SegmentCursor
    {
        private readonly BuilderSegment[] _segments;
        private readonly int _count;
        private int _index;

        public SegmentCursor(BuilderSegment[] segments, int count)
        {
            _segments = segments;
            _count = count;
            _index = 0;
            Offset = 0;
        }

        /// <summary>The position within <see cref="Current"/>.</summary>
        public int Offset;

        public readonly BuilderSegment Current => _segments[_index];

        public void Skip(int n)
        {
            Offset += n;
            while (_index < _count && Offset >= _segments[_index].Length)
            {
                Offset -= _segments[_index].Length;
                _index++;
            }
        }
    }

    private void CheckReplaceRange(int startIndex, int count)
    {
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
        if (count < 0 || startIndex > _length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
    }

    #endregion
}
