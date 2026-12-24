using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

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

#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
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
