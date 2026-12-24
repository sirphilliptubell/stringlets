using System;
using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
#if NET8_0_OR_GREATER
using System.Numerics;
using System.Runtime.Intrinsics;
#endif

namespace Stringlets;

// Slicing members (zero-copy) and producing members (allocate only when the result differs from the input).
public readonly partial struct Stringlet
{
    #region Substring

    /// <summary>Returns a zero-copy view from <paramref name="startIndex"/> to the end, like <see cref="string.Substring(int)"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Substring(int startIndex)
    {
        if ((uint)startIndex > (uint)_length) ThrowSubstringArgumentOutOfRange(startIndex, _length - startIndex);
        return SliceUnchecked(startIndex);
    }

    /// <summary>Returns a zero-copy view of <paramref name="length"/> characters starting at <paramref name="startIndex"/>, like <see cref="string.Substring(int, int)"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Substring(int startIndex, int length)
    {
        if ((uint)startIndex > (uint)_length || (uint)length > (uint)(_length - startIndex))
        {
            ThrowSubstringArgumentOutOfRange(startIndex, length);
        }
        return SliceUnchecked(startIndex, length);
    }

    private void ThrowSubstringArgumentOutOfRange(int startIndex, int length)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (startIndex > _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
    }

    #endregion

    #region Trim

    /// <summary>Returns a zero-copy view with leading and trailing white-space removed.</summary>
    public Stringlet Trim() => TrimWhiteSpace(true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet Trim(char trimChar) => TrimChar(trimChar, true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet Trim(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(true, true) : TrimAny(trimChars, true, true);

    /// <summary>Returns a zero-copy view with leading and trailing occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet Trim(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(true, true) : TrimAny(trimChars, true, true);

    /// <summary>Returns a zero-copy view with leading white-space removed.</summary>
    public Stringlet TrimStart() => TrimWhiteSpace(true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet TrimStart(char trimChar) => TrimChar(trimChar, true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet TrimStart(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(true, false) : TrimAny(trimChars, true, false);

    /// <summary>Returns a zero-copy view with leading occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet TrimStart(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(true, false) : TrimAny(trimChars, true, false);

    /// <summary>Returns a zero-copy view with trailing white-space removed.</summary>
    public Stringlet TrimEnd() => TrimWhiteSpace(false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChar"/> removed.</summary>
    public Stringlet TrimEnd(char trimChar) => TrimChar(trimChar, false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChars"/> removed (white-space when null or empty).</summary>
    public Stringlet TrimEnd(params char[]? trimChars) =>
        trimChars is null || trimChars.Length == 0 ? TrimWhiteSpace(false, true) : TrimAny(trimChars, false, true);

    /// <summary>Returns a zero-copy view with trailing occurrences of <paramref name="trimChars"/> removed (white-space when empty).</summary>
    public Stringlet TrimEnd(params ReadOnlySpan<char> trimChars) =>
        trimChars.IsEmpty ? TrimWhiteSpace(false, true) : TrimAny(trimChars, false, true);

    private Stringlet TrimWhiteSpace(bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            // Most views have nothing to trim: answer with two reads.
            if (_length == 0 || ((!head || !char.IsWhiteSpace(value[first])) && (!tail || !char.IsWhiteSpace(value[last])))) return this;
            if (head)
            {
                while (first <= last && char.IsWhiteSpace(value[first])) first++;
            }
            if (tail)
            {
                while (last >= first && char.IsWhiteSpace(value[last])) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
        if (head)
        {
            while (start < span.Length && char.IsWhiteSpace(span[start])) start++;
        }
        if (tail)
        {
            while (end >= start && char.IsWhiteSpace(span[end])) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

    private Stringlet TrimChar(char trimChar, bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            if (head)
            {
                while (first <= last && value[first] == trimChar) first++;
            }
            if (tail)
            {
                while (last >= first && value[last] == trimChar) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
        if (head)
        {
            while (start < span.Length && span[start] == trimChar) start++;
        }
        if (tail)
        {
            while (end >= start && span[end] == trimChar) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

    private Stringlet TrimAny(ReadOnlySpan<char> trimChars, bool head, bool tail)
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        if (!DictionaryHashing.RuntimeHashes && _value is not null)
        {
            string value = _value;
            int first = _start, last = _start + _length - 1;
            if (head)
            {
                while (first <= last && trimChars.IndexOf(value[first]) >= 0) first++;
            }
            if (tail)
            {
                while (last >= first && trimChars.IndexOf(value[last]) >= 0) last--;
            }
            return SliceUnchecked(first - _start, last - first + 1);
        }
#endif
        ReadOnlySpan<char> span = AsSpan();
        int start = 0;
        int end = span.Length - 1;
        if (head)
        {
            while (start < span.Length && trimChars.IndexOf(span[start]) >= 0) start++;
        }
        if (tail)
        {
            while (end >= start && trimChars.IndexOf(span[end]) >= 0) end--;
        }
        return SliceUnchecked(start, end - start + 1);
    }

    #endregion

    #region Remove / Insert

    /// <summary>Returns the view with <paramref name="count"/> characters removed at <paramref name="startIndex"/>. Removing from either end is zero-copy.</summary>
    public Stringlet Remove(int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (count > _length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));

        if (count == 0) return this;
        int newLength = _length - count;
        if (newLength == 0) return Empty;
        if (startIndex == 0) return SliceUnchecked(count);
        if (startIndex + count == _length) return SliceUnchecked(0, startIndex);

#if NETCOREAPP3_0_OR_GREATER
        ReadOnlySpan<char> text = AsSpan();
        return new Stringlet(string.Concat(text.Slice(0, startIndex), text.Slice(startIndex + count)));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the string itself (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(RemoveFramework(startIndex, count));
#endif
        string result = StringFactory.Create(newLength, (self: this, startIndex, count), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.startIndex).CopyTo(dest);
            src.Slice(s.startIndex + s.count).CopyTo(dest.Slice(s.startIndex));
        });
        return new Stringlet(result);
#endif
    }

    /// <summary>Returns a zero-copy view of the characters before <paramref name="startIndex"/>.</summary>
    public Stringlet Remove(int startIndex)
    {
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
#if !NET6_0_OR_GREATER
        if (startIndex == _length && RuntimeQuirks.RemoveAtLengthThrows) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
#endif
        return SliceUnchecked(0, startIndex);
    }

    /// <summary>Returns a new view with <paramref name="value"/> inserted at <paramref name="startIndex"/>.</summary>
    public Stringlet Insert(int startIndex, Stringlet value)
    {
        if (value._value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if ((uint)startIndex > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (_length == 0) return value;
        if (value._length == 0) return this;

#if NETCOREAPP3_0_OR_GREATER
        ReadOnlySpan<char> text = AsSpan();
        return new Stringlet(string.Concat(text.Slice(0, startIndex), value.AsSpan(), text.Slice(startIndex)));
#else
#if STRINGLET_UNSAFE
        // .NET Framework: copy from the strings themselves (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes) return new Stringlet(InsertFramework(startIndex, value));
#endif
        string result = StringFactory.Create(_length + value._length, (self: this, startIndex, value), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.startIndex).CopyTo(dest);
            s.value.AsSpan().CopyTo(dest.Slice(s.startIndex));
            src.Slice(s.startIndex).CopyTo(dest.Slice(s.startIndex + s.value._length));
        });
        return new Stringlet(result);
#endif
    }

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    // .NET Framework paths for Remove and Insert: the fields are copied to locals and checked against their own string,
    // and each copy is bounded by the room left in the result, so a torn view throws instead of reading past its string.

    private unsafe string RemoveFramework(int startIndex, int count)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)
            || (uint)startIndex > (uint)length || (uint)count > (uint)(length - startIndex))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        }
        int total = length - count;
        string result = new('\0', total);
        fixed (char* destination = result)
        fixed (char* source = text)
        {
            Buffer.MemoryCopy(source + start, destination, (long)total * sizeof(char), (long)startIndex * sizeof(char));
            Buffer.MemoryCopy(source + start + startIndex + count, destination + startIndex, (long)(total - startIndex) * sizeof(char), (long)(total - startIndex) * sizeof(char));
        }
        return result;
    }

    private unsafe string InsertFramework(int startIndex, Stringlet value)
    {
        string? text = _value, inserted = value._value;
        int start = _start, length = _length, valueStart = value._start, valueLength = value._length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)startIndex > (uint)length
            || inserted is null || (uint)valueStart > (uint)inserted.Length || (uint)valueLength > (uint)(inserted.Length - valueStart))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        }
        long total = (long)length + valueLength;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        string result = new('\0', (int)total);
        fixed (char* destination = result)
        fixed (char* source = text)
        fixed (char* insertedChars = inserted)
        {
            Buffer.MemoryCopy(source + start, destination, total * sizeof(char), (long)startIndex * sizeof(char));
            Buffer.MemoryCopy(insertedChars + valueStart, destination + startIndex, (total - startIndex) * sizeof(char), (long)valueLength * sizeof(char));
            Buffer.MemoryCopy(source + start + startIndex, destination + startIndex + valueLength, (total - startIndex - valueLength) * sizeof(char), (long)(length - startIndex) * sizeof(char));
        }
        return result;
    }
#endif

    #endregion

    #region Pad

    /// <summary>Right-aligns the characters by padding on the left with spaces to <paramref name="totalWidth"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadLeft(int totalWidth) => PadLeft(totalWidth, ' ');

    /// <summary>Right-aligns the characters by padding on the left with <paramref name="paddingChar"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadLeft(int totalWidth, char paddingChar)
    {
        if (totalWidth < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(totalWidth));
        int count = totalWidth - _length;
        if (count <= 0) return this;
        string result = StringFactory.AllocateForFill(totalWidth, out Span<char> dest);
        dest.Slice(0, count).Fill(paddingChar);
        AsSpan().CopyTo(dest.Slice(count));
        return new Stringlet(result);
    }

    /// <summary>Left-aligns the characters by padding on the right with spaces to <paramref name="totalWidth"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadRight(int totalWidth) => PadRight(totalWidth, ' ');

    /// <summary>Left-aligns the characters by padding on the right with <paramref name="paddingChar"/>. Returns this view when no padding is needed.</summary>
    public Stringlet PadRight(int totalWidth, char paddingChar)
    {
        if (totalWidth < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(totalWidth));
        int count = totalWidth - _length;
        if (count <= 0) return this;
        string result = StringFactory.Create(totalWidth, (self: this, paddingChar), static (dest, s) =>
        {
            s.self.AsSpan().CopyTo(dest);
            dest.Slice(s.self._length).Fill(s.paddingChar);
        });
        return new Stringlet(result);
    }

    #endregion

    #region Replace

    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/>. Returns this view when nothing changes.</summary>
    public Stringlet Replace(char oldChar, char newChar)
    {
        if (oldChar == newChar) return this;
        int firstIndex = IndexOf(oldChar);
#if NET10_0_OR_GREATER
        // Building the result is a method of its own, so the common no-match return stays cheap. (On .NET 8 the
        // split made replacing at 32 and 256 characters slower, so there it stays one method.)
        return firstIndex < 0 ? this : ReplaceFrom(firstIndex, oldChar, newChar);
    }

    private Stringlet ReplaceFrom(int firstIndex, char oldChar, char newChar)
    {
        // Written in place, without string.Create's state.
        string filled = StringFactory.AllocateForFill(_length, out Span<char> dest);
        ReadOnlySpan<char> src = AsSpan();
        src.Slice(0, firstIndex).CopyTo(dest);
        src.Slice(firstIndex).Replace(dest.Slice(firstIndex), oldChar, newChar);
        return new Stringlet(filled);
#else
        if (firstIndex < 0) return this;

        string result = StringFactory.Create(_length, (self: this, firstIndex, oldChar, newChar), static (dest, s) =>
        {
            ReadOnlySpan<char> src = s.self.AsSpan();
            src.Slice(0, s.firstIndex).CopyTo(dest);
#if NET8_0_OR_GREATER
            src.Slice(s.firstIndex).Replace(dest.Slice(s.firstIndex), s.oldChar, s.newChar);
#else
            for (int i = s.firstIndex; i < src.Length; i++)
            {
                char c = src[i];
                dest[i] = c == s.oldChar ? s.newChar : c;
            }
#endif
        });
        return new Stringlet(result);
#endif
    }

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> (ordinal) with <paramref name="newValue"/>. Returns this view when nothing matches.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty.</exception>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue)
    {
        if (oldValue._value is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        if (oldValue._length == 0) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));

        if (oldValue._length == 1 && newValue._length == 1)
        {
            return Replace(oldValue[0], newValue[0]);
        }

        ReadOnlySpan<char> src = AsSpan();
        ReadOnlySpan<char> old = oldValue.AsSpan();
        if (old.Length == 1) return src.IndexOf(old[0]) < 0 ? this : ReplaceChar(src, old[0], old[0], newValue);
        int first = src.IndexOf(old);
        if (first < 0) return this;
        return ReplaceAt(src, first, old, newValue, StringComparison.Ordinal);
    }

    /// <summary>
    /// Replaces every <paramref name="oldChar"/> and every <paramref name="otherCase"/> (the same character when matching
    /// ordinally) with <paramref name="newValue"/>: all positions in one vectorized pass, as <c>Split</c> finds them,
    /// instead of one search call per match.
    /// </summary>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    // Its stack buffer is only read where it was written (ADR 0004). On the method, not the struct: on the struct it
    // made small members such as RemovePrefix about 3 ns slower on .NET 8 (see CLAUDE.md).
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    private Stringlet ReplaceChar(ReadOnlySpan<char> src, char oldChar, char otherCase, Stringlet newValue)
    {
        var positions = new SplitArray.PositionBuffer(stackalloc int[Math.Min(src.Length, 128)]);
        try
        {
#if NET8_0_OR_GREATER
            if (otherCase != oldChar) SplitArray.CollectEitherChar(src, oldChar, otherCase, ref positions);
            else
#endif
            SplitArray.CollectChar(src, oldChar, ref positions);
            if (positions.Count == 0) return this;
            long newLength = _length + (long)(newValue._length - 1) * positions.Count;
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            return new Stringlet(BuildReplacement(src, 1, newValue.AsSpan(), positions.AsSpan(), (int)newLength));
        }
        finally
        {
            positions.Dispose();
        }
    }

    /// <summary>
    /// Replaces every match of <paramref name="old"/> from <paramref name="first"/> on, for comparisons whose matches
    /// always have <paramref name="old"/>'s length (ordinal, ordinal ignore-case).
    /// </summary>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
    // Its stack buffer is only read where it was written (ADR 0004). On the method, not the struct: on the struct it
    // made small members such as RemovePrefix about 3 ns slower on .NET 8 (see CLAUDE.md).
    [System.Runtime.CompilerServices.SkipLocalsInit]
#endif
    private Stringlet ReplaceAt(ReadOnlySpan<char> src, int first, ReadOnlySpan<char> old, Stringlet newValue, StringComparison comparison)
    {
        var indices = new IntBuffer(stackalloc int[16]);
        try
        {
            int i = first;
            while (true)
            {
                indices.Add(i);
                i += old.Length;
                int next = comparison == StringComparison.Ordinal ? src.Slice(i).IndexOf(old) : src.Slice(i).IndexOf(old, comparison);
                if (next < 0) break;
                i += next;
            }

            long newLength = _length + (long)(newValue._length - old.Length) * indices.Count;
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            return new Stringlet(BuildReplacement(src, old.Length, newValue.AsSpan(), indices.AsSpan(), (int)newLength));
        }
        finally
        {
            indices.Dispose();
        }
    }

    private static string BuildReplacement(ReadOnlySpan<char> src, int oldLength, ReadOnlySpan<char> newValue, ReadOnlySpan<int> indices, int newLength)
    {
        if (newLength == 0) return string.Empty;
        // Write straight into the result (change perf-parity-round-1): no scratch buffer and no second copy.
        string result = StringFactory.AllocateForFill(newLength, out Span<char> dest);
        int srcIdx = 0;
        int dstIdx = 0;
        foreach (int idx in indices)
        {
            int count = idx - srcIdx;
            StringFactory.Copy(src.Slice(srcIdx, count), dest.Slice(dstIdx));
            dstIdx += count;
            // Short new values (", ", "_") are written directly, not through a CopyTo call per match.
            if (newValue.Length == 2)
            {
                dest[dstIdx] = newValue[0];
                dest[dstIdx + 1] = newValue[1];
            }
            else if (newValue.Length == 1)
            {
                dest[dstIdx] = newValue[0];
            }
            else
            {
                StringFactory.Copy(newValue, dest.Slice(dstIdx));
            }
            dstIdx += newValue.Length;
            srcIdx = idx + oldLength;
        }
        StringFactory.Copy(src.Slice(srcIdx), dest.Slice(dstIdx));
        return result;
    }

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> with <paramref name="newValue"/> using <paramref name="comparisonType"/>. Returns this view when nothing matches.</summary>
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType) => comparisonType switch
    {
        StringComparison.CurrentCulture or StringComparison.CurrentCultureIgnoreCase =>
            ReplaceCore(oldValue, newValue, CultureInfo.CurrentCulture.CompareInfo, comparisonType == StringComparison.CurrentCultureIgnoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
        StringComparison.InvariantCulture or StringComparison.InvariantCultureIgnoreCase =>
            ReplaceCore(oldValue, newValue, CultureInfo.InvariantCulture.CompareInfo, comparisonType == StringComparison.InvariantCultureIgnoreCase ? CompareOptions.IgnoreCase : CompareOptions.None),
        StringComparison.Ordinal => Replace(oldValue, newValue),
        StringComparison.OrdinalIgnoreCase => ReplaceCore(oldValue, newValue, CultureInfo.InvariantCulture.CompareInfo, CompareOptions.OrdinalIgnoreCase),
        _ => throw new ArgumentException("The string comparison type passed in is currently not supported.", nameof(comparisonType)),
    };

    /// <summary>Replaces every occurrence of <paramref name="oldValue"/> with <paramref name="newValue"/> using the given culture and case rules. Returns this view when nothing matches.</summary>
    public Stringlet Replace(Stringlet oldValue, Stringlet newValue, bool ignoreCase, CultureInfo? culture) =>
        ReplaceCore(oldValue, newValue, (culture ?? CultureInfo.CurrentCulture).CompareInfo, ignoreCase ? CompareOptions.IgnoreCase : CompareOptions.None);

    private Stringlet ReplaceCore(Stringlet oldValue, Stringlet newValue, CompareInfo ci, CompareOptions options)
    {
        if (oldValue._value is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        if (oldValue._length == 0) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));

#if NET6_0_OR_GREATER
        ReadOnlySpan<char> searchSpace = AsSpan();
        ReadOnlySpan<char> old = oldValue.AsSpan();
        if (options == CompareOptions.OrdinalIgnoreCase)
        {
#if NET8_0_OR_GREATER
            // An ASCII character in ASCII text matches exactly its two ASCII cases (in other text, characters such as
            // U+017F may match an ASCII letter too, so that takes the general search).
            if (old.Length == 1 && old[0] < 0x80 && System.Text.Ascii.IsValid(searchSpace))
            {
                char c = old[0];
                char other = (uint)((c | 0x20) - 'a') <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                return searchSpace.IndexOfAny(c, other) < 0 ? this : ReplaceChar(searchSpace, c, other, newValue);
            }
#endif
            // Ordinal ignore-case matches always have the needle's length: use the vectorized search (perf-parity-round-1).
            int found = searchSpace.IndexOf(old, StringComparison.OrdinalIgnoreCase);
            return found < 0 ? this : ReplaceAt(searchSpace, found, old, newValue, StringComparison.OrdinalIgnoreCase);
        }
        int index = ci.IndexOf(searchSpace, old, options, out int matchLength);
        if (index < 0 || matchLength == 0) return this;

        var result = new CharBuffer(stackalloc char[StringFactory.StackLimit]);
        try
        {
            while (true)
            {
                result.Append(searchSpace.Slice(0, index));
                result.Append(newValue.AsSpan());
                searchSpace = searchSpace.Slice(index + matchLength);
                index = ci.IndexOf(searchSpace, old, options, out matchLength);
                if (index < 0 || matchLength == 0) break;
            }
            result.Append(searchSpace);
            return new Stringlet(result.ToString());
        }
        finally
        {
            result.Dispose();
        }
#else
        // A definite "no match" on ASCII text needs no copy; a match, or text outside ASCII, goes to the runtime.
        if (options == CompareOptions.OrdinalIgnoreCase && AsciiIgnoreCase.TryIndexOf(AsSpan(), oldValue.AsSpan(), out int found) && found < 0)
        {
            return this;
        }
        string source = ToString();
        string? replaced = LegacyStringApis.Replace(source, oldValue.ToString(), newValue.ToStringOrNull(), ci, options);
        if (replaced is null || ReferenceEquals(replaced, source) || replaced == source) return this;
        return new Stringlet(replaced);
#endif
    }

    #endregion

    #region ReplaceLineEndings

    private const string NewLineChars = "\r\f\u0085\u2028\u2029\n";
    private const string NewLineCharsExceptLineFeed = "\r\f\u0085\u2028\u2029";
#if NET8_0_OR_GREATER
    // Six values is past IndexOfAny's small-set fast paths; SearchValues builds its lookup once (perf-parity-round-1).
    private static readonly SearchValues<char> NewLineSearch = SearchValues.Create(NewLineChars);
    private static readonly SearchValues<char> NewLineSearchExceptLineFeed = SearchValues.Create(NewLineCharsExceptLineFeed);
#endif

    /// <summary>Replaces all newline sequences (CR, LF, CRLF, NEL, LS, FF, PS) with <see cref="Environment.NewLine"/>. Returns this view when nothing changes.</summary>
#if NET10_0_OR_GREATER
    public Stringlet ReplaceLineEndings() => ReplaceLineEndings(Environment.NewLine);
#else
    public Stringlet ReplaceLineEndings() => ReplaceLineEndings(Environment.NewLine.AsSpan());
#endif

    /// <summary>Replaces all newline sequences (CR, LF, CRLF, NEL, LS, FF, PS) with <paramref name="replacementText"/>. Returns this view when nothing changes.</summary>
    public Stringlet ReplaceLineEndings(Stringlet replacementText)
    {
        if (replacementText._value is null) ThrowHelper.ThrowArgumentNull(nameof(replacementText));
#if NET10_0_OR_GREATER
        ReadOnlySpan<char> replacement = replacementText.AsSpan();
#else
        return ReplaceLineEndings(replacementText.AsSpan());
    }

    // Before .NET 10 the parameterless overload passes the replacement as a span, not a view by value: there a 16-byte
    // view passed by value is stored in parts and read back whole, which stalls. On .NET 10 this was slower.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Stringlet ReplaceLineEndings(ReadOnlySpan<char> replacement)
    {
#endif
        int first = IndexOfNewlineChar(AsSpan(), new NewlineReplacement(replacement), out int stride);
        // The writing is a separate method: its stack buffer and finally block make a costly frame, which text with
        // nothing to replace (the usual case) should not pay for.
        return first < 0 ? this : ReplaceLineEndingsFrom(first, stride, replacement);
    }

    private Stringlet ReplaceLineEndingsFrom(int first, int stride, ReadOnlySpan<char> replacement)
    {
        ReadOnlySpan<char> text = AsSpan();
        var kind = new NewlineReplacement(replacement);

        // Find every line ending first, then write the result once (change perf-parity-round-1).
        var breaks = new IntBuffer(stackalloc int[32]); // pairs: index of a line ending, its length
        try
        {
            long newLength = _length + replacement.Length - stride;
            breaks.Add(first);
            breaks.Add(stride);
#if NET8_0_OR_GREATER
            CollectLineEndings(text, first + stride, kind, replacement.Length, ref breaks, ref newLength);
#else
            int at = first;
            while (true)
            {
                int next = IndexOfNewlineChar(text.Slice(at + stride), kind, out int nextStride);
                if (next < 0) break;
                at += stride + next;
                stride = nextStride;
                breaks.Add(at);
                breaks.Add(stride);
                newLength += replacement.Length - stride;
            }
#endif
            if (newLength > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            if (newLength == 0) return new Stringlet(string.Empty);

            string result = StringFactory.AllocateForFill((int)newLength, out Span<char> dest);
            ReadOnlySpan<int> found = breaks.AsSpan();
            int src = 0, dst = 0;
            for (int i = 0; i < found.Length; i += 2)
            {
                int count = found[i] - src;
                text.Slice(src, count).CopyTo(dest.Slice(dst));
                dst += count;
                // The usual replacements (Environment.NewLine) are one or two characters: write those directly.
                if (replacement.Length == 2)
                {
                    dest[dst] = replacement[0];
                    dest[dst + 1] = replacement[1];
                }
                else if (replacement.Length == 1)
                {
                    dest[dst] = replacement[0];
                }
                else
                {
                    replacement.CopyTo(dest.Slice(dst));
                }
                dst += replacement.Length;
                src = found[i] + found[i + 1];
            }
            text.Slice(src).CopyTo(dest.Slice(dst));
            return new Stringlet(result);
        }
        finally
        {
            breaks.Dispose();
        }
    }

#if NET8_0_OR_GREATER
    /// <summary>
    /// Adds every line ending from <paramref name="from"/> on that the replacement changes to <paramref name="breaks"/>
    /// (pairs: index, length), in one vectorized pass: each candidate is taken from a comparison bitmask, so short lines
    /// cost no search call each.
    /// </summary>
    private static void CollectLineEndings(ReadOnlySpan<char> text, int from, NewlineReplacement kind, int replacementLength, ref IntBuffer breaks, ref long newLength)
    {
        int i = from, next = from; // next: the first index not inside an ending already handled (the \n of a \r\n)
        ref ushort source = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(text));
        if (Vector256.IsHardwareAccelerated)
        {
            for (; i <= text.Length - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> chars = Vector256.LoadUnsafe(ref source, (nuint)i);
                // \n \f \r, NEL, and LS/PS (0x2028 and 0x2029 differ in their lowest bit only).
                Vector256<ushort> hits = Vector256.Equals(chars, Vector256.Create((ushort)'\n'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)'\f'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)'\r'))
                    | Vector256.Equals(chars, Vector256.Create((ushort)0x85))
                    | Vector256.Equals(chars & Vector256.Create(unchecked((ushort)~1)), Vector256.Create((ushort)0x2028));
                uint mask = hits.ExtractMostSignificantBits();
                while (mask != 0)
                {
                    AddLineEnding(text, i + BitOperations.TrailingZeroCount(mask), kind, replacementLength, ref next, ref breaks, ref newLength);
                    mask &= mask - 1;
                }
            }
        }
        // Also after the 256-bit loop, for a tail of 8 to 15 characters.
        if (Vector128.IsHardwareAccelerated)
        {
            for (; i <= text.Length - Vector128<ushort>.Count; i += Vector128<ushort>.Count)
            {
                Vector128<ushort> chars = Vector128.LoadUnsafe(ref source, (nuint)i);
                Vector128<ushort> hits = Vector128.Equals(chars, Vector128.Create((ushort)'\n'))
                    | Vector128.Equals(chars, Vector128.Create((ushort)'\f'))
                    | Vector128.Equals(chars, Vector128.Create((ushort)'\r'))
                    | Vector128.Equals(chars, Vector128.Create((ushort)0x85))
                    | Vector128.Equals(chars & Vector128.Create(unchecked((ushort)~1)), Vector128.Create((ushort)0x2028));
                uint mask = hits.ExtractMostSignificantBits();
                while (mask != 0)
                {
                    AddLineEnding(text, i + BitOperations.TrailingZeroCount(mask), kind, replacementLength, ref next, ref breaks, ref newLength);
                    mask &= mask - 1;
                }
            }
        }
        for (; i < text.Length; i++)
        {
            char c = text[i];
            if (c is '\n' or '\f' or '\r' or '\u0085' or '\u2028' or '\u2029')
            {
                AddLineEnding(text, i, kind, replacementLength, ref next, ref breaks, ref newLength);
            }
        }
    }

    /// <summary>Handles the newline character at <paramref name="index"/> for <see cref="CollectLineEndings"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddLineEnding(ReadOnlySpan<char> text, int index, NewlineReplacement kind, int replacementLength, ref int next, ref IntBuffer breaks, ref long newLength)
    {
        if (index < next) return; // the \n of a \r\n already handled
        char c = text[index];
        int stride = 1;
        if (c == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
        {
            stride = 2;
            next = index + 2;
            if (kind.IsCrLf) return;
        }
        else if (c == kind.Single)
        {
            return;
        }
        breaks.Add(index);
        breaks.Add(stride);
        newLength += replacementLength - stride;
    }
#endif

    /// <summary>
    /// What <see cref="IndexOfNewlineChar"/> may skip because replacing it changes nothing: the replacement as one
    /// character (or <c>'\0'</c>, which is no newline character, when it is not one character), and whether it is CRLF.
    /// Worked out once per call, not once per line ending.
    /// </summary>
    private readonly struct NewlineReplacement
    {
        public readonly char Single;
        public readonly bool IsCrLf;

        public NewlineReplacement(ReadOnlySpan<char> replacement)
        {
            Single = replacement.Length == 1 ? replacement[0] : '\0';
            IsCrLf = replacement.Length == 2 && replacement[0] == '\r' && replacement[1] == '\n';
        }
    }

    /// <summary>Returns the index of the first newline sequence that is not already the <paramref name="replacement"/>.</summary>
    private static int IndexOfNewlineChar(ReadOnlySpan<char> text, NewlineReplacement replacement, out int stride)
    {
        stride = 0;
        int offset = 0;
        while (true)
        {
#if NET8_0_OR_GREATER
            int idx = text.IndexOfAny(replacement.Single == '\n' ? NewLineSearchExceptLineFeed : NewLineSearch);
#else
            int idx = replacement.Single == '\n'
                ? text.IndexOfAny(NewLineCharsExceptLineFeed.AsSpan())
                : text.IndexOfAny(NewLineChars.AsSpan());
#endif
            if ((uint)idx >= (uint)text.Length) return -1;

            offset += idx;
            stride = 1;
            char c = text[idx];
            if (c == '\r')
            {
                int nextCharIdx = idx + 1;
                if ((uint)nextCharIdx < (uint)text.Length && text[nextCharIdx] == '\n')
                {
                    stride = 2;
                    if (!replacement.IsCrLf) return offset;
                }
                else if (replacement.Single != '\r')
                {
                    return offset;
                }
            }
            else if (replacement.Single != c)
            {
                return offset;
            }

            offset += stride;
            text = text.Slice(idx + stride);
        }
    }

    #endregion

    #region Case conversion

    /// <summary>Returns the view converted to lowercase using the current culture. Returns this view when nothing changes.</summary>
    public Stringlet ToLower() => ToLower(null);

    /// <summary>Returns the view converted to lowercase using <paramref name="culture"/> (current culture when null). Returns this view when nothing changes.</summary>
    public Stringlet ToLower(CultureInfo? culture) => ChangeCase(culture ?? CultureInfo.CurrentCulture, toUpper: false);

    /// <summary>Returns the view converted to lowercase using the invariant culture. Returns this view when nothing changes.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    public Stringlet ToLowerInvariant() =>
        _length <= ShortInvariantCasing ? ChangeCaseInvariantShort(toUpper: false) : ChangeCase(CultureInfo.InvariantCulture, toUpper: false);
#else
    public Stringlet ToLowerInvariant() => ChangeCase(CultureInfo.InvariantCulture, toUpper: false);
#endif

    /// <summary>Returns the view converted to uppercase using the current culture. Returns this view when nothing changes.</summary>
    public Stringlet ToUpper() => ToUpper(null);

    /// <summary>Returns the view converted to uppercase using <paramref name="culture"/> (current culture when null). Returns this view when nothing changes.</summary>
    public Stringlet ToUpper(CultureInfo? culture) => ChangeCase(culture ?? CultureInfo.CurrentCulture, toUpper: true);

    /// <summary>Returns the view converted to uppercase using the invariant culture. Returns this view when nothing changes.</summary>
#if NET8_0_OR_GREATER && !NET10_0_OR_GREATER
    public Stringlet ToUpperInvariant() =>
        _length <= ShortInvariantCasing ? ChangeCaseInvariantShort(toUpper: true) : ChangeCase(CultureInfo.InvariantCulture, toUpper: true);

    // Up to this length, invariant casing on .NET 8 checks and converts ASCII text four characters at a time in one
    // inline loop, instead of a search call, string.Create's state and the Ascii conversion's entry.
    private const int ShortInvariantCasing = 32;



    /// <summary>
    /// Converts <paramref name="source"/> into <paramref name="destination"/> while its characters are at most U+00FF,
    /// and returns how many it converted.
    /// </summary>
    private static int CaseLatin1Invariant(ReadOnlySpan<char> source, Span<char> destination, bool toUpper)
    {
        char[] latin = toUpper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower;
        char firstLetter = toUpper ? 'a' : 'A';
        int k = 0;
        for (; k < source.Length; k++)
        {
            char c = source[k];
            if (c < 0x80) destination[k] = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
            else if (c <= 0xFF) destination[k] = latin[c - 0x80];
            else break;
        }
        return k;
    }

    private Stringlet ChangeCaseInvariantShort(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // Find whether anything changes. Latin-1 characters are looked up; any later character goes to the general path.
        char[] latin = toUpper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower;
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            if (CaseBits(chars, first, end) != 0) goto Convert;
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c < 0x80)
            {
                if ((uint)(c - firstLetter) < 26) goto Convert;
            }
            else if (c <= 0xFF)
            {
                if (latin[c - 0x80] != c) goto Convert;
            }
            else
            {
                return ChangeCase(CultureInfo.InvariantCulture, toUpper);
            }
        }
        return this;

    Convert:
        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref char d = ref MemoryMarshal.GetReference(destination);
        int j = 0;
        for (; j <= n - 4; j += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, j)));
            if ((chars & AsciiLanes) != 0) break;
            Unsafe.WriteUnaligned(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref d, j)), chars ^ CaseBits(chars, first, end));
        }
        for (; j < n; j++)
        {
            char c = Unsafe.Add(ref s, j);
            if (c >= 0x80 && c <= 0xFF)
            {
                Unsafe.Add(ref d, j) = latin[c - 0x80];
                continue;
            }
            if (c > 0xFF)
            {
                // The rest, from the first non-ASCII character, by the culture, as the general path does.
                if (toUpper) src.Slice(j).ToUpper(destination.Slice(j), CultureInfo.InvariantCulture);
                else src.Slice(j).ToLower(destination.Slice(j), CultureInfo.InvariantCulture);
                break;
            }
            Unsafe.Add(ref d, j) = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
        }
        return new Stringlet(result);
    }
#else
    public Stringlet ToUpperInvariant() => ChangeCase(CultureInfo.InvariantCulture, toUpper: true);
#endif

    private Stringlet ChangeCase(CultureInfo culture, bool toUpper)
    {
        if (_length == 0) return this;
#if NET6_0_OR_GREATER
        // Convert into a scratch buffer and compare, then copy once: for culture casing this beats finding the first
        // change and writing the result directly (measured in perf-parity-round-1: 31 ns against 51 ns at 8 characters
        // on .NET 10, level at 256).
        ReadOnlySpan<char> src = AsSpan();
#if NET8_0_OR_GREATER
        // An ASCII letter of the other case changes in every culture (the Turkish mappings of I and i included). Text
        // that holds one changes, whatever else it holds: convert straight into the result, without the scratch
        // buffer, its comparison and its copy. ASCII text without one is unchanged.
        // The first character first: text that starts with a letter to change (the usual shape) skips the search call.
        char head = src[0];
        if (toUpper ? (uint)(head - 'a') <= 'z' - 'a' || src.ContainsAnyInRange('a', 'z')
                    : (uint)(head - 'A') <= 'Z' - 'A' || src.ContainsAnyInRange('A', 'Z'))
        {
            return CaseConverted(culture, toUpper);
        }
        if (System.Text.Ascii.IsValid(src)) return this;
#endif
        char[]? rented = null;
        Span<char> buffer = _length <= StringFactory.StackLimit
            ? stackalloc char[StringFactory.StackLimit]
            : (rented = ArrayPool<char>.Shared.Rent(_length));
        buffer = buffer.Slice(0, _length);
        try
        {
            if (toUpper) src.ToUpper(buffer, culture);
            else src.ToLower(buffer, culture);
            return buffer.SequenceEqual(src) ? this : new Stringlet(new string(buffer));
        }
        finally
        {
            if (rented is not null) ArrayPool<char>.Shared.Return(rented);
        }
#else
#if STRINGLET_UNSAFE
        // .NET Framework: invariant casing converts from the string itself, ASCII and Latin-1 without a TextInfo call (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes && ReferenceEquals(culture, CultureInfo.InvariantCulture))
        {
            Casing casing = toUpper ? Casing.UpperInvariant : Casing.LowerInvariant;
            int first = CasingCore.IndexOfFirstChange(_value!, _start, _length, casing, culture);
            if (first < 0) return this;
            string? cased = CaseAsciiFramework(first, toUpper, requireAscii: true) ?? CaseLatinInvariantFramework(first, toUpper, culture);
            if (cased is not null) return new Stringlet(cased);
        }
#endif
        string source = ToString();
        string converted = toUpper ? culture.TextInfo.ToUpper(source) : culture.TextInfo.ToLower(source);
        return ReferenceEquals(converted, source) || string.Equals(converted, source, StringComparison.Ordinal) ? this : new Stringlet(converted);
#endif
    }

#if NET8_0_OR_GREATER
    /// <summary>This view converted to the other case by <paramref name="culture"/>, known to differ from it.</summary>
    private Stringlet CaseConverted(CultureInfo culture, bool toUpper) =>
        new(string.Create(_length, (view: this, culture, toUpper), static (destination, state) =>
        {
            ReadOnlySpan<char> source = state.view.AsSpan();
#if !NET10_0_OR_GREATER
            if (ReferenceEquals(state.culture, CultureInfo.InvariantCulture))
            {
                // Invariant casing maps ASCII to ASCII: convert the ASCII run in one vectorized pass, and the rest, from
                // the first other character, by the culture. (.NET 10's own conversion is as fast.)
                OperationStatus status = state.toUpper
                    ? System.Text.Ascii.ToUpper(source, destination, out int done)
                    : System.Text.Ascii.ToLower(source, destination, out done);
                if (status == OperationStatus.Done) return;
                source = source.Slice(done);
                destination = destination.Slice(done);
                // Latin-1 and ASCII from here by table and bit, up to the first later character.
                int k = CaseLatin1Invariant(source, destination, state.toUpper);
                if (k == source.Length) return;
                source = source.Slice(k);
                destination = destination.Slice(k);
            }
#endif
            if (state.toUpper) source.ToUpper(destination, state.culture);
            else source.ToLower(destination, state.culture);
        }));

#endif
    /// <summary>
    /// Returns the characters of this view as a string, converted as <paramref name="casing"/> specifies, allocating at
    /// most one string. Returns <see cref="OriginalString"/> itself, without allocating, when this view covers the whole
    /// string and the conversion changes nothing. Returns <see cref="string.Empty"/> for the null state.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public string ToString(Casing casing)
    {
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged || _length == 0) return ToString();
        CultureInfo? culture = CasingCore.CultureOf(casing);
#if NET6_0_OR_GREATER
        int first = CasingCore.IndexOfFirstChange(AsSpan(), casing, culture);
#else
        // .NET Framework: read the view's string, not a portable span (change netframework-fast-path).
        int first = DictionaryHashing.RuntimeHashes
            ? CasingCore.IndexOfFirstChange(AsSpan(), casing, culture)
            : CasingCore.IndexOfFirstChange(_value!, _start, _length, casing, culture);
#endif
        if (first < 0) return ToString();
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        // .NET Framework: invariant casing of ASCII text, and ASCII casing, flip bits in place of a TextInfo call per
        // character (ADR 0004).
        if (!DictionaryHashing.RuntimeHashes && casing is not (Casing.Upper or Casing.Lower))
        {
            string? cased = CaseAsciiFramework(first, casing is Casing.UpperInvariant or Casing.UpperAscii, requireAscii: culture is not null);
            if (cased is not null) return cased;
        }
#endif
#if NET6_0_OR_GREATER
        return string.Create(_length, (view: this, first, casing, culture), static (destination, state) =>
            state.view.FillCased(destination, state.first, state.casing, state.culture));
#else
        string result = new('\0', _length);
        FillCased(MemoryMarshal.AsMemory(result.AsMemory()).Span, first, casing, culture);
        return result;
#endif
    }

    private void FillCased(Span<char> destination, int first, Casing casing, CultureInfo? culture)
    {
        ReadOnlySpan<char> source = AsSpan();
        source.Slice(0, first).CopyTo(destination);
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes)
        {
            CasingCore.Convert(_value!, _start + first, _length - first, destination.Slice(first), casing, culture);
            return;
        }
#endif
        CasingCore.Convert(source.Slice(first), destination.Slice(first), casing, culture);
    }

    /// <summary>Copies the characters of this view into <paramref name="destination"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short.</exception>
    public void CopyTo(Span<char> destination, Casing casing)
    {
        CasingCore.Validate(casing);
        if ((uint)_length > (uint)destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        CasingCore.Convert(AsSpan(), destination, casing, CasingCore.CultureOf(casing));
    }

    /// <summary>
    /// Copies the characters of this view into <paramref name="destination"/>, converted as <paramref name="casing"/>
    /// specifies, if it is long enough; otherwise returns false and leaves it unchanged.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public bool TryCopyTo(Span<char> destination, Casing casing)
    {
        CasingCore.Validate(casing);
        if ((uint)_length > (uint)destination.Length) return false;
        CasingCore.Convert(AsSpan(), destination, casing, CasingCore.CultureOf(casing));
        return true;
    }

    #endregion

    #region Normalization

    /// <summary>Indicates whether the view is in Unicode normalization form C.</summary>
    public bool IsNormalized() => IsNormalized(NormalizationForm.FormC);

    /// <summary>Indicates whether the view is in the given Unicode normalization form.</summary>
    public bool IsNormalized(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        if (IsAsciiView()) return true;
#if NET10_0_OR_GREATER
        return AsSpan().IsNormalized(normalizationForm); // no copy of the view
#else
        return ToString().IsNormalized(normalizationForm);
#endif
    }

    /// <summary>Returns the view in Unicode normalization form C. Returns this view when already normalized.</summary>
    public Stringlet Normalize() => Normalize(NormalizationForm.FormC);

    /// <summary>Returns the view in the given Unicode normalization form. Returns this view when already normalized.</summary>
    public Stringlet Normalize(NormalizationForm normalizationForm)
    {
        CheckNormalizationForm(normalizationForm);
        if (IsAsciiView()) return this;
        string source = ToString();
        string normalized = source.Normalize(normalizationForm);
        return ReferenceEquals(normalized, source) || string.Equals(normalized, source, StringComparison.Ordinal) ? this : new Stringlet(normalized);
    }

    private static void CheckNormalizationForm(NormalizationForm form)
    {
        if (form is not (NormalizationForm.FormC or NormalizationForm.FormD or NormalizationForm.FormKC or NormalizationForm.FormKD))
        {
            ThrowHelper.ThrowArgument("Invalid normalization form.", "normalizationForm");
        }
    }

    /// <summary>Whether every character of the view is ASCII, which every normalization form leaves as it is.</summary>
    private bool IsAsciiView()
    {
#if NET8_0_OR_GREATER
        return System.Text.Ascii.IsValid(AsSpan());
#else
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes)
        {
#if STRINGLET_UNSAFE
            return IsAsciiFramework();
#else
            string value = _value!;
            for (int i = _start, end = _start + _length; i < end; i++)
            {
                if (value[i] > 0x7F) return false;
            }
            return true;
#endif
        }
#endif
        foreach (char c in AsSpan())
        {
            if (c > 0x7F) return false;
        }
        return true;
#endif
    }

#if (NET8_0_OR_GREATER && !NET10_0_OR_GREATER) || (STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER)
    /// <summary>
    /// The invariant culture's upper and lower case of U+0080 to U+00FF, taken from the runtime's own conversion once, so
    /// they follow its globalization mode (ICU, NLS or invariant). Invariant casing maps each of these characters alone,
    /// whatever surrounds it.
    /// </summary>
    private static class LatinInvariantCasing
    {
        public static readonly char[] Upper = Create(toUpper: true);
        public static readonly char[] Lower = Create(toUpper: false);

        private static char[] Create(bool toUpper)
        {
            var source = new char[0x80];
            for (int k = 0; k < source.Length; k++) source[k] = (char)(0x80 + k);
            var cased = new char[0x80];
            ReadOnlySpan<char> range = source;
            if (toUpper) range.ToUpperInvariant(cased);
            else range.ToLowerInvariant(cased);
            return cased;
        }
    }
#endif

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
    /// <summary>
    /// <see cref="ToString(Casing)"/> on .NET Framework for ASCII casing, and for invariant casing when the text from
    /// <paramref name="first"/> on is ASCII (<paramref name="requireAscii"/>; returns null otherwise). Letters are
    /// flipped four at a time where four characters are ASCII. The fields are copied to locals and checked against
    /// their own string first, so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe string? CaseAsciiFramework(int first, bool upper, bool requireAscii)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)first > (uint)length) ThrowHelper.ThrowArgumentOutOfRange("this");
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL;
        fixed (char* chars = text)
        {
            char* source = chars + start;
            if (requireAscii)
            {
                int k = first;
                for (; k <= length - 8; k += 8)
                {
                    if (((*(ulong*)(source + k) | *(ulong*)(source + k + 4)) & HighBits) != 0) return null;
                }
                for (; k < length; k++)
                {
                    if (source[k] > 0x7F) return null;
                }
            }
            char lo = upper ? 'a' : 'A';
            ulong firstLanes = 0x0080_0080_0080_0080UL - lo * 0x0001_0001_0001_0001UL;
            ulong endLanes = 0x0080_0080_0080_0080UL - (lo + 26u) * 0x0001_0001_0001_0001UL;
            string result = new('\0', length);
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)first * sizeof(char));
                int i = first;
                for (; i <= length - 4; i += 4)
                {
                    ulong x = *(ulong*)(source + i);
                    if ((x & HighBits) == 0)
                    {
                        *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & 0x0080_0080_0080_0080UL) >> 2);
                    }
                    else
                    {
                        for (int j = i; j < i + 4; j++)
                        {
                            char c = source[j];
                            destination[j] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                        }
                    }
                }
                for (; i < length; i++)
                {
                    char c = source[i];
                    destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                }
            }
            return result;
        }
    }

    /// <summary>
    /// Invariant casing on .NET Framework of text that holds non-ASCII (<see cref="CaseAsciiFramework"/> returned null),
    /// from <paramref name="first"/> on: ASCII four at a time where it can, Latin-1 from
    /// <see cref="LatinInvariantCasing"/>, and the text from the first character past U+00FF on through the culture as
    /// one string. Returns null when nothing changed, or in the unexpected case that the culture changes that text's
    /// length. The fields are copied to locals and checked against their own string first.
    /// </summary>
    private unsafe string? CaseLatinInvariantFramework(int first, bool upper, CultureInfo invariant)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)first > (uint)length) ThrowHelper.ThrowArgumentOutOfRange("this");
        string result = new('\0', length);
        int i;
        fixed (char* chars = text)
        fixed (char* destination = result)
        {
            char* source = chars + start;
            Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)first * sizeof(char));
            i = CaseLatinFramework(source, destination, first, length, upper, latin: true);
        }
        if (i < length)
        {
            string piece = text.Substring(start + i, length - i);
            string rest = upper ? invariant.TextInfo.ToUpper(piece) : invariant.TextInfo.ToLower(piece);
            if (rest.Length != piece.Length) return null;
            fixed (char* restChars = rest)
            fixed (char* destination = result)
            {
                Buffer.MemoryCopy(restChars, destination + i, (long)(length - i) * sizeof(char), (long)rest.Length * sizeof(char));
            }
        }
        return string.CompareOrdinal(result, first, text, start + first, length - first) == 0 ? null : result;
    }

    /// <summary>
    /// The rest of <see cref="CaseAsciiFramework"/> from the first group holding a non-ASCII character at
    /// <paramref name="i"/>: ASCII four at a time where it can, Latin-1 from <see cref="LatinInvariantCasing"/> when
    /// <paramref name="latin"/> (else non-ASCII is copied as is). Returns where it stopped: <paramref name="length"/>,
    /// or the first character past U+00FF when <paramref name="latin"/>. The caller has checked the range.
    /// </summary>
    private static unsafe int CaseLatinFramework(char* source, char* destination, int i, int length, bool upper, bool latin)
    {
        const ulong HighBits = 0xFF80_FF80_FF80_FF80UL, LaneBits = 0x0080_0080_0080_0080UL;
        char lo = upper ? 'a' : 'A';
        ulong firstLanes = LaneBits - lo * 0x0001_0001_0001_0001UL;
        ulong endLanes = LaneBits - (lo + 26u) * 0x0001_0001_0001_0001UL;
        char[]? table = latin ? upper ? LatinInvariantCasing.Upper : LatinInvariantCasing.Lower : null;
        while (i < length)
        {
            // One character at a time through the group that stopped the lanes, or the last few characters.
            int end = Math.Min(i + 4, length);
            for (; i < end; i++)
            {
                char c = source[i];
                if (c < 0x80) destination[i] = (uint)(c - lo) <= 'z' - 'a' ? (char)(c ^ 0x20) : c;
                else if (table is null) destination[i] = c;
                else if (c <= 0xFF) destination[i] = table[c - 0x80];
                else return i;
            }
            for (; i <= length - 4; i += 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & HighBits) != 0) break;
                *(ulong*)(destination + i) = x ^ ((((x + firstLanes) ^ (x + endLanes)) & LaneBits) >> 2);
            }
        }
        return i;
    }

    /// <summary>
    /// <see cref="IsAsciiView"/> on .NET Framework: eight characters at a time, as two 64-bit reads. The fields are
    /// copied to locals and checked against their own string first, so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe bool IsAsciiFramework()
    {
        string? text = _value;
        int start = _start, length = _length;
        if (length == 0) return true;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange("this");
        fixed (char* chars = text)
        {
            char* c = chars + start;
            int i = 0;
            for (; i <= length - 8; i += 8)
            {
                if (((*(ulong*)(c + i) | *(ulong*)(c + i + 4)) & 0xFF80_FF80_FF80_FF80UL) != 0) return false;
            }
            for (; i < length; i++)
            {
                if (c[i] > 0x7F) return false;
            }
        }
        return true;
    }
#endif

    #endregion

    #region Copying

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> into <paramref name="destination"/>.</summary>
    public void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
    {
        if (destination is null) ThrowHelper.ThrowArgumentNull(nameof(destination));
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        if (sourceIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex));
        if (count > _length - sourceIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex));
        if (destinationIndex > destination.Length - count || destinationIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(destinationIndex));
        AsSpan().Slice(sourceIndex, count).CopyTo(destination.AsSpan(destinationIndex));
    }

    /// <summary>Copies the characters of this view into <paramref name="destination"/>.</summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short.</exception>
    public void CopyTo(Span<char> destination)
    {
        if ((uint)_length > (uint)destination.Length) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        AsSpan().CopyTo(destination);
    }

    /// <summary>Copies the characters of this view into <paramref name="destination"/> if it is long enough.</summary>
    public bool TryCopyTo(Span<char> destination) => AsSpan().TryCopyTo(destination);

    /// <summary>Copies the characters of this view into a new array.</summary>
    public char[] ToCharArray()
    {
        if (_length == 0) return Array.Empty<char>();
#if !NET6_0_OR_GREATER
        // .NET Framework: string's own copy of the view's range (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes) return _value!.ToCharArray(_start, _length);
#endif
        return AsSpan().ToArray();
    }

    /// <summary>Copies a region of this view into a new array.</summary>
    public char[] ToCharArray(int startIndex, int length)
    {
        if (startIndex < 0 || startIndex > _length || startIndex > _length - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if (length <= 0)
        {
            if (length == 0) return Array.Empty<char>();
            ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        }
        return AsSpan().Slice(startIndex, length).ToArray();
    }

    /// <summary>
    /// Returns a reference to the first character of this view (or to the terminator or following character when empty),
    /// enabling <c>fixed (char* p = stringlet)</c>. Returns a null reference for the null state.
    /// </summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public ref readonly char GetPinnableReference()
    {
        if (_value is null) return ref MemoryMarshal.GetReference(default(ReadOnlySpan<char>));
        return ref MemoryMarshal.GetReference(_value.AsSpan(_start));
    }

    #endregion

    #region Concatenation operators

    /// <summary>Concatenates two views into a new view.</summary>
    public static Stringlet operator +(Stringlet left, Stringlet right) => Concat(left, right);

    /// <summary>Concatenates a view and a string into a new view.</summary>
    public static Stringlet operator +(Stringlet left, string? right) => Concat(left, new Stringlet(right));

    /// <summary>Concatenates a string and a view into a new view.</summary>
    public static Stringlet operator +(string? left, Stringlet right) => Concat(new Stringlet(left), right);

    #endregion
}
