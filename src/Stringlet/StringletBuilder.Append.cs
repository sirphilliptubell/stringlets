using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Stringlets;

public sealed partial class StringletBuilder
{
    #region Text

    /// <summary>Appends <paramref name="value"/>, referencing it instead of copying when it is long.</summary>
    public StringletBuilder Append(string? value)
    {
        if (value is not null) AppendReference(value, 0, value.Length);
        return this;
    }

    /// <summary>Appends <paramref name="value"/>, referencing its source instead of copying when it is long.</summary>
    public StringletBuilder Append(Stringlet value)
    {
        if (value.Length > 0) AppendReference(value.OriginalString!, value.Start, value.Length);
        return this;
    }

    /// <summary>
    /// Appends <paramref name="value"/> converted as <paramref name="casing"/> specifies. The conversion happens now, while
    /// the text is copied into the builder; <see cref="Casing.Unchanged"/> behaves exactly like <see cref="Append(string)"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public StringletBuilder Append(string? value, Casing casing)
    {
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged) return Append(value);
        if (value is not null) AppendCased(value.AsSpan(), casing);
        return this;
    }

    /// <summary>
    /// Appends <paramref name="value"/> converted as <paramref name="casing"/> specifies. The conversion happens now, while
    /// the text is copied into the builder; <see cref="Casing.Unchanged"/> behaves exactly like <see cref="Append(Stringlet)"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="casing"/> is not a defined value.</exception>
    public StringletBuilder Append(Stringlet value, Casing casing)
    {
        CasingCore.Validate(casing);
        if (casing == Casing.Unchanged) return Append(value);
        AppendCased(value.AsSpan(), casing);
        return this;
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Append(string? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return this;
        if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendReference(value, startIndex, count);
        return this;
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Append(Stringlet value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value.IsNull)
        {
            if (startIndex == 0 && count == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return this;
        if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendReference(value.OriginalString!, value.Start + startIndex, count);
        return this;
    }

    /// <summary>Appends a copy of <paramref name="value"/>.</summary>
    public StringletBuilder Append(char[]? value)
    {
        if (value is not null) AppendCopy(value);
        return this;
    }

    /// <summary>Appends a copy of <paramref name="charCount"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Append(char[]? value, int startIndex, int charCount)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (charCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && charCount == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (charCount > value.Length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(charCount), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendCopy(value.AsSpan(startIndex, charCount));
        return this;
    }

    /// <summary>Appends a copy of <paramref name="value"/>.</summary>
    public StringletBuilder Append(ReadOnlySpan<char> value)
    {
        if (!TryAppendToTail(value)) AppendCopy(value);
        return this;
    }

    /// <summary>Appends <paramref name="value"/>, referencing it instead of copying when it is a long piece of a string.</summary>
    public StringletBuilder Append(ReadOnlyMemory<char> value)
    {
        if (MemoryMarshal.TryGetString(value, out string? text, out int start, out int length)) AppendReference(text, start, length);
        else AppendCopy(value.Span);
        return this;
    }

    /// <summary>Appends a copy of <paramref name="value"/>'s text.</summary>
    public StringletBuilder Append(StringBuilder? value)
    {
        if (value is not null) AppendStringBuilder(value, 0, value.Length);
        return this;
    }

    /// <summary>Appends a copy of <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Append(StringBuilder? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return this;
        if (count > value.Length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendStringBuilder(value, startIndex, count);
        return this;
    }

    /// <summary>Appends <paramref name="value"/>'s text: its referenced pieces stay references, its copied pieces are copied.</summary>
    public StringletBuilder Append(StringletBuilder? value)
    {
        if (value is not null && value._length > 0) AppendBuilder(value, 0, value._length);
        return this;
    }

    /// <summary>Appends <paramref name="count"/> characters of <paramref name="value"/> starting at <paramref name="startIndex"/>.</summary>
    public StringletBuilder Append(StringletBuilder? value, int startIndex, int count)
    {
        if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Value must be positive.");
        if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count), "Value must be positive.");
        if (value is null)
        {
            if (startIndex == 0 && count == 0) return this;
            ThrowHelper.ThrowArgumentNull(nameof(value));
        }
        if (count == 0) return this;
        if (count > value._length - startIndex) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex), "Index was out of range. Must be non-negative and less than the size of the collection.");
        AppendBuilder(value, startIndex, count);
        return this;
    }

    /// <summary>Appends <paramref name="value"/>.</summary>
    public StringletBuilder Append(char value)
    {
        if (_length >= _maxCapacity) ThrowCapacityExceeded();
        if (_chunk is not null && _chunkPos < _chunk.Length && _count > _sealedCount)
        {
            ref BuilderSegment last = ref _segments[_count - 1];
            if (ReferenceEquals(last.Source, _chunk) && last.Start + last.Length == _chunkPos)
            {
                _chunk[_chunkPos++] = value;
                last.Length++;
                _length++;
                return this;
            }
        }
        GetAppendSpan(1)[0] = value;
        CommitChunkRange(1);
        return this;
    }

    /// <summary>Appends <paramref name="repeatCount"/> copies of <paramref name="value"/>.</summary>
    public StringletBuilder Append(char value, int repeatCount)
    {
        if (repeatCount < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(repeatCount), "Count cannot be less than zero.");
        if (repeatCount == 0) return this;
        if (repeatCount > _maxCapacity - _length) ThrowHelper.ThrowArgumentOutOfRange(nameof(repeatCount), "The length cannot be greater than the capacity.");
        AppendRepeat(value, repeatCount);
        return this;
    }

    /// <summary>Appends the default line terminator.</summary>
    public StringletBuilder AppendLine() => Append(Environment.NewLine);

    /// <summary>Appends <paramref name="value"/> and the default line terminator.</summary>
    public StringletBuilder AppendLine(string? value)
    {
        Append(value);
        return Append(Environment.NewLine);
    }

    /// <summary>Appends <paramref name="value"/> and the default line terminator.</summary>
    public StringletBuilder AppendLine(Stringlet value)
    {
        Append(value);
        return Append(Environment.NewLine);
    }

    #endregion

    #region Values

    /// <summary>Appends <c>"True"</c> or <c>"False"</c>.</summary>
    public StringletBuilder Append(bool value) => Append(value ? bool.TrueString : bool.FalseString);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(sbyte value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(byte value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(short value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(ushort value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(int value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(uint value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(long value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(ulong value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(float value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(double value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/>.</summary>
    public StringletBuilder Append(decimal value) => AppendNumber(value);

    /// <summary>Appends the text of <paramref name="value"/> (nothing when it is null). A boxed <see cref="Stringlet"/> is appended without copying when long.</summary>
    public StringletBuilder Append(object? value) => value switch
    {
        null => this,
        Stringlet s => Append(s),
        _ => Append(value.ToString()),
    };

#if NET6_0_OR_GREATER
    private StringletBuilder AppendNumber<T>(T value) where T : ISpanFormattable
    {
        AppendSpanFormattable(value, default, null);
        return this;
    }

    /// <summary>Formats <paramref name="value"/> straight into chunk space.</summary>
    internal void AppendSpanFormattable<T>(T value, ReadOnlySpan<char> format, IFormatProvider? provider) where T : ISpanFormattable
    {
        Span<char> destination = _chunk is null ? default : _chunk.AsSpan(_chunkPos);
        int written;
        for (int size = 32; !value.TryFormat(destination, out written, format, provider); size *= 2)
        {
            destination = GetAppendSpan(size);
        }
        CommitAppend(written);
    }
#else
    private StringletBuilder AppendNumber<T>(T value) where T : IFormattable
    {
        AppendCopy(value.ToString(null, null).AsSpan());
        return this;
    }
#endif

    #endregion

    #region AppendJoin

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(string? separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(string? separator, params ReadOnlySpan<object?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>. <see cref="Stringlet"/> values are appended without copying when long.</summary>
    public StringletBuilder AppendJoin<T>(string? separator, IEnumerable<T> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(string? separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(string? separator, params ReadOnlySpan<string?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(string? separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(string? separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(char separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(char separator, params ReadOnlySpan<object?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>. <see cref="Stringlet"/> values are appended without copying when long.</summary>
    public StringletBuilder AppendJoin<T>(char separator, IEnumerable<T> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(char separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(char separator, params ReadOnlySpan<string?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(char separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(char separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params object?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<object?>)values);
    }

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params ReadOnlySpan<object?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends the text of each value, separated by <paramref name="separator"/>. <see cref="Stringlet"/> values are appended without copying when long.</summary>
    public StringletBuilder AppendJoin<T>(Stringlet separator, IEnumerable<T> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params string?[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<string?>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params ReadOnlySpan<string?> values) => AppendJoinCore(new JoinSeparator(separator), values);

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params Stringlet[] values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        return AppendJoinCore(new JoinSeparator(separator), (ReadOnlySpan<Stringlet>)values);
    }

    /// <summary>Appends each value, separated by <paramref name="separator"/>, without copying long values.</summary>
    public StringletBuilder AppendJoin(Stringlet separator, params ReadOnlySpan<Stringlet> values) => AppendJoinCore(new JoinSeparator(separator), values);

    private StringletBuilder AppendJoinCore<T>(JoinSeparator separator, ReadOnlySpan<T> values)
    {
        if (values.IsEmpty) return this;
        AppendJoinValue(values[0]);
        for (int i = 1; i < values.Length; i++)
        {
            separator.AppendTo(this);
            AppendJoinValue(values[i]);
        }
        return this;
    }

    private StringletBuilder AppendJoinCore<T>(JoinSeparator separator, IEnumerable<T> values)
    {
        if (values is null) ThrowHelper.ThrowArgumentNull(nameof(values));
        using IEnumerator<T> e = values.GetEnumerator();
        if (!e.MoveNext()) return this;
        AppendJoinValue(e.Current);
        while (e.MoveNext())
        {
            separator.AppendTo(this);
            AppendJoinValue(e.Current);
        }
        return this;
    }

    /// <summary>An AppendJoin separator: a character, or a piece of a string.</summary>
    private readonly struct JoinSeparator
    {
        private readonly string? _text;
        private readonly int _start;
        private readonly int _length;
        private readonly char _char;

        public JoinSeparator(char value)
        {
            _text = null;
            _start = 0;
            _length = 1;
            _char = value;
        }

        public JoinSeparator(string? value)
        {
            _text = value;
            _start = 0;
            _length = value?.Length ?? 0;
            _char = default;
        }

        public JoinSeparator(Stringlet value)
        {
            _text = value.OriginalString;
            _start = value.Start;
            _length = value.Length;
            _char = default;
        }

        public void AppendTo(StringletBuilder builder)
        {
            if (_text is not null) builder.AppendReference(_text, _start, _length);
            else if (_length == 1) builder.Append(_char);
        }
    }

    private void AppendJoinValue<T>(T value)
    {
        if (typeof(T) == typeof(Stringlet))
        {
            Append((Stringlet)(object)value!); // the JIT removes the box for T == Stringlet
        }
        else if (value is null)
        {
        }
        else if (value is string s)
        {
            Append(s);
        }
        else if (value is Stringlet boxed)
        {
            Append(boxed);
        }
        else
        {
            Append(value.ToString());
        }
    }

    #endregion

    #region AppendFormat

    /// <summary>Appends <paramref name="format"/> with its format item replaced by <paramref name="arg0"/>, like <see cref="StringBuilder.AppendFormat(string, object)"/>.</summary>
    public StringletBuilder AppendFormat(string format, object? arg0) =>
        Format((format, arg0), static (sb, s) => sb.AppendFormat(s.format, s.arg0));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(string format, object? arg0, object? arg1) =>
        Format((format, arg0, arg1), static (sb, s) => sb.AppendFormat(s.format, s.arg0, s.arg1));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(string format, object? arg0, object? arg1, object? arg2) =>
        Format((format, arg0, arg1, arg2), static (sb, s) => sb.AppendFormat(s.format, s.arg0, s.arg1, s.arg2));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object[])"/>.</summary>
    public StringletBuilder AppendFormat(string format, params object?[] args) =>
        Format((format, args), static (sb, s) => sb.AppendFormat(s.format, s.args));

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public StringletBuilder AppendFormat(string format, params ReadOnlySpan<object?> args) => AppendFormat(null, format, args);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, string format, object? arg0) =>
        Format((provider, format, arg0), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, string format, object? arg0, object? arg1) =>
        Format((provider, format, arg0, arg1), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0, s.arg1));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, string format, object? arg0, object? arg1, object? arg2) =>
        Format((provider, format, arg0, arg1, arg2), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0, s.arg1, s.arg2));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object[])"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, string format, params object?[] args) =>
        Format((provider, format, args), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.args));

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, string format, params ReadOnlySpan<object?> args)
    {
#if NET9_0_OR_GREATER
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try
        {
            sb.AppendFormat(provider, format, args);
        }
        finally
        {
            AppendStringBuilder(sb, 0, sb.Length);
            ScratchStringBuilder.Release(sb);
        }
        return this;
#else
        object?[] array = args.ToArray();
        return Format((provider, format, array), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.array));
#endif
    }

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object)"/>.</summary>
    public StringletBuilder AppendFormat(Stringlet format, object? arg0) => AppendFormat(FormatString(format), arg0);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(Stringlet format, object? arg0, object? arg1) => AppendFormat(FormatString(format), arg0, arg1);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(Stringlet format, object? arg0, object? arg1, object? arg2) => AppendFormat(FormatString(format), arg0, arg1, arg2);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(string, object[])"/>.</summary>
    public StringletBuilder AppendFormat(Stringlet format, params object?[] args) => AppendFormat(FormatString(format), args);

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public StringletBuilder AppendFormat(Stringlet format, params ReadOnlySpan<object?> args) => AppendFormat(null, FormatString(format), args);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0) => AppendFormat(provider, FormatString(format), arg0);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1) => AppendFormat(provider, FormatString(format), arg0, arg1);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object, object, object)"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, Stringlet format, object? arg0, object? arg1, object? arg2) => AppendFormat(provider, FormatString(format), arg0, arg1, arg2);

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, string, object[])"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, Stringlet format, params object?[] args) => AppendFormat(provider, FormatString(format), args);

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, string, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, Stringlet format, params ReadOnlySpan<object?> args) => AppendFormat(provider, FormatString(format), args);

#if NET8_0_OR_GREATER
    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0}(IFormatProvider, CompositeFormat, TArg0)"/>.</summary>
    public StringletBuilder AppendFormat<TArg0>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0) =>
        Format((provider, format, arg0), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0, TArg1}(IFormatProvider, CompositeFormat, TArg0, TArg1)"/>.</summary>
    public StringletBuilder AppendFormat<TArg0, TArg1>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1) =>
        Format((provider, format, arg0, arg1), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0, s.arg1));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat{TArg0, TArg1, TArg2}(IFormatProvider, CompositeFormat, TArg0, TArg1, TArg2)"/>.</summary>
    public StringletBuilder AppendFormat<TArg0, TArg1, TArg2>(IFormatProvider? provider, CompositeFormat format, TArg0 arg0, TArg1 arg1, TArg2 arg2) =>
        Format((provider, format, arg0, arg1, arg2), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.arg0, s.arg1, s.arg2));

    /// <summary>Appends formatted text, like <see cref="StringBuilder.AppendFormat(IFormatProvider, CompositeFormat, object[])"/>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, CompositeFormat format, params object?[] args) =>
        Format((provider, format, args), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.args));

    /// <summary>Appends formatted text, like <c>StringBuilder.AppendFormat(IFormatProvider, CompositeFormat, ReadOnlySpan&lt;object?&gt;)</c>.</summary>
    public StringletBuilder AppendFormat(IFormatProvider? provider, CompositeFormat format, params ReadOnlySpan<object?> args)
    {
#if NET9_0_OR_GREATER
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try
        {
            sb.AppendFormat(provider, format, args);
        }
        finally
        {
            AppendStringBuilder(sb, 0, sb.Length);
            ScratchStringBuilder.Release(sb);
        }
        return this;
#else
        object?[] array = args.ToArray();
        return Format((provider, format, array), static (sb, s) => sb.AppendFormat(s.provider, s.format, s.array));
#endif
    }
#endif

    private static string FormatString(Stringlet format)
    {
        if (format.IsNull) ThrowHelper.ThrowArgumentNull(nameof(format));
        return format.ToString();
    }

    /// <summary>
    /// Formats with <see cref="StringBuilder"/>'s own composite formatting into a per-thread scratch builder, then
    /// copies the text. Text written before a format error is kept, as <see cref="StringBuilder"/> keeps it.
    /// </summary>
    private StringletBuilder Format<TState>(TState state, Action<StringBuilder, TState> write)
    {
        StringBuilder sb = ScratchStringBuilder.Acquire();
        try
        {
            write(sb, state);
        }
        finally
        {
            AppendStringBuilder(sb, 0, sb.Length);
            ScratchStringBuilder.Release(sb);
        }
        return this;
    }

    #endregion

    #region Helpers

    private void AppendStringBuilder(StringBuilder value, int startIndex, int count)
    {
        if (count == 0) return;
        EnsureCanGrow(count);
#if NET6_0_OR_GREATER
        if (startIndex == 0 && count == value.Length)
        {
            foreach (ReadOnlyMemory<char> chunk in value.GetChunks()) AppendCopy(chunk.Span);
            return;
        }
        value.CopyTo(startIndex, GetAppendSpan(count), count);
#else
        GetAppendSpan(count);
        value.CopyTo(startIndex, _chunk!, _chunkPos, count);
#endif
        CommitAppend(count);
    }

    private void AppendBuilder(StringletBuilder value, int startIndex, int count)
    {
        EnsureCanGrow(count);
        int i = value.FindSegment(startIndex, out int segStart);
        int offset = startIndex - segStart;
        // Read segments by index: appending a builder to itself can reallocate its segment array.
        while (count > 0)
        {
            BuilderSegment seg = value._segments[i++];
            int n = Math.Min(seg.Length - offset, count);
            if (seg.Source is string s) AppendReference(s, seg.Start + offset, n);
            else AppendCopy(new ReadOnlySpan<char>((char[])seg.Source, seg.Start + offset, n));
            count -= n;
            offset = 0;
        }
    }

    #endregion
}
