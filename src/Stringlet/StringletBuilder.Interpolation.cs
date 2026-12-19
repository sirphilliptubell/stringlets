using System;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public sealed partial class StringletBuilder
{
    /// <summary>Appends an interpolated string. Long string and <see cref="Stringlet"/> holes are referenced, not copied.</summary>
    public StringletBuilder Append([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler) => this;

    /// <summary>Appends an interpolated string formatted with <paramref name="provider"/>.</summary>
    public StringletBuilder Append(IFormatProvider? provider, [InterpolatedStringHandlerArgument("", nameof(provider))] ref AppendInterpolatedStringHandler handler) => this;

    /// <summary>Appends an interpolated string and the default line terminator.</summary>
    public StringletBuilder AppendLine([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler) => AppendLine();

    /// <summary>Appends an interpolated string formatted with <paramref name="provider"/>, and the default line terminator.</summary>
    public StringletBuilder AppendLine(IFormatProvider? provider, [InterpolatedStringHandlerArgument("", nameof(provider))] ref AppendInterpolatedStringHandler handler) => AppendLine();

    /// <summary>Free space in the chunk being filled (possibly empty).</summary>
    internal Span<char> FreeChunkSpan => _chunk is null ? default : _chunk.AsSpan(_chunkPos);

    /// <summary>Inserts <paramref name="count"/> copies of <paramref name="value"/> at <paramref name="index"/>.</summary>
    internal void InsertRepeat(int index, char value, int count)
    {
        int at = BeginInsert(index);
        try { AppendRepeat(value, count); }
        finally { EndInsert(at); }
    }

    /// <summary>Provides a handler used by the compiler to append interpolated strings to a <see cref="StringletBuilder"/>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [InterpolatedStringHandler]
    public struct AppendInterpolatedStringHandler
    {
        private readonly StringletBuilder _builder;
        private readonly IFormatProvider? _provider;
        private readonly bool _hasCustomFormatter;

        /// <summary>Creates a handler that appends to <paramref name="stringBuilder"/>.</summary>
        public AppendInterpolatedStringHandler(int literalLength, int formattedCount, StringletBuilder stringBuilder)
        {
            _builder = stringBuilder;
            _provider = null;
            _hasCustomFormatter = false;
        }

        /// <summary>Creates a handler that appends to <paramref name="stringBuilder"/>, formatting with <paramref name="provider"/>.</summary>
        public AppendInterpolatedStringHandler(int literalLength, int formattedCount, StringletBuilder stringBuilder, IFormatProvider? provider)
        {
            _builder = stringBuilder;
            _provider = provider;
            _hasCustomFormatter = provider is not null && provider.GetType() != typeof(CultureInfo) && provider.GetFormat(typeof(ICustomFormatter)) is not null;
        }

        /// <summary>Appends literal text.</summary>
        public void AppendLiteral(string value) => _builder.Append(value);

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
                    Span<char> destination = _builder.FreeChunkSpan;
                    int written;
                    // Constrained call: no boxing for value types.
                    for (int size = 32; !((ISpanFormattable)value).TryFormat(destination, out written, format, _provider); size *= 2)
                    {
                        destination = _builder.GetAppendSpan(size);
                    }
                    _builder.CommitAppend(written);
                    return;
                }
#endif
                _builder.Append(((IFormattable)value).ToString(format, _provider));
            }
            else if (value is not null)
            {
                _builder.Append(value.ToString());
            }
        }

        /// <summary>Appends the text of <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted<T>(T value, int alignment) => AppendFormatted(value, alignment, null);

        /// <summary>Appends the text of <paramref name="value"/> formatted with <paramref name="format"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted<T>(T value, int alignment, string? format)
        {
            if (alignment == 0)
            {
                AppendFormatted(value, format);
                return;
            }
            int start = _builder.Length;
            AppendFormatted(value, format);
            Pad(start, alignment);
        }

        /// <summary>Appends a copy of <paramref name="value"/>.</summary>
        public void AppendFormatted(ReadOnlySpan<char> value) => _builder.Append(value);

        /// <summary>Appends a copy of <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string? format = null)
        {
            if (alignment == 0)
            {
                _builder.Append(value);
                return;
            }
            int start = _builder.Length;
            _builder.Append(value);
            Pad(start, alignment);
        }

        /// <summary>Appends <paramref name="value"/>, referencing it when long.</summary>
        public void AppendFormatted(string? value)
        {
            if (!_hasCustomFormatter) _builder.Append(value);
            else AppendFormatted<string?>(value);
        }

        /// <summary>Appends <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(string? value, int alignment = 0, string? format = null) => AppendFormatted<string?>(value, alignment, format);

        /// <summary>Appends <paramref name="value"/>, referencing its source when long.</summary>
        public void AppendFormatted(Stringlet value)
        {
            if (!_hasCustomFormatter) _builder.Append(value);
            else AppendCustomFormatter(value, null);
        }

        /// <summary>Appends <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(Stringlet value, int alignment = 0, string? format = null)
        {
            int start = _builder.Length;
            if (!_hasCustomFormatter) _builder.Append(value);
            else AppendCustomFormatter(value, format);
            if (alignment != 0) Pad(start, alignment);
        }

        /// <summary>Appends the text of <paramref name="value"/>, padded to <paramref name="alignment"/>.</summary>
        public void AppendFormatted(object? value, int alignment = 0, string? format = null) => AppendFormatted<object?>(value, alignment, format);

        private readonly void Pad(int start, int alignment)
        {
            bool leftAlign = alignment < 0;
            if (leftAlign) alignment = -alignment;
            int padding = alignment - (_builder.Length - start);
            if (padding <= 0) return;
            if (leftAlign) _builder.Append(' ', padding);
            else if (!_builder.TryPadTail(start, padding)) _builder.InsertRepeat(start, ' ', padding);
        }

        private readonly void AppendCustomFormatter<T>(T value, string? format)
        {
            var formatter = (ICustomFormatter?)_provider!.GetFormat(typeof(ICustomFormatter));
            if (formatter is not null && formatter.Format(format, value, _provider) is string text) _builder.Append(text);
        }
    }
}
