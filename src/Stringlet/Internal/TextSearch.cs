using System;

namespace Stringlets;

/// <summary>
/// Ordinal and ordinal-ignore-case search over spans with the argument rules and empty-value results of .NET 11's
/// <c>string</c> members, on every target. Used by the builders' search members (spec stringlet-builder, "Searching a
/// builder"), whose text is not a string. On netstandard2.0, ignore-case work on ASCII text is done in place
/// (<c>Internal/AsciiIgnoreCase.cs</c>) and other text goes through the runtime's <c>string</c> methods.
/// </summary>
internal static class TextSearch
{
    /// <summary>The first match of <paramref name="value"/> in <paramref name="text"/>; an empty value matches at 0.</summary>
    internal static int Find(ReadOnlySpan<char> text, ReadOnlySpan<char> value, StringComparison comparison)
    {
        if (value.IsEmpty) return 0;
        if (comparison == StringComparison.Ordinal) return text.IndexOf(value);
#if NET6_0_OR_GREATER
        return text.IndexOf(value, StringComparison.OrdinalIgnoreCase);
#else
        if (AsciiIgnoreCase.TryIndexOf(text, value, out int index)) return index;
        return text.ToString().IndexOf(value.ToString(), StringComparison.OrdinalIgnoreCase);
#endif
    }

    /// <summary>The last match of <paramref name="value"/> in <paramref name="text"/>; an empty value matches at the end.</summary>
    internal static int FindLast(ReadOnlySpan<char> text, ReadOnlySpan<char> value, StringComparison comparison)
    {
        if (value.IsEmpty) return text.Length;
        if (comparison == StringComparison.Ordinal) return text.LastIndexOf(value);
#if NET6_0_OR_GREATER
        return LastIndexOfIgnoreCase(text, value);
#else
        if (AsciiIgnoreCase.TryLastIndexOf(text, value, out int index)) return index;
        // A non-empty value and the whole string: every runtime treats these arguments alike.
        return text.ToString().LastIndexOf(value.ToString(), StringComparison.OrdinalIgnoreCase);
#endif
    }

    /// <summary>Whether <paramref name="a"/> and <paramref name="b"/> are equal under the comparison.</summary>
    internal static bool Equal(ReadOnlySpan<char> a, ReadOnlySpan<char> b, StringComparison comparison)
    {
        if (a.Length != b.Length) return false;
        if (comparison == StringComparison.Ordinal) return a.SequenceEqual(b);
#if NET6_0_OR_GREATER
        return a.Equals(b, StringComparison.OrdinalIgnoreCase);
#else
        if (AsciiIgnoreCase.TryEquals(a, b, out bool equal)) return equal;
        return string.Equals(a.ToString(), b.ToString(), StringComparison.OrdinalIgnoreCase);
#endif
    }

    /// <summary><c>string.IndexOf(value, startIndex, comparison)</c> on <paramref name="text"/>.</summary>
    internal static int IndexOf(ReadOnlySpan<char> text, ReadOnlySpan<char> value, int startIndex, StringComparison comparison)
    {
        if ((uint)startIndex > (uint)text.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        int found = Find(text.Slice(startIndex), value, comparison);
        return found < 0 ? -1 : found + startIndex;
    }

    /// <summary><c>string.IndexOf(value, startIndex)</c> for a char on <paramref name="text"/>.</summary>
    internal static int IndexOf(ReadOnlySpan<char> text, char value, int startIndex)
    {
        if ((uint)startIndex > (uint)text.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        int found = text.Slice(startIndex).IndexOf(value);
        return found < 0 ? -1 : found + startIndex;
    }

    /// <summary>
    /// <c>string.LastIndexOf(value, startIndex, comparison)</c> on <paramref name="text"/>: the search covers
    /// <c>[0, startIndex]</c>, with .NET's fix-up for <c>startIndex == Length</c> (as in <c>CompareInfo.LastIndexOf</c>).
    /// </summary>
    internal static int LastIndexOf(ReadOnlySpan<char> text, ReadOnlySpan<char> value, int startIndex, StringComparison comparison)
    {
        int count = startIndex + 1;
        int length = text.Length;
    TryAgain:
        if ((uint)startIndex >= (uint)length)
        {
            if (startIndex == -1 && length == 0)
            {
                count = 0;
            }
            else if (startIndex == length)
            {
                startIndex--;
                if (count > 0) count--;
                goto TryAgain;
            }
            else
            {
                ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
            }
        }
        int regionStart = startIndex - count + 1;
        if (regionStart < 0 || count < 0 || regionStart > length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
        int found = FindLast(text.Slice(regionStart, count), value, comparison);
        return found < 0 ? -1 : found + regionStart;
    }

    /// <summary><c>string.LastIndexOf(value, startIndex)</c> for a char on <paramref name="text"/>.</summary>
    internal static int LastIndexOf(ReadOnlySpan<char> text, char value, int startIndex)
    {
        if (text.IsEmpty) return -1;
        if ((uint)startIndex >= (uint)text.Length) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        return text.Slice(0, startIndex + 1).LastIndexOf(value);
    }

#if NET6_0_OR_GREATER
    /// <summary>
    /// The last occurrence of a value that isn't empty, ignoring case. The runtime compares at every position; this compares only
    /// where the value's first character stands, in either case, and leaves the rest to the runtime when it stands almost everywhere.
    /// </summary>
    internal static int LastIndexOfIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        char first = value[0];
        // Ignoring case, an ASCII letter equals only its two forms.
        if (first < 0x80 && value.Length <= text.Length)
        {
            char other = (uint)((first | 0x20) - 'a') <= 'z' - 'a' ? (char)(first ^ 0x20) : first;
            int starts = text.Length - value.Length + 1, credit = MissCredit;
            while (true)
            {
                int at = text.Slice(0, starts).LastIndexOfAny(first, other);
                if (at < 0) return -1;
                if (text.Slice(at, value.Length).Equals(value, StringComparison.OrdinalIgnoreCase)) return at;
                credit += starts - at - MissCost;
                starts = at;
                if (starts == 0) return -1;
                if (credit < 0) break;
            }
            text = text.Slice(0, starts - 1 + value.Length);
        }
        return text.LastIndexOf(value, StringComparison.OrdinalIgnoreCase);
    }

#if NET8_0_OR_GREATER
    /// <summary>With text this much longer than the value, <see cref="IndexOfIgnoreCase"/> leaves the search to the runtime.</summary>
#if NET10_0_OR_GREATER
    private const int ShortIgnoreCase = 7;
#else
    private const int ShortIgnoreCase = 8;
#endif

    /// <summary>The first occurrence of a value, ignoring case; an empty value matches at 0.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal static int IndexOfIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> value) =>
        // The runtime searches in vectors when a match could start at 8 positions or more.
        text.Length - value.Length < ShortIgnoreCase ? ShortIndexOfIgnoreCase(text, value) : text.IndexOf(value, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The first occurrence of a value, ignoring case, by a plain loop: for short text, where the runtime's search costs
    /// more to start. An ASCII character equals only its own two forms, so the runtime is needed only when the value has another
    /// character before the first difference.
    /// </summary>
    internal static int ShortIndexOfIgnoreCase(ReadOnlySpan<char> text, ReadOnlySpan<char> value)
    {
        if (value.IsEmpty) return 0;
        char first = value[0];
        if (first > 0x7F) return text.IndexOf(value, StringComparison.OrdinalIgnoreCase);
        char other = char.IsAsciiLetter(first) ? (char)(first ^ 0x20) : first;
        for (int i = 0; i <= text.Length - value.Length; i++)
        {
            char c = text[i];
            if (c != first && c != other) continue;
            int k = 1;
            for (; k < value.Length; k++)
            {
                char v = value[k], t = text[i + k];
                if (v > 0x7F)
                {
                    if (text.Slice(i + k, value.Length - k).Equals(value.Slice(k), StringComparison.OrdinalIgnoreCase)) return i;
                    break;
                }
                if (v != t && ((v ^ t) != 0x20 || !char.IsAsciiLetter(v))) break;
            }
            if (k == value.Length) return i;
        }
        return -1;
    }
#endif

    // A comparison that fails costs about as much as the runtime takes for this many positions, and some are always allowed.
    private const int MissCost = 6, MissCredit = 12;
#endif
}
