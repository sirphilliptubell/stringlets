#if NET8_0_OR_GREATER
using System;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>Items and escaped braces.</summary>
    private const int MaxFormatItems = 16;

    /// <summary>Shorter formats are copied, which costs less than looking at them twice.</summary>
    private const int LongFormat = 64;

    /// <summary>
    /// The text of a format with items such as <c>{0}</c> or <c>{0,-8:N2}</c>, without copying the format to a string, which
    /// <c>string.Format</c> needs. Null for those that are left to it: white-space in an item, a width of 1000 or more, more than ten arguments or
    /// sixteen items, custom formatters, and everything it throws for. It looks at the whole format before it asks any argument for its
    /// text, so each is asked once whichever of the two formats it.
    /// </summary>
#if STRINGLET_UNSAFE
    [SkipLocalsInit] // its buffers are only read where they were written (ADR 0004)
#endif
    private static string? FormatPlain(IFormatProvider? provider, ReadOnlySpan<char> text, ReadOnlySpan<object?> arguments)
    {
        if (provider is not null && provider.GetType() != typeof(CultureInfo)) return null;
        Span<int> items = stackalloc int[MaxFormatItems]; // where their first braces are
        int count = 0;
        for (int i = 0; i < text.Length; i++)
        {
            int brace = text.Slice(i).IndexOfAny('{', '}');
            if (brace < 0) break;
            i += brace;
            if (count == MaxFormatItems || i + 1 >= text.Length) return null;
            items[count++] = i;
            char next = text[++i];
            if (next == text[i - 1]) continue; // escaped
            if (text[i - 1] == '}' || (uint)(next - '0') >= (uint)Math.Min(arguments.Length, 10) || ++i >= text.Length) return null;
            if (text[i] == ',' && (i = WidthEnd(text, i)) < 0) return null;
            if (text[i] == '}') continue;
            if (text[i] != ':') return null;
            int end = text.Slice(i).IndexOfAny('{', '}');
            if (end < 0 || text[i += end] == '{') return null;
        }

        // Without try and finally: when an argument throws, a rented array is lost to the pool, no more.
        var buffer = new CharBuffer(stackalloc char[StringFactory.StackLimit]);
        int copied = 0;
        for (int k = 0; k < count; k++)
        {
            int item = items[k];
            char next = text[item + 1];
            if (next == text[item])
            {
                buffer.Append(text.Slice(copied, item + 1 - copied));
                copied = item + 2;
                continue;
            }
            buffer.Append(text.Slice(copied, item - copied));
            int at = item + 2, start = buffer.Length;
            if (text[at] == ',') at = WidthEnd(text, at);
            copied = at + 1;
            ReadOnlySpan<char> itemFormat = default;
            if (text[at] == ':')
            {
                itemFormat = text.Slice(copied);
                itemFormat = itemFormat.Slice(0, itemFormat.IndexOf('}'));
                copied += itemFormat.Length + 1;
            }
            // In the order in which string.Format asks an argument for its text.
            object? argument = arguments[next - '0'];
            if (argument is string s) buffer.Append(s);
            else if (argument is not ISpanFormattable formattable || !buffer.TryAppend(formattable, itemFormat, provider))
            {
                buffer.Append(argument is IFormattable other ? other.ToString(itemFormat.IsEmpty ? null : itemFormat.ToString(), provider) : argument?.ToString());
            }
            if (text[item + 2] == ',') buffer.Pad(start, int.Parse(text[(item + 3)..at], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
        }
        buffer.Append(text.Slice(copied));
        string result = buffer.ToString();
        buffer.Dispose();
        return result;
    }

    /// <summary>Where a width of one to three digits ends, perhaps after a minus, inside <paramref name="text"/>; -1 for anything else.</summary>
    private static int WidthEnd(ReadOnlySpan<char> text, int comma)
    {
        int first = comma + 1;
        if (first < text.Length && text[first] == '-') first++;
        int end = first;
        while (end < text.Length && char.IsAsciiDigit(text[end])) end++;
        return end == first || end - first > 3 || end == text.Length ? -1 : end;
    }

    // Out of line, so the overloads stay small enough to inline: without that, short formats took 5 to 8 ns longer.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string FormatLong(IFormatProvider? provider, in Stringlet format, int count, object? arg0, object? arg1, object? arg2)
    {
        ThreeArguments arguments = default;
        (arguments[0], arguments[1], arguments[2]) = (arg0, arg1, arg2);
        return FormatLong(provider, format, ((ReadOnlySpan<object?>)arguments).Slice(0, count));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string FormatLong(IFormatProvider? provider, in Stringlet format, ReadOnlySpan<object?> arguments) =>
        FormatPlain(provider, format.AsSpan(), arguments) ?? string.Format(provider, format.ToString(), Args(arguments));

    [InlineArray(3)]
    private struct ThreeArguments
    {
        private object? _first;
    }
}
#endif
