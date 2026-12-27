using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Stringlets;

/// <summary>
/// A zero-copy, heap-storable view over a contiguous region of a <see cref="string"/>.
/// Slicing operations (<see cref="Substring(int)"/>, <see cref="Trim()"/>, <see cref="Split(char[])"/>, ...)
/// return new views over the same source string instead of allocating new strings.
/// </summary>
/// <remarks>
/// A Stringlet keeps its whole source string alive. Use <see cref="Detach()"/> before storing a small
/// slice of a large string for a long time.
/// <para><c>default(Stringlet)</c> is the null state: it compares equal to <see langword="null"/>, and its
/// members behave as if it were empty instead of throwing.</para>
/// </remarks>
/// <example>
/// <code>
/// string request = "GET /index.html HTTP/1.1";
/// Stringlet path = request.AsStringlet().After(' ').Before(' '); // a view; nothing is copied
/// Console.WriteLine(path); // /index.html
/// Console.WriteLine(path.Start); // 4
/// </code>
/// </example>
[DebuggerDisplay("{DebuggerDisplay,nq}")]
[StructLayout(LayoutKind.Auto)]
public readonly partial struct Stringlet : IEnumerable<char>, IEquatable<Stringlet>, IComparable<Stringlet>, IComparable
{
    private readonly string? _value;
    private readonly int _start;
    private readonly int _length;

    /// <summary>Represents the empty Stringlet. This field is read-only.</summary>
    public static readonly Stringlet Empty = new(string.Empty);

    #region Constructors

    /// <summary>Creates a Stringlet that covers the whole of <paramref name="value"/>. A <see langword="null"/> value produces the null state.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet(string? value)
    {
        _value = value;
        _start = 0;
        _length = value is null ? 0 : value.Length;
    }

    /// <summary>Creates a Stringlet over <paramref name="value"/> starting at <paramref name="startIndex"/> and running to its end.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="startIndex"/> is outside <paramref name="value"/>.</exception>
    public Stringlet(string value, int startIndex)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if ((uint)startIndex > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        _value = value;
        _start = startIndex;
        _length = value.Length - startIndex;
    }

    /// <summary>Creates a Stringlet over the region of <paramref name="value"/> described by <paramref name="startIndex"/> and <paramref name="length"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The region falls outside <paramref name="value"/>.</exception>
    public Stringlet(string value, int startIndex, int length)
    {
        if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
        if ((uint)startIndex > (uint)value.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        if ((uint)length > (uint)(value.Length - startIndex)) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
        _value = value;
        _start = startIndex;
        _length = length;
    }

    /// <summary>Creates a Stringlet over a new string made from the characters in <paramref name="value"/> (empty when <see langword="null"/>), like <c>new string(char[])</c>.</summary>
    public Stringlet(char[]? value) : this(value is null || value.Length == 0 ? string.Empty : new string(value))
    {
    }

    /// <summary>Creates a Stringlet over a new string made from a region of <paramref name="value"/>, like <c>new string(char[], int, int)</c>.</summary>
    public Stringlet(char[] value, int startIndex, int length) : this(new string(value, startIndex, length))
    {
    }

    /// <summary>Creates a Stringlet over a new string made of <paramref name="c"/> repeated <paramref name="count"/> times, like <c>new string(char, int)</c>.</summary>
    public Stringlet(char c, int count) : this(new string(c, count))
    {
    }

    /// <summary>Creates a Stringlet over a new string made from the characters in <paramref name="value"/>, like <c>new string(ReadOnlySpan&lt;char&gt;)</c>.</summary>
    public Stringlet(ReadOnlySpan<char> value) : this(value.IsEmpty ? string.Empty : value.ToString())
    {
    }

    /// <summary>Non-validating constructor; callers guarantee the region lies within <paramref name="value"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Stringlet(string? value, int start, int length, bool _)
    {
        _value = value;
        _start = start;
        _length = length;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Stringlet CreateUnchecked(string? value, int start, int length) => new(value, start, length, false);

    /// <summary>
    /// Tries to create a Stringlet over <paramref name="value"/> without copying: succeeds when the memory is a region of a
    /// string (the result is a view over that same region) or when it is empty.
    /// </summary>
    /// <param name="value">The characters to view.</param>
    /// <param name="result">
    /// A view over the memory's string region; <see cref="Empty"/> for empty memory not backed by a string; otherwise the
    /// null state.
    /// </param>
    /// <returns><see langword="true"/> when no copy is needed; <see langword="false"/> when the memory is non-empty and not backed by a string.</returns>
    /// <remarks>
    /// The view keeps its whole source string alive; see <see cref="Detach()"/>. <see cref="ReadOnlyMemory{T}"/> has no
    /// null state, so a null Stringlet passed through <see cref="AsMemory"/> comes back as empty.
    /// </remarks>
    /// <example>
    /// <code>
    /// ReadOnlyMemory&lt;char&gt; memory = "hello world".AsMemory(6);
    /// Console.WriteLine(Stringlet.TryCreate(memory, out Stringlet world)); // True
    /// Console.WriteLine(world); // world
    /// </code>
    /// </example>
    public static bool TryCreate(ReadOnlyMemory<char> value, out Stringlet result)
    {
        if (MemoryMarshal.TryGetString(value, out string? text, out int start, out int length))
        {
            result = CreateUnchecked(text, start, length);
            return true;
        }
        if (value.IsEmpty)
        {
            result = Empty;
            return true;
        }
        result = default;
        return false;
    }

    /// <summary>
    /// Creates a Stringlet from <paramref name="value"/>: a view over the same region without copying when
    /// <see cref="TryCreate(ReadOnlyMemory{char}, out Stringlet)"/> succeeds, otherwise a Stringlet over a new string
    /// holding a copy of the characters.
    /// </summary>
    /// <remarks>
    /// <see cref="ReadOnlyMemory{T}"/> has no null state, so a null Stringlet passed through <see cref="AsMemory"/> comes
    /// back as empty.
    /// </remarks>
    public static Stringlet Create(ReadOnlyMemory<char> value) =>
        MemoryMarshal.TryGetString(value, out string? text, out int start, out int length) ? CreateUnchecked(text, start, length) : CreateCopy(value);

    // Out of line: on .NET Framework a method with a span local clears it on every call.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Stringlet CreateCopy(ReadOnlyMemory<char> value) => value.IsEmpty ? Empty : new Stringlet(value.Span);

    #endregion

    #region Introspection

    /// <summary>Gets the number of characters in this Stringlet.</summary>
    public int Length
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _length;
    }

    /// <summary>Gets the string this Stringlet is a view over, or <see langword="null"/> for the null state.</summary>
    /// <example>
    /// <code>
    /// Stringlet world = "hello world".AsStringlet(6);
    /// Console.WriteLine(world.OriginalString); // hello world
    /// </code>
    /// </example>
    public string? OriginalString
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _value;
    }

    /// <summary>Gets the offset of this view within <see cref="OriginalString"/>.</summary>
    /// <example>
    /// <code>
    /// Stringlet world = "hello world".AsStringlet(6);
    /// Console.WriteLine(world.Start); // 6
    /// </code>
    /// </example>
    public int Start
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _start;
    }

    /// <summary>Gets whether this is the null state (for example <c>default(Stringlet)</c>).</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine(default(Stringlet).IsNull); // True
    /// Console.WriteLine("".AsStringlet().IsNull); // False
    /// </code>
    /// </example>
    public bool IsNull
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _value is null;
    }

    /// <summary>Gets whether this view has no characters. Also true for the null state; use <see cref="IsNull"/> to tell it from an empty text.</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("".AsStringlet().IsEmpty); // True
    /// Console.WriteLine(default(Stringlet).IsEmpty); // True
    /// Console.WriteLine(" ".AsStringlet().IsEmpty); // False
    /// </code>
    /// </example>
    public bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _length == 0;
    }

    /// <summary>Gets whether this view covers the whole of <see cref="OriginalString"/>, in which case <see cref="ToString()"/> does not allocate.</summary>
    /// <example>
    /// <code>
    /// Stringlet text = "abc";
    /// Console.WriteLine(text.IsWholeString); // True
    /// Console.WriteLine(text.Left(2).IsWholeString); // False
    /// </code>
    /// </example>
    public bool IsWholeString
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _value is not null && _length == _value.Length;
    }

    /// <summary>Gets the character at <paramref name="index"/> in this view.</summary>
    /// <exception cref="IndexOutOfRangeException"><paramref name="index"/> is outside <c>[0, Length)</c>.</exception>
    [IndexerName("Chars")]
    public char this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if ((uint)index >= (uint)_length) ThrowHelper.ThrowIndexOutOfRange();
            return _value![_start + index];
        }
    }

#if NET6_0_OR_GREATER
    /// <summary>Gets the character at <paramref name="index"/> in this view.</summary>
    [IndexerName("Chars")]
    public char this[Index index] => this[index.GetOffset(_length)];

    /// <summary>Gets a zero-copy view of the region <paramref name="range"/>.</summary>
    [IndexerName("Chars")]
    public Stringlet this[Range range]
    {
        get
        {
            (int offset, int length) = range.GetOffsetAndLength(_length);
            return CreateUnchecked(_value, _start + offset, length);
        }
    }
#endif

    #endregion

    #region Spans and slicing

    /// <summary>Returns a span over the characters of this view.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<char> AsSpan() => _value is null ? default : _value.AsSpan(_start, _length);

    /// <summary>Returns a span over the characters of this view starting at <paramref name="start"/>.</summary>
    public ReadOnlySpan<char> AsSpan(int start)
    {
        if ((uint)start > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        return _value is null ? default : _value.AsSpan(_start + start, _length - start);
    }

    /// <summary>Returns a span over a region of this view.</summary>
    public ReadOnlySpan<char> AsSpan(int start, int length)
    {
        CheckRange(start, length);
        return _value is null ? default : _value.AsSpan(_start + start, length);
    }

    /// <summary>Returns a <see cref="ReadOnlyMemory{T}"/> over the characters of this view.</summary>
    public ReadOnlyMemory<char> AsMemory() => _value is null ? default : _value.AsMemory(_start, _length);

    /// <summary>Returns a zero-copy view starting at <paramref name="start"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Slice(int start)
    {
        if ((uint)start > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        return CreateUnchecked(_value, _start + start, _length - start);
    }

    /// <summary>Returns a zero-copy view of a region of this view. Also enables C# range syntax (<c>s[1..^1]</c>).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Slice(int start, int length)
    {
        CheckRange(start, length);
        return CreateUnchecked(_value, _start + start, length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CheckRange(int start, int length)
    {
        if ((uint)start > (uint)_length) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        if ((uint)length > (uint)(_length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(length));
    }

    /// <summary>Returns a view of characters <c>[start, start + length)</c> of this view without validation.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Stringlet SliceUnchecked(int start, int length) => CreateUnchecked(_value, _start + start, length);

    /// <summary>Returns a view of characters from <paramref name="start"/> to the end of this view without validation.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal Stringlet SliceUnchecked(int start) => CreateUnchecked(_value, _start + start, _length - start);

    /// <summary>
    /// Returns the first <paramref name="count"/> characters of this view, or this view when it is shorter: at most
    /// <paramref name="count"/> characters, unlike <see cref="Slice(int, int)"/>, which throws past the end.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("abcde".AsStringlet().Left(2)); // ab
    /// Console.WriteLine("abc".AsStringlet().Left(10)); // abc
    /// </code>
    /// </example>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Left(int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        return SliceUnchecked(0, Math.Min(count, _length));
    }

    /// <summary>
    /// Returns the last <paramref name="count"/> characters of this view, or this view when it is shorter: at most
    /// <paramref name="count"/> characters, unlike <see cref="Slice(int)"/>, which throws past the end.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    /// <example>
    /// <code>
    /// Console.WriteLine("abcde".AsStringlet().Right(2)); // de
    /// Console.WriteLine("abc".AsStringlet().Right(10)); // abc
    /// </code>
    /// </example>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Stringlet Right(int count)
    {
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        return SliceUnchecked(_length - Math.Min(count, _length));
    }

    #endregion

    #region Materialization and conversions

    /// <summary>
    /// Returns the characters of this view as a string. Returns <see cref="OriginalString"/> itself, without allocating,
    /// when <see cref="IsWholeString"/> is true. Returns <see cref="string.Empty"/> for the null state.
    /// </summary>
    public override string ToString()
    {
        string? value = _value;
        if (value is null) return string.Empty;
        if (_length == value.Length) return value;
        return value.Substring(_start, _length);
    }

    /// <summary>Returns the characters of this view as a string. The format provider is ignored, as with <see cref="string.ToString(IFormatProvider)"/>.</summary>
    public string ToString(IFormatProvider? provider) => ToString();

    /// <summary>Like <see cref="ToString()"/>, but returns <see langword="null"/> for the null state.</summary>
    internal string? ToStringOrNull() => _value is null ? null : ToString();

    /// <summary>Wraps <paramref name="value"/> without copying.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator Stringlet(string? value) => new(value);

    /// <summary>Materializes the view as a string (allocating unless it covers its whole source). The null state converts to <see langword="null"/>.</summary>
    public static explicit operator string?(Stringlet value) => value.ToStringOrNull();

    /// <summary>Returns a span over the characters of the view, without copying.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator ReadOnlySpan<char>(Stringlet value) => value.AsSpan();

    #endregion

    #region Null and empty

    /// <summary>Indicates whether <paramref name="value"/> is the null state or empty.</summary>
    public static bool IsNullOrEmpty(Stringlet value) => value._length == 0;

    /// <summary>Indicates whether <paramref name="value"/> is the null state, empty, or consists only of white-space characters.</summary>
#if NET8_0_OR_GREATER
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullOrWhiteSpace(Stringlet value) => IsWhiteSpace(value._value, value._start, value._length);

    // The view's fields, not the view: Windows passes a struct of 16 bytes through a copy on the stack.
    private static bool IsWhiteSpace(string? value, int start, int length)
    {
        ReadOnlySpan<char> text = value.AsSpan(start, length);
        // Most text says no with its first character. Short white space is tested one character at a time, longer in one vectorized pass.
        int one = text.Length <= ShortWhiteSpace ? text.Length : 1;
        for (int i = 0; i < one; i++)
        {
            char c = text[i];
            if (c == ' ' || (uint)(c - '\t') <= '\r' - '\t') continue;
            if (c < '\u0085') return false;
            one = 0; // the search has all the others
        }
        return one == text.Length || text.IndexOfAnyExcept(WhiteSpace) < 0;
    }
#else
    public static bool IsNullOrWhiteSpace(Stringlet value)
    {
#if !NET6_0_OR_GREATER
#if STRINGLET_UNSAFE
        return IsWhiteSpaceFramework(value._value, value._start, value._length);
#else
        // .NET Framework: read the view's string, not a portable span.
        string? text = value._value;
        for (int i = value._start, end = value._start + value._length; i < end; i++)
        {
            if (!char.IsWhiteSpace(text![i])) return false;
        }
        return true;
#endif
#else
        ReadOnlySpan<char> span = value.AsSpan();
        for (int i = 0; i < span.Length; i++)
        {
            if (!char.IsWhiteSpace(span[i])) return false;
        }
        return true;
#endif
    }
#endif

#if STRINGLET_UNSAFE && !NET6_0_OR_GREATER
    /// <summary>
    /// <see cref="IsNullOrWhiteSpace"/> on .NET Framework: reads the pinned string, checked once against the view's
    /// range, and tests the ASCII white space and the characters below U+0085 without calling
    /// <see cref="char.IsWhiteSpace(char)"/>, so its speed doesn't depend on how the JIT lays out a call per character.
    /// </summary>
    private static unsafe bool IsWhiteSpaceFramework(string? text, int start, int length)
    {
        if (text is null) return true;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        fixed (char* p = text)
        {
            for (char* c = p + start, end = c + length; c < end; c++)
            {
                char ch = *c;
                if (ch == ' ' || (uint)(ch - '\t') <= '\r' - '\t') continue;
                if (ch < '\u0085' || !char.IsWhiteSpace(ch)) return false;
            }
        }
        return true;
    }

#endif
#if NET8_0_OR_GREATER
    private const int ShortWhiteSpace = 8;

    /// <summary>The characters <see cref="char.IsWhiteSpace(char)"/> accepts (Unicode 15: Zs, Zl, Zp, U+0009–U+000D, U+0085).</summary>
    internal const string WhiteSpaceChars =
        "\u0009\u000A\u000B\u000C\u000D\u0020\u0085\u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u2028\u2029\u202F\u205F\u3000";

    private static readonly System.Buffers.SearchValues<char> WhiteSpace = System.Buffers.SearchValues.Create(WhiteSpaceChars);
#endif

    #endregion

    #region Detach

    /// <summary>
    /// Returns a Stringlet whose source is a new string holding exactly this view's characters, so the original
    /// (possibly much larger) source string can be garbage collected. Returns this view unchanged when it already
    /// covers its whole source, or is the null state.
    /// </summary>
    /// <example>
    /// <code>
    /// string page = new string('x', 10_000) + "id=42";
    /// Stringlet id = page.AsStringlet().After('=').Detach(); // no longer keeps page alive
    /// Console.WriteLine(id); // 42
    /// Console.WriteLine(id.IsWholeString); // True
    /// </code>
    /// </example>
    public Stringlet Detach()
    {
        if (_value is null || _length == _value.Length) return this;
        return new Stringlet(_value.Substring(_start, _length));
    }

    /// <summary>
    /// Detaches (see <see cref="Detach()"/>) only when the number of source characters this view keeps alive but does not use
    /// (<c>OriginalString.Length - Length</c>) exceeds <paramref name="retainedThreshold"/>; otherwise returns this view unchanged.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="retainedThreshold"/> is negative.</exception>
    public Stringlet Detach(int retainedThreshold)
    {
        if (retainedThreshold < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(retainedThreshold));
        if (_value is null || _value.Length - _length <= retainedThreshold) return this;
        return new Stringlet(_value.Substring(_start, _length));
    }

    #endregion

    #region Enumeration

    /// <summary>Returns a non-allocating enumerator over the characters of this view.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Enumerator GetEnumerator() => new(this);

    IEnumerator<char> IEnumerable<char>.GetEnumerator() => new Enumerator(this);

    IEnumerator IEnumerable.GetEnumerator() => new Enumerator(this);

    /// <summary>Enumerates the characters of a <see cref="Stringlet"/>.</summary>
    public struct Enumerator : IEnumerator<char>
    {
        private readonly string? _value;
        private readonly int _start;
        private readonly int _end;
        private int _index;

        internal Enumerator(Stringlet s)
        {
            _value = s._value;
            _start = s._start;
            _end = s._start + s._length;
            _index = s._start - 1;
        }

        /// <summary>Gets the current character.</summary>
        public readonly char Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _value![_index];
        }

        readonly object IEnumerator.Current => Current;

        /// <summary>Advances to the next character.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
#if NET10_0_OR_GREATER
            int next = _index + 1;
            if (next < _end)
            {
                _index = next;
                return true;
            }
#else
            // Before .NET 10, incrementing the field in place is faster (at 256 characters 108 against 137 ns on
            // .NET 8); on .NET 10 it is slower at 32.
            if (++_index < _end) return true;
#endif
            _index = _end;
            return false;
        }

        /// <summary>Resets the enumerator to before the first character.</summary>
        public void Reset() => _index = _start - 1;

        /// <inheritdoc />
        public readonly void Dispose()
        {
        }
    }

    #endregion

    #region Debugger

    internal string DebuggerDisplay
    {
        get
        {
            if (_value is null) return "null";
            // Thousands separators from the current culture, so large sources read as "1,000,006" (or "1.000.006").
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            return "\"" + ToString() + "\" (" + _length.ToString("N0", culture)
                + " of " + _value.Length.ToString("N0", culture) + " chars from source)";
        }
    }

    #endregion
}
