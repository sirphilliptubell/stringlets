using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace Stringlets;

/// <summary>
/// A stack-only string builder for hot paths: it builds text in a caller-provided buffer (usually
/// <c>stackalloc</c>) and continues in pooled arrays when that fills up. It mirrors <see cref="StringletBuilder"/>'s
/// append and edit members, copying everything it is given.
/// </summary>
/// <remarks>
/// Call <see cref="Dispose"/> when done (in a <c>finally</c>) to return pooled arrays. Don't declare it with
/// <c>using</c>: a <c>using</c> variable is read-only, so appends would go to a copy. Mutating members return
/// <see langword="void"/> rather than the builder, because a returned copy of a struct would not see later changes.
/// </remarks>
/// <example>
/// <code>
/// var builder = new ValueStringletBuilder(stackalloc char[64]);
/// builder.Append("id=");
/// builder.Append(42);
/// Console.WriteLine(builder.ToString()); // id=42
/// builder.Dispose();
/// </code>
/// </example>
#if STRINGLET_UNSAFE && NET5_0_OR_GREATER
// Stack buffers here are only read where they were written, so they needn't be zeroed first (ADR 0004).
[System.Runtime.CompilerServices.SkipLocalsInit]
#endif
public ref struct ValueStringletBuilder
{
    private char[]? _rented;
    private Span<char> _chars;
    private int _pos;

    /// <summary>Creates a builder that starts in <paramref name="initialBuffer"/>.</summary>
    public ValueStringletBuilder(Span<char> initialBuffer)
    {
        _rented = null;
        _chars = initialBuffer;
        _pos = 0;
    }

    /// <summary>Creates a builder that starts in a pooled array of at least <paramref name="initialCapacity"/> characters.</summary>
    public ValueStringletBuilder(int initialCapacity)
    {
        if (initialCapacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(initialCapacity), "Non-negative number required.");
        _rented = initialCapacity == 0 ? null : ArrayPool<char>.Shared.Rent(initialCapacity);
        _chars = _rented;
        _pos = 0;
    }

    #region Properties

    /// <summary>Gets or sets the length of the text. Shortening truncates; lengthening appends <c>'\0'</c> characters.</summary>
    public int Length
    {
        readonly get => _pos;
        set
        {
            if (value < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(value), "Length cannot be less than zero.");
            if (value > _pos)
            {
                int delta = value - _pos;
                EnsureFree(delta);
                _chars.Slice(_pos, delta).Clear();
            }
            _pos = value;
        }
    }

    /// <summary>Gets the number of characters the current buffer holds.</summary>
    public readonly int Capacity => _chars.Length;

    /// <summary>Ensures the buffer holds at least <paramref name="capacity"/> characters, and returns <see cref="Capacity"/>.</summary>
    public int EnsureCapacity(int capacity)
    {
        if (capacity < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(capacity), "Capacity must be positive.");
        if (capacity > _chars.Length) Grow(capacity - _pos);
        return _chars.Length;
    }

    /// <summary>Gets or sets the character at <paramref name="index"/>.</summary>
    [IndexerName("Chars")]
    public char this[int index]
    {
        readonly get
        {
            if ((uint)index >= (uint)_pos) ThrowHelper.ThrowIndexOutOfRange();
            return _chars[index];
        }
        set
        {
            if ((uint)index >= (uint)_pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than the size of the collection.");
            _chars[index] = value;
        }
    }

    /// <summary>Returns the text. Valid until the builder is next modified or disposed.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("abc");
    /// Console.WriteLine(builder.AsSpan(1).ToString()); // bc
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly ReadOnlySpan<char> AsSpan() => _chars.Slice(0, _pos);

    /// <summary>Returns the text from <paramref name="start"/>. Valid until the builder is next modified or disposed.</summary>
    public readonly ReadOnlySpan<char> AsSpan(int start) => _chars.Slice(start, _pos - start);

    /// <summary>Returns part of the text. Valid until the builder is next modified or disposed.</summary>
    public readonly ReadOnlySpan<char> AsSpan(int start, int length)
    {
        if ((uint)start > (uint)_pos || (uint)length > (uint)(_pos - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        return _chars.Slice(start, length);
    }

    #endregion

    #region Results

    /// <summary>Returns the text as a new string.</summary>
    public override readonly string ToString() => StringFactory.FromSpan(_chars.Slice(0, _pos));

    /// <summary>Returns the number of bytes the text encodes to in UTF-8 (an unpaired surrogate counts as U+FFFD).</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("hé");
    /// Console.WriteLine(builder.GetUtf8ByteCount()); // 3
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly int GetUtf8ByteCount() => Utf8Core.GetByteCount(_chars.Slice(0, _pos));

    /// <summary>
    /// Encodes the text as UTF-8 into <paramref name="destination"/> if it fits; otherwise returns false, sets
    /// <paramref name="bytesWritten"/> to 0 and leaves the destination unchanged.
    /// </summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("hé");
    /// Console.WriteLine(builder.TryEncodeToUtf8(new byte[2], out int written)); // False
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly bool TryEncodeToUtf8(scoped Span<byte> destination, out int bytesWritten) =>
        Utf8Core.TryEncode(_chars.Slice(0, _pos), destination, out bytesWritten);

    /// <summary>Encodes the text as UTF-8 into <paramref name="destination"/> and returns the number of bytes written.</summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short; it is left unchanged.</exception>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("hé");
    /// Console.WriteLine(builder.EncodeToUtf8(new byte[8])); // 3
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly int EncodeToUtf8(scoped Span<byte> destination)
    {
        if (!Utf8Core.TryEncode(_chars.Slice(0, _pos), destination, out int written)) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        return written;
    }

    /// <summary>Encodes the text as UTF-8 into a new array of exactly the right size.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("hé");
    /// Console.WriteLine(builder.ToUtf8Bytes().Length); // 3
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly byte[] ToUtf8Bytes() => Utf8Core.ToArray(_chars.Slice(0, _pos));

    /// <summary>Returns <paramref name="length"/> characters starting at <paramref name="startIndex"/> as a new string.</summary>
    public readonly string ToString(int startIndex, int length)
    {
        CheckRange(startIndex, length);
        return StringFactory.FromSpan(_chars.Slice(startIndex, length));
    }

    /// <summary>Returns the text as a <see cref="Stringlet"/> over a new string.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[16]);
    /// builder.Append("abc");
    /// Stringlet text = builder.ToStringlet();
    /// builder.Dispose();
    /// Console.WriteLine(text); // abc
    /// </code>
    /// </example>
    public readonly Stringlet ToStringlet() => new(ToString());

    /// <summary>Returns part of the text as a <see cref="Stringlet"/> over a new string.</summary>
    public readonly Stringlet ToStringlet(int startIndex, int length) => new(ToString(startIndex, length));

    /// <summary>Copies the text to <paramref name="destination"/> if it fits.</summary>
    public readonly bool TryCopyTo(scoped Span<char> destination, out int charsWritten)
    {
        if (_chars.Slice(0, _pos).TryCopyTo(destination))
        {
            charsWritten = _pos;
            return true;
        }
        charsWritten = 0;
        return false;
    }

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> to <paramref name="destination"/>.</summary>
    public readonly void CopyTo(int sourceIndex, scoped Span<char> destination, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Count cannot be less than zero.");
        if ((uint)sourceIndex > (uint)_pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(sourceIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        if (sourceIndex > _pos - count) ThrowHelper.ThrowArgument("Source string was not long enough. Check sourceIndex and count.");
        if (destination.Length < count) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        _chars.Slice(sourceIndex, count).CopyTo(destination);
    }

    /// <summary>Copies <paramref name="count"/> characters starting at <paramref name="sourceIndex"/> into <paramref name="destination"/>.</summary>
    public readonly void CopyTo(int sourceIndex, char[] destination, int destinationIndex, int count)
    {
        if (destination is null) ThrowHelper.ThrowArgumentNull(nameof(destination));
        if (destinationIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(destinationIndex), "'destinationIndex' must be non-negative.");
        if (destinationIndex > destination.Length - count) ThrowHelper.ThrowArgument("Either offset did not refer to a position in the string, or there is an insufficient length of destination character array.");
        CopyTo(sourceIndex, new Span<char>(destination, destinationIndex, destination.Length - destinationIndex), count);
    }

    /// <summary>Determines whether the text equals <paramref name="span"/>.</summary>
    public readonly bool Equals(scoped ReadOnlySpan<char> span) => _chars.Slice(0, _pos).SequenceEqual(span);

    /// <summary>
    /// Returns whether the text equals <paramref name="value"/>, compared with <paramref name="comparisonType"/>
    /// (Ordinal or OrdinalIgnoreCase). A null-state <paramref name="value"/> is equal to no text.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly bool Equals(Stringlet value, StringComparison comparisonType)
    {
        Stringlet.CheckOrdinalComparison(comparisonType);
        return !value.IsNull && TextSearch.Equal(_chars.Slice(0, _pos), value.AsSpan(), comparisonType);
    }

    #endregion

    #region Searching (additions beyond StringBuilder: ordinal by default, Ordinal and OrdinalIgnoreCase only)

    /// <summary>Returns whether the text contains <paramref name="value"/>.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[32]);
    /// builder.Append("Hello, World");
    /// Console.WriteLine(builder.Contains("world", StringComparison.OrdinalIgnoreCase)); // True
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly bool Contains(char value) => _chars.Slice(0, _pos).IndexOf(value) >= 0;

    /// <summary>Returns whether the text contains <paramref name="value"/> (ordinal).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public readonly bool Contains(Stringlet value) => IndexOf(value, 0, StringComparison.Ordinal) >= 0;

    /// <summary>Returns whether the text contains <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly bool Contains(Stringlet value, StringComparison comparisonType) => IndexOf(value, 0, comparisonType) >= 0;

    /// <summary>Returns the index of the first <paramref name="value"/> in the text, or -1.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[32]);
    /// builder.Append("Hello, World");
    /// Console.WriteLine(builder.IndexOf("WORLD", StringComparison.OrdinalIgnoreCase)); // 7
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly int IndexOf(char value) => _chars.Slice(0, _pos).IndexOf(value);

    /// <summary>Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/>, or -1.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int IndexOf(char value, int startIndex) => TextSearch.IndexOf(_chars.Slice(0, _pos), value, startIndex);

    /// <summary>Returns the index of the first <paramref name="value"/> in the text (ordinal, unlike <c>string.IndexOf(string)</c>), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public readonly int IndexOf(Stringlet value) => IndexOf(value, 0, StringComparison.Ordinal);

    /// <summary>Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/> (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int IndexOf(Stringlet value, int startIndex) => IndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the first <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly int IndexOf(Stringlet value, StringComparison comparisonType) => IndexOf(value, 0, comparisonType);

    /// <summary>Returns the index of the first <paramref name="value"/> at or after <paramref name="startIndex"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int IndexOf(Stringlet value, int startIndex, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return TextSearch.IndexOf(_chars.Slice(0, _pos), value.AsSpan(), startIndex, comparisonType);
    }

    /// <summary>Returns the index of the last <paramref name="value"/> in the text, or -1.</summary>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[32]);
    /// builder.Append("Hello, World");
    /// Console.WriteLine(builder.LastIndexOf('o')); // 8
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly int LastIndexOf(char value) => _chars.Slice(0, _pos).LastIndexOf(value);

    /// <summary>Returns the index of the last <paramref name="value"/> at or before <paramref name="startIndex"/>, or -1.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int LastIndexOf(char value, int startIndex) => TextSearch.LastIndexOf(_chars.Slice(0, _pos), value, startIndex);

    /// <summary>Returns the index of the last <paramref name="value"/> in the text (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    public readonly int LastIndexOf(Stringlet value) => LastIndexOf(value, _pos - 1, StringComparison.Ordinal);

    /// <summary>Returns the index of the last <paramref name="value"/> at or before <paramref name="startIndex"/> (ordinal), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int LastIndexOf(Stringlet value, int startIndex) => LastIndexOf(value, startIndex, StringComparison.Ordinal);

    /// <summary>Returns the index of the last <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly int LastIndexOf(Stringlet value, StringComparison comparisonType) => LastIndexOf(value, _pos - 1, comparisonType);

    /// <summary>Returns the index of the last <paramref name="value"/> lying entirely at or before <paramref name="startIndex"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase), or -1.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside the text.</exception>
    public readonly int LastIndexOf(Stringlet value, int startIndex, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return TextSearch.LastIndexOf(_chars.Slice(0, _pos), value.AsSpan(), startIndex, comparisonType);
    }

    /// <summary>Returns whether the text starts with <paramref name="value"/> (ordinal, unlike <c>string.StartsWith(string)</c>).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[32]);
    /// builder.Append("Hello, World");
    /// Console.WriteLine(builder.StartsWith("HELLO", StringComparison.OrdinalIgnoreCase)); // True
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly bool StartsWith(Stringlet value) => StartsWith(value, StringComparison.Ordinal);

    /// <summary>Returns whether the text starts with <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly bool StartsWith(Stringlet value, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return value.Length <= _pos && TextSearch.Equal(_chars.Slice(0, value.Length), value.AsSpan(), comparisonType);
    }

    /// <summary>Returns whether the text ends with <paramref name="value"/> (ordinal, unlike <c>string.EndsWith(string)</c>).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <example>
    /// <code>
    /// var builder = new ValueStringletBuilder(stackalloc char[32]);
    /// builder.Append("Hello, World");
    /// Console.WriteLine(builder.EndsWith("World")); // True
    /// builder.Dispose();
    /// </code>
    /// </example>
    public readonly bool EndsWith(Stringlet value) => EndsWith(value, StringComparison.Ordinal);

    /// <summary>Returns whether the text ends with <paramref name="value"/>, compared with <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public readonly bool EndsWith(Stringlet value, StringComparison comparisonType)
    {
        CheckSearch(value, comparisonType);
        return value.Length <= _pos && TextSearch.Equal(_chars.Slice(_pos - value.Length, value.Length), value.AsSpan(), comparisonType);
    }

    private static void CheckSearch(Stringlet value, StringComparison comparisonType)
    {
        if (value.IsNull) ThrowHelper.ThrowArgumentNull(nameof(value));
        Stringlet.CheckOrdinalComparison(comparisonType);
    }

    #endregion

    #region Lifetime

    /// <summary>Removes all text, keeping the current buffer.</summary>
    public void Clear() => _pos = 0;

    /// <summary>Returns the pooled array, if any. The builder is empty afterwards and can be reused.</summary>
    public void Dispose()
    {
        char[]? toReturn = _rented;
        this = default;
        if (toReturn is not null) ArrayPool<char>.Shared.Return(toReturn);
    }

    #endregion

    #region Appends

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(string? value)
    {
        if (value is not null) AppendSpan(value.AsSpan());
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(Stringlet value) => AppendSpan(value.AsSpan());

    /// <summary>Appends <paramref name="value"/> converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public void Append(string? value, Casing casing) => AppendCased(value.AsSpan(), casing);

    /// <summary>Appends <paramref name="value"/> converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public void Append(Stringlet value, Casing casing) => AppendCased(value.AsSpan(), casing);

    private void AppendCased(ReadOnlySpan<char> value, Casing casing)
    {
        CasingCore.Validate(casing);
        if (value.IsEmpty) return;
        if (casing == Casing.Unchanged)
        {
            AppendSpan(value);
            return;
        }
        EnsureFree(value.Length);
        CasingCore.Convert(value, _chars.Slice(_pos, value.Length), casing, CasingCore.CultureOf(casing));
        _pos += value.Length;
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public void Append(string? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return;
        if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendSpan(value.AsSpan(startIndex, count));
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public void Append(Stringlet value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value.IsNull)
        {
            if (startIndex == 0 && count == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return;
        if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendSpan(value.AsSpan().Slice(startIndex, count));
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(char[]? value)
    {
        if (value is not null) AppendSpan(value);
    }

    /// <summary>Appends <paramref name="charCount"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public void Append(char[]? value, int startIndex, int charCount)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (charCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && charCount == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (charCount > value.Length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendSpan(value.AsSpan(startIndex, charCount));
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(scoped ReadOnlySpan<char> value) => AppendSpan(value);

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(ReadOnlyMemory<char> value) => AppendSpan(value.Span);

    /// <summary>Appends <paramref name="value"/>'s text.</summary>
    public void Append(StringBuilder? value)
    {
        if (value is not null) AppendStringBuilder(value, 0, value.Length);
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public void Append(StringBuilder? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return;
        if (count > value.Length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendStringBuilder(value, startIndex, count);
    }

    /// <summary>Appends <paramref name="value"/>'s text.</summary>
    public void Append(StringletBuilder? value)
    {
        if (value is null) return;
        Append(value, 0, value.Length);
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public void Append(StringletBuilder? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return;
        if (count > value.Length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        EnsureFree(count);
        value.CopyTo(startIndex, _chars.Slice(_pos), count);
        _pos += count;
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public void Append(char value)
    {
        if ((uint)_pos < (uint)_chars.Length)
        {
            _chars[_pos++] = value;
            return;
        }
        Grow(1);
        _chars[_pos++] = value;
    }

    /// <summary>Appends <paramref name="repeatCount"/> copies of <paramref name="value"/>.</summary>
    public void Append(char value, int repeatCount)
    {
        if (repeatCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(repeatCount), "Count cannot be less than zero.");
        if (repeatCount == 0) return;
        EnsureFree(repeatCount);
        _chars.Slice(_pos, repeatCount).Fill(value);
        _pos += repeatCount;
    }

    /// <summary>Appends the default line terminator.</summary>
    public void AppendLine() => Append(Environment.NewLine);

    /// <summary>Appends <paramref name="value"/> and the default line terminator.</summary>
    public void AppendLine(string? value)
    {
        Append(value);
        Append(Environment.NewLine);
    }

    /// <summary>Appends <paramref name="value"/> and the default line terminator.</summary>
    public void AppendLine(Stringlet value)
    {
        Append(value);
        Append(Environment.NewLine);
    }

    /// <summary>Appends <c>"True"</c> or <c>"False"</c>.</summary>
    public void Append(bool value) => Append(value ? bool.TrueString : bool.FalseString);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(sbyte value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(byte value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(short value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(ushort value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(int value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(uint value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(long value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(ulong value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(float value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(double value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public void Append(decimal value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/> (nothing when it is null).</summary>
    public void Append(object? value)
    {
        if (value is null) return;
        if (value is Stringlet s) Append(s);
        else Append(value.ToString());
    }

#if NET6_0_OR_GREATER
    private void AppendNumber<T>(T value) where T : ISpanFormattable => AppendSpanFormattable(value, default, null);

    private void AppendSpanFormattable<T>(T value, scoped ReadOnlySpan<char> format, IFormatProvider? provider) where T : ISpanFormattable
    {
        int written;
        while (!value.TryFormat(_chars.Slice(_pos), out written, format, provider)) Grow(Math.Max(32, _chars.Length - _pos + 1));
        _pos += written;
    }
#else
    private void AppendNumber<T>(T value) where T : IFormattable => Append(value.ToString(null, null));
#endif

    #endregion

    #region AppendJoin and AppendFormat

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params ReadOnlySpan<object?> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin<T>(string? separator, IEnumerable<T> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params ReadOnlySpan<string?> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(string? separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(stackalloc char[] { separator }, (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params ReadOnlySpan<object?> values) => AppendJoinCore(stackalloc char[] { separator }, values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin<T>(char separator, IEnumerable<T> values) => AppendJoinCore(stackalloc char[] { separator }, values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(stackalloc char[] { separator }, (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params ReadOnlySpan<string?> values) => AppendJoinCore(stackalloc char[] { separator }, values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(stackalloc char[] { separator }, (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(char separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(stackalloc char[] { separator }, values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params ReadOnlySpan<object?> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin<T>(Stringlet separator, IEnumerable<T> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params ReadOnlySpan<string?> values) => AppendJoinCore(separator.AsSpan(), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        AppendJoinCore(separator.AsSpan(), (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public void AppendJoin(Stringlet separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(separator.AsSpan(), values);

    private void AppendJoinCore<T>(scoped ReadOnlySpan<char> separator, scoped ReadOnlySpan<T> values)
    {
        if (values.IsEmpty) return;
        AppendJoinValue(values[0]);
        for (int i = 1; i < values.Length; i++)
        {
            AppendSpan(separator);
            AppendJoinValue(values[i]);
        }
    }

    private void AppendJoinCore<T>(scoped ReadOnlySpan<char> separator, IEnumerable<T> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        using IEnumerator<T> e = values.GetEnumerator();
        if (!e.MoveNext()) return;
        AppendJoinValue(e.Current);
        while (e.MoveNext())
        {
            AppendSpan(separator);
            AppendJoinValue(e.Current);
        }
    }

    private void AppendJoinValue<T>(T value)
    {
        if (typeof(T) == typeof(Stringlet)) Append((Stringlet)(object)value!); // the JIT removes the box for T == Stringlet
        else if (value is null) return;
        else if (value is string s) Append(s);
        else if (value is Stringlet boxed) Append(boxed);
        else Append(value.ToString());
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object)"/>.</summary>
    public void AppendFormat(string format, object? arg0)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(format, arg0); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object)"/>.</summary>
    public void AppendFormat(string format, object? arg0, object? arg1)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(format, arg0, arg1); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object, object)"/>.</summary>
    public void AppendFormat(string format, object? arg0, object? arg1, object? arg2)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(format, arg0, arg1, arg2); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object[])"/>.</summary>
    public void AppendFormat(string format, params object?[] args)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(format, args); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public void AppendFormat(string format, params ReadOnlySpan<object?> args) => AppendFormat(null, format, args);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, string format, object? arg0)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, string format, object? arg0, object? arg1)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0, arg1); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, string format, object? arg0, object? arg1, object? arg2)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0, arg1, arg2); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object[])"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, string format, params object?[] args)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, args); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public void AppendFormat(IFormatProvider? provider, string format, params ReadOnlySpan<object?> args)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
#if NET9_0_OR_GREATER
        try { sb.AppendFormat(provider, format, args); }
#else
        try { sb.AppendFormat(provider, format, args.ToArray()); }
#endif
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object)"/>.</summary>
    public void AppendFormat(Stringlet format, object? arg0) => AppendFormat(FormatString(format), arg0);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object)"/>.</summary>
    public void AppendFormat(Stringlet format, object? arg0, object? arg1) => AppendFormat(FormatString(format), arg0, arg1);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object, object)"/>.</summary>
    public void AppendFormat(Stringlet format, object? arg0, object? arg1, object? arg2) => AppendFormat(FormatString(format), arg0, arg1, arg2);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object[])"/>.</summary>
    public void AppendFormat(Stringlet format, params object?[] args) => AppendFormat(FormatString(format), args);

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public void AppendFormat(Stringlet format, params ReadOnlySpan<object?> args) => AppendFormat(null, FormatString(format), args);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0) => AppendFormat(provider, FormatString(format), arg0);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1) => AppendFormat(provider, FormatString(format), arg0, arg1);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object, object)"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1, object? arg2) => AppendFormat(provider, FormatString(format), arg0, arg1, arg2);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object[])"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, Stringlet format, params object?[] args) => AppendFormat(provider, FormatString(format), args);

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public void AppendFormat(IFormatProvider? provider, Stringlet format, params ReadOnlySpan<object?> args) => AppendFormat(provider, FormatString(format), args);

#if NET8_0_OR_GREATER
    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0}(IFormatProvider, CompositeFormat, TArg0)"/>.</summary>
    public void AppendFormat<TArg0>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0, TArg1}(IFormatProvider, CompositeFormat, TArg0, TArg1)"/>.</summary>
    public void AppendFormat<TArg0, TArg1>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0, arg1); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0, TArg1, TArg2}(IFormatProvider, CompositeFormat, TArg0, TArg1, TArg2)"/>.</summary>
    public void AppendFormat<TArg0, TArg1, TArg2>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1, TArg2 arg2)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, arg0, arg1, arg2); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, CompositeFormat, object[])"/>.</summary>
    public void AppendFormat(IFormatProvider? provider, CompositeFormat format, params object?[] args)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try { sb.AppendFormat(provider, format, args); }
        finally { TakeScratch(sb); }
    }

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, CompositeFormat, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public void AppendFormat(IFormatProvider? provider, CompositeFormat format, params ReadOnlySpan<object?> args)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
#if NET9_0_OR_GREATER
        try { sb.AppendFormat(provider, format, args); }
#else
        try { sb.AppendFormat(provider, format, args.ToArray()); }
#endif
        finally { TakeScratch(sb); }
    }
#endif

    private static string FormatString(Stringlet format)
    {
        if (format.IsNull) ThrowHelper.ThrowArgumentNull(nameof(format));
        return format.ToString();
    }

    /// <summary>Copies the scratch builder's text (including text written before a format error) and releases it.</summary>
    private void TakeScratch(StringBuilder sb)
    {
        AppendStringBuilder(sb, 0, sb.Length);
        ScratchStringBuilder.Release(sb);
    }

    #endregion

    #region Insert, Remove and Replace

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, string? value)
    {
        CheckInsertIndex(index);
        if (value is not null) InsertSpan(index, value.AsSpan());
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, Stringlet value)
    {
        CheckInsertIndex(index);
        InsertSpan(index, value.AsSpan());
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public void Insert(int index, string? value, Casing casing) => InsertCased(index, value.AsSpan(), casing);

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>, converted as <paramref name="casing"/> specifies.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public void Insert(int index, Stringlet value, Casing casing) => InsertCased(index, value.AsSpan(), casing);

    private void InsertCased(int index, ReadOnlySpan<char> value, Casing casing)
    {
        CheckInsertIndex(index);
        CasingCore.Validate(casing);
        if (value.IsEmpty) return;
        // A string's characters never live in this builder's buffer, so the gap can be written directly.
        if (casing == Casing.Unchanged) value.CopyTo(OpenGap(index, value.Length));
        else CasingCore.Convert(value, OpenGap(index, value.Length), casing, CasingCore.CultureOf(casing));
    }

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, string? value, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Non-negative number required.");
        CheckInsertIndex(index);
        if (value is null || value.Length == 0 || count == 0) return;
        InsertRepeated(index, value.AsSpan(), count);
    }

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, Stringlet value, int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Non-negative number required.");
        CheckInsertIndex(index);
        if (value.Length == 0 || count == 0) return;
        InsertRepeated(index, value.AsSpan(), count);
    }

    private void InsertRepeated(int index, scoped ReadOnlySpan<char> value, int count)
    {
        long total = (long)value.Length * count;
        if (total > int.MaxValue - _pos) ThrowHelper.ThrowOutOfMemory();
        int n = (int)total;
        Span<char> gap = OpenGap(index, n);
        for (int i = 0; i < count; i++) value.CopyTo(gap.Slice(i * value.Length));
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, char value)
    {
        CheckInsertIndex(index);
        OpenGap(index, 1)[0] = value;
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, char[]? value)
    {
        CheckInsertIndex(index);
        if (value is not null) InsertSpan(index, value);
    }

    /// <summary>Inserts <paramref name="charCount"/> characters of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, char[]? value, int startIndex, int charCount)
    {
        CheckInsertIndex(index);
        if (value is null)
        {
            if (startIndex == 0 && charCount == 0) return;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (charCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Value must be positive.");
        if (startIndex > value.Length - charCount) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        InsertSpan(index, value.AsSpan(startIndex, charCount));
    }

    /// <summary>Inserts <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, scoped ReadOnlySpan<char> value)
    {
        CheckInsertIndex(index);
        InsertSpan(index, value);
    }

    /// <summary>Inserts <c>"True"</c> or <c>"False"</c> at <paramref name="index"/>.</summary>
    public void Insert(int index, bool value) => Insert(index, value ? bool.TrueString : bool.FalseString);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, sbyte value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, byte value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, short value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, ushort value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, int value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, uint value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, long value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, ulong value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, float value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, double value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/>.</summary>
    public void Insert(int index, decimal value) => InsertNumber(index, value);

    /// <summary>Inserts the text of <paramref name="value"/> at <paramref name="index"/> (nothing when it is null).</summary>
    public void Insert(int index, object? value)
    {
        if (value is null) return;
        if (value is Stringlet s) Insert(index, s);
        else Insert(index, value.ToString());
    }

    private void InsertNumber<T>(int index, T value) where T : IFormattable
    {
        CheckInsertIndex(index);
#if NET6_0_OR_GREATER
        if (value is ISpanFormattable)
        {
            Span<char> buffer = stackalloc char[64];
            if (((ISpanFormattable)value).TryFormat(buffer, out int written, default, null))
            {
                InsertSpan(index, buffer.Slice(0, written));
                return;
            }
        }
#endif
        InsertSpan(index, value.ToString(null, null).AsSpan());
    }

    private void InsertSpan(int index, scoped ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return;
        // The value may be part of this builder's own buffer, which OpenGap moves; copy it first when it overlaps.
        if (value.Overlaps(_chars))
        {
            int length = value.Length;
            char[] copy = ArrayPool<char>.Shared.Rent(length);
            value.CopyTo(copy);
            copy.AsSpan(0, length).CopyTo(OpenGap(index, length));
            ArrayPool<char>.Shared.Return(copy);
            return;
        }
        value.CopyTo(OpenGap(index, value.Length));
    }

    /// <summary>Moves the text after <paramref name="index"/> right by <paramref name="count"/> and returns the gap.</summary>
    private Span<char> OpenGap(int index, int count)
    {
        EnsureFree(count);
        _chars.Slice(index, _pos - index).CopyTo(_chars.Slice(index + count));
        _pos += count;
        return _chars.Slice(index, count);
    }

    private readonly void CheckInsertIndex(int index)
    {
        if ((uint)index > (uint)_pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
    }

    /// <summary>Removes <paramref name="length"/> characters starting at <paramref name="startIndex"/>.</summary>
    public void Remove(int startIndex, int length)
    {
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Length cannot be less than zero.");
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (length > _pos - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index was out of range. Must be non-negative and less than the size of the collection.");
        _chars.Slice(startIndex + length, _pos - startIndex - length).CopyTo(_chars.Slice(startIndex));
        _pos -= length;
    }

    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/>.</summary>
    public void Replace(char oldChar, char newChar) => Replace(oldChar, newChar, 0, _pos);

    /// <summary>Replaces every <paramref name="oldChar"/> with <paramref name="newChar"/> within a range.</summary>
    public void Replace(char oldChar, char newChar, int startIndex, int count)
    {
        CheckReplaceRange(startIndex, count);
        Span<char> span = _chars.Slice(startIndex, count);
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

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public void Replace(string oldValue, string? newValue) => Replace(oldValue, newValue, 0, _pos);

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public void Replace(string oldValue, string? newValue, int startIndex, int count)
    {
        if (oldValue is null) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        Replace(oldValue.AsSpan(), newValue.AsSpan(), startIndex, count);
    }

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public void Replace(Stringlet oldValue, Stringlet newValue) => Replace(oldValue, newValue, 0, _pos);

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range.</summary>
    // A mixed string/Stringlet call converts to both Stringlet and ReadOnlySpan<char>; prefer the text overloads.
    [OverloadResolutionPriority(1)]
    public void Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count)
    {
        if (oldValue.IsNull) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        Replace(oldValue.AsSpan(), newValue.AsSpan(), startIndex, count);
    }

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>.</summary>
    public void Replace(scoped ReadOnlySpan<char> oldValue, scoped ReadOnlySpan<char> newValue) => Replace(oldValue, newValue, 0, _pos);

    /// <summary>Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range.</summary>
    public void Replace(scoped ReadOnlySpan<char> oldValue, scoped ReadOnlySpan<char> newValue, int startIndex, int count) =>
        ReplaceCore(oldValue, newValue, startIndex, count, StringComparison.Ordinal);

    /// <summary>
    /// Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/>, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase). An empty <paramref name="newValue"/> removes the matches.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    public void Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType) =>
        Replace(oldValue, newValue, 0, _pos, comparisonType);

    /// <summary>
    /// Replaces every <paramref name="oldValue"/> with <paramref name="newValue"/> within a range, compared with
    /// <paramref name="comparisonType"/> (Ordinal or OrdinalIgnoreCase).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="oldValue"/> is the null state.</exception>
    /// <exception cref="ArgumentException"><paramref name="oldValue"/> is empty, or <paramref name="comparisonType"/> is not Ordinal or OrdinalIgnoreCase.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The range is outside the text.</exception>
    public void Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count, StringComparison comparisonType)
    {
        if (oldValue.IsNull) ThrowHelper.ThrowArgumentNull(nameof(oldValue));
        Stringlet.CheckOrdinalComparison(comparisonType);
        ReplaceCore(oldValue.AsSpan(), newValue.AsSpan(), startIndex, count, comparisonType);
    }

    private void ReplaceCore(scoped ReadOnlySpan<char> oldValue, scoped ReadOnlySpan<char> newValue, int startIndex, int count, StringComparison comparison)
    {
        if (oldValue.IsEmpty) ThrowHelper.ThrowArgument("The value cannot be an empty string.", nameof(oldValue));
        CheckReplaceRange(startIndex, count);
        // Under Ordinal and OrdinalIgnoreCase a match is always oldValue.Length characters long.
        int first = TextSearch.Find(_chars.Slice(startIndex, count), oldValue, comparison);
        if (first < 0) return;

        // Move the range, the tail and the replacement aside, then write the result back.
        int tail = _pos - startIndex - count;
        char[] saved = ArrayPool<char>.Shared.Rent(count + tail + newValue.Length);
        try
        {
            _chars.Slice(startIndex, count + tail).CopyTo(saved);
            newValue.CopyTo(saved.AsSpan(count + tail));
            ReadOnlySpan<char> range = saved.AsSpan(0, count);
            ReadOnlySpan<char> replacement = saved.AsSpan(count + tail, newValue.Length);
            _pos = startIndex;
            int position = 0;
            for (int p = first; p >= 0;)
            {
                AppendSpan(range.Slice(position, p - position));
                AppendSpan(replacement);
                position = p + oldValue.Length;
                int found = TextSearch.Find(range.Slice(position), oldValue, comparison);
                p = found < 0 ? -1 : position + found;
            }
            AppendSpan(range.Slice(position));
            AppendSpan(saved.AsSpan(count, tail));
        }
        finally
        {
            ArrayPool<char>.Shared.Return(saved);
        }
    }

    private readonly void CheckReplaceRange(int startIndex, int count)
    {
        if ((uint)startIndex > (uint)_pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
        if (count < 0 || startIndex > _pos - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Index was out of range. Must be non-negative and less than or equal to the size of the collection.");
    }

    #endregion

#if NET6_0_OR_GREATER
    #region Runes

    /// <summary>Appends <paramref name="value"/>'s UTF-16 characters.</summary>
    public void Append(Rune value)
    {
        EnsureFree(2);
        _pos += value.EncodeToUtf16(_chars.Slice(_pos));
    }

    /// <summary>Inserts <paramref name="value"/>'s UTF-16 characters at <paramref name="index"/>.</summary>
    public void Insert(int index, Rune value)
    {
        CheckInsertIndex(index);
        Span<char> chars = stackalloc char[2];
        InsertSpan(index, chars.Slice(0, value.EncodeToUtf16(chars)));
    }

    /// <summary>Replaces every <paramref name="oldRune"/> with <paramref name="newRune"/>.</summary>
    public void Replace(Rune oldRune, Rune newRune) => Replace(oldRune, newRune, 0, _pos);

    /// <summary>Replaces every <paramref name="oldRune"/> with <paramref name="newRune"/> within a range.</summary>
    public void Replace(Rune oldRune, Rune newRune, int startIndex, int count)
    {
        if (oldRune.IsBmp && newRune.IsBmp)
        {
            Replace((char)oldRune.Value, (char)newRune.Value, startIndex, count);
            return;
        }
        Span<char> oldChars = stackalloc char[2];
        Span<char> newChars = stackalloc char[2];
        Replace(oldChars.Slice(0, oldRune.EncodeToUtf16(oldChars)), newChars.Slice(0, newRune.EncodeToUtf16(newChars)), startIndex, count);
    }

    /// <summary>Gets the <see cref="Rune"/> that begins at <paramref name="index"/>.</summary>
    public readonly Rune GetRuneAt(int index)
    {
        if (!TryGetRuneAt(index, out Rune value)) ThrowHelper.ThrowArgument("Cannot extract a Unicode scalar value from the specified index in the input.", nameof(index));
        return value;
    }

    /// <summary>Tries to get the <see cref="Rune"/> that begins at <paramref name="index"/>.</summary>
    public readonly bool TryGetRuneAt(int index, out Rune value)
    {
        if ((uint)index >= (uint)_pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(index), "Index was out of range. Must be non-negative and less than the size of the collection.");
        return Rune.DecodeFromUtf16(_chars.Slice(index, _pos - index), out value, out _) == OperationStatus.Done;
    }

    /// <summary>Returns an enumeration of the text's <see cref="Rune"/> values. Valid until the builder is next modified.</summary>
    public readonly SpanRuneEnumerator EnumerateRunes() => _chars.Slice(0, _pos).EnumerateRunes();

    #endregion
#endif

    #region Interpolation

    /// <summary>Appends an interpolated string.</summary>
    public void Append(ref AppendInterpolatedStringHandler handler) => Take(ref handler);

    /// <summary>Appends an interpolated string formatted with <paramref name="provider"/>.</summary>
    public void Append(IFormatProvider? provider, [InterpolatedStringHandlerArgument(nameof(provider))] ref AppendInterpolatedStringHandler handler) => Take(ref handler);

    /// <summary>Appends an interpolated string and the default line terminator.</summary>
    public void AppendLine(ref AppendInterpolatedStringHandler handler)
    {
        Take(ref handler);
        AppendLine();
    }

    /// <summary>Appends an interpolated string formatted with <paramref name="provider"/>, and the default line terminator.</summary>
    public void AppendLine(IFormatProvider? provider, [InterpolatedStringHandlerArgument(nameof(provider))] ref AppendInterpolatedStringHandler handler)
    {
        Take(ref handler);
        AppendLine();
    }

    private void Take(ref AppendInterpolatedStringHandler handler)
    {
        AppendSpan(handler.Text);
        handler.Release();
    }

    /// <summary>Provides a handler used by the compiler to append interpolated strings to a <see cref="ValueStringletBuilder"/>.</summary>
    /// <remarks>
    /// The handler formats into its own pooled array and the builder copies the result. Working on the builder's buffer
    /// directly would need the handler to hold the builder, which the compiler's ref-safety rules forbid when the builder is
    /// reached through a <see langword="ref"/> parameter (the usual way to pass a ref struct).
    /// </remarks>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [InterpolatedStringHandler]
    public struct AppendInterpolatedStringHandler
    {
        private char[]? _array;
        private int _pos;
        private readonly IFormatProvider? _provider;
        private readonly bool _hasCustomFormatter;

        /// <summary>Creates a handler for an interpolated string with the given shape.</summary>
        public AppendInterpolatedStringHandler(int literalLength, int formattedCount)
            : this(literalLength, formattedCount, null)
        {
        }

        /// <summary>Creates a handler for an interpolated string with the given shape, formatting with <paramref name="provider"/>.</summary>
        public AppendInterpolatedStringHandler(int literalLength, int formattedCount, IFormatProvider? provider)
        {
            _array = ArrayPool<char>.Shared.Rent(Math.Max(literalLength + formattedCount * 11, 16));
            _pos = 0;
            _provider = provider;
            _hasCustomFormatter = provider is not null && provider.GetType() != typeof(CultureInfo) && provider.GetFormat(typeof(ICustomFormatter)) is not null;
        }

        internal readonly ReadOnlySpan<char> Text => _array.AsSpan(0, _pos);

        internal void Release()
        {
            char[]? array = _array;
            this = default;
            if (array is not null) ArrayPool<char>.Shared.Return(array);
        }

        /// <summary>Appends literal text.</summary>
        public void AppendLiteral(string value) => Write(value.AsSpan());

        /// <summary>Appends the text of <paramref name="value"/>.</summary>
        public void AppendFormatted<T>(T value) => AppendFormatted(value, null);

        /// <summary>Appends the text of <paramref name="value"/> formatted with <paramref name="format"/>.</summary>
        public void AppendFormatted<T>(T value, string? format)
        {
            if (_hasCustomFormatter)
            {
                AppendCustomFormatter(value, format);
            }
            else if (value is IFormattable)
            {
#if NET6_0_OR_GREATER
                if (value is ISpanFormattable)
                {
                    int written;
                    while (!((ISpanFormattable)value).TryFormat(_array.AsSpan(_pos), out written, format, _provider)) Grow(Math.Max(32, _array!.Length - _pos + 1));
                    _pos += written;
                    return;
                }
#endif
                Write(((IFormattable)value).ToString(format, _provider).AsSpan());
            }
            else if (value is not null)
            {
                Write(value.ToString().AsSpan());
            }
        }

        /// <summary>Appends the text of <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, null);

        /// <summary>Appends the text of <paramref name="value"/> formatted with <paramref name="format"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted<T>(T value, int alignment, string? format)
        {
            int start = _pos;
            AppendFormatted(value, format);
            if (alignment != 0) Pad(start, alignment);
        }

        /// <summary>Appends <paramref name="value"/>.</summary>
        public void AppendFormatted(scoped ReadOnlySpan<char> value) => Write(value);

        /// <summary>Appends <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(scoped ReadOnlySpan<char> value, int alignment = 0, string? format = null)
        {
            int start = _pos;
            Write(value);
            if (alignment != 0) Pad(start, alignment);
        }

        /// <summary>Appends <paramref name="value"/>.</summary>
        public void AppendFormatted(string? value)
        {
            if (!_hasCustomFormatter) Write(value.AsSpan());
            else AppendFormatted<string?>(value);
        }

        /// <summary>Appends <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(string? value, int alignment = 0, string? format = null) => AppendFormatted<string?>(value, alignment, format);

        /// <summary>Appends <paramref name="value"/>.</summary>
        public void AppendFormatted(Stringlet value)
        {
            if (!_hasCustomFormatter) Write(value.AsSpan());
            else AppendCustomFormatter(value, null);
        }

        /// <summary>Appends <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(Stringlet value, int alignment = 0, string? format = null)
        {
            int start = _pos;
            if (!_hasCustomFormatter) Write(value.AsSpan());
            else AppendCustomFormatter(value, format);
            if (alignment != 0) Pad(start, alignment);
        }

        /// <summary>Appends the text of <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(object? value, int alignment = 0, string? format = null) => AppendFormatted<object?>(value, alignment, format);

        private void Write(scoped ReadOnlySpan<char> value)
        {
            if (value.Length > _array!.Length - _pos) Grow(value.Length);
            value.CopyTo(_array.AsSpan(_pos));
            _pos += value.Length;
        }

        private void Pad(int start, int alignment)
        {
            bool leftAlign = alignment < 0;
            if (leftAlign) alignment = -alignment;
            int padding = alignment - (_pos - start);
            if (padding <= 0) return;
            if (padding > _array!.Length - _pos) Grow(padding);
            Span<char> array = _array;
            if (!leftAlign)
            {
                array.Slice(start, _pos - start).CopyTo(array.Slice(start + padding));
                array.Slice(start, padding).Fill(' ');
            }
            else
            {
                array.Slice(_pos, padding).Fill(' ');
            }
            _pos += padding;
        }

        private void Grow(int additional)
        {
            long needed = (long)_pos + additional;
            if (needed > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            char[] next = ArrayPool<char>.Shared.Rent((int)Math.Max(needed, Math.Min((long)_array!.Length * 2, int.MaxValue)));
            _array.AsSpan(0, _pos).CopyTo(next);
            char[] old = _array;
            _array = next;
            ArrayPool<char>.Shared.Return(old);
        }

        private void AppendCustomFormatter<T>(T value, string? format)
        {
            var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
            if (formatter is not null && formatter.Format(format, value, _provider) is string text) Write(text.AsSpan());
        }
    }

    #endregion

    #region Buffer

    private void AppendSpan(scoped ReadOnlySpan<char> value)
    {
        if (value.Length > _chars.Length - _pos)
        {
            // The value may live in this builder's own buffer, which Grow returns to the pool.
            if (value.Overlaps(_chars))
            {
                char[] copy = ArrayPool<char>.Shared.Rent(value.Length);
                value.CopyTo(copy);
                Grow(value.Length);
                copy.AsSpan(0, value.Length).CopyTo(_chars.Slice(_pos));
                ArrayPool<char>.Shared.Return(copy);
                _pos += value.Length;
                return;
            }
            Grow(value.Length);
        }
        value.CopyTo(_chars.Slice(_pos));
        _pos += value.Length;
    }

    private void AppendStringBuilder(StringBuilder value, int startIndex, int count)
    {
        if (count == 0) return;
        EnsureFree(count);
#if NET6_0_OR_GREATER
        value.CopyTo(startIndex, _chars.Slice(_pos), count);
#else
        char[] buffer = ArrayPool<char>.Shared.Rent(count);
        value.CopyTo(startIndex, buffer, 0, count);
        buffer.AsSpan(0, count).CopyTo(_chars.Slice(_pos));
        ArrayPool<char>.Shared.Return(buffer);
#endif
        _pos += count;
    }

    private void EnsureFree(int count)
    {
        if (count > _chars.Length - _pos) Grow(count);
    }

    /// <summary>Moves the text to a pooled array with room for at least <paramref name="additional"/> more characters.</summary>
    private void Grow(int additional)
    {
        long needed = (long)_pos + additional;
        if (needed > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        int capacity = (int)Math.Max(needed, Math.Min((long)_chars.Length * 2, int.MaxValue));
        char[] next = ArrayPool<char>.Shared.Rent(Math.Max(capacity, 16));
        _chars.Slice(0, _pos).CopyTo(next);
        char[]? old = _rented;
        _chars = _rented = next;
        if (old is not null) ArrayPool<char>.Shared.Return(old);
    }

    private readonly void CheckRange(int startIndex, int length)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "StartIndex cannot be less than zero.");
        if (startIndex > _pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "startIndex cannot be larger than length of string.");
        if (length < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Length cannot be less than zero.");
        if (startIndex > _pos - length) ThrowHelper.ThrowArgumentOutOfRange(nameof(length), "Index and length must refer to a location within the string.");
    }

    #endregion
}
