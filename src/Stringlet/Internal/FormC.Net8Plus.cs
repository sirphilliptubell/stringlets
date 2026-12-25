#if NET8_0_OR_GREATER
using System;
using System.Text;
using System.Threading;

namespace Stringlets;

/// <summary>
/// Normalization form C of text whose combining marks each follow one character below U+0300, as in decomposed Latin text. Such a
/// character starts a part that form C treats by itself, so the text is its pairs, one after another. The runtime says what each
/// pair becomes, once.
/// </summary>
internal static class FormC
{
    /// <summary>The first combining mark. All characters below it are in form C as they are, and none joins the one before it.</summary>
    internal const char FirstMark = '\u0300';

    private const int MarkCount = 0x70;

    /// <summary>In a table: not asked yet, and a pair that becomes something other than one character or itself.</summary>
    private const char Unknown = '\0', Other = '\u0001';

    /// <summary>For each mark, what it makes of each character below U+0300: one character, or the mark itself where the pair stays.</summary>
    private static readonly char[]?[] Tables = new char[]?[MarkCount];

    /// <summary>
    /// Counts the pairs that become one character, or stops at the first when <paramref name="any"/> is enough. False when the text,
    /// which isn't empty, holds anything but such pairs and characters below U+0300; then the runtime has to look at it.
    /// </summary>
    internal static bool TryCountComposed(ReadOnlySpan<char> text, bool any, out int composed)
    {
        composed = 0;
        // Text that starts or ends in another alphabet, without a search.
        if (text[0] >= FirstMark || text[^1] >= FirstMark + MarkCount) return false;
        int at = 0;
        while (true)
        {
            int next = text.Slice(at).IndexOfAnyInRange(FirstMark, char.MaxValue);
            if (next < 0) return true;
            at += next;
            char mark = text[at], letter = text[at - 1];
            if (mark >= FirstMark + MarkCount || letter >= FirstMark) return false;
            if (at + 1 < text.Length && text[at + 1] >= FirstMark) return false;
            char result = Compose(letter, mark);
            if (result == Other) return false;
            at++;
            if (result != mark)
            {
                composed++;
                // Text that isn't valid throws, whatever comes before.
                if (any) return !text.Slice(at).ContainsAnyInRange('\uD800', char.MaxValue);
            }
        }
    }

    /// <summary>The form C of text that <see cref="TryCountComposed"/> counted.</summary>
    internal static string Compose(ReadOnlySpan<char> text, int composed)
    {
        string result = StringFactory.AllocateForFill(text.Length - composed, out Span<char> rest);
        while (true)
        {
            int at = composed == 0 ? -1 : text.IndexOfAnyInRange(FirstMark, char.MaxValue);
            if (at < 0) break;
            text.Slice(0, at).CopyTo(rest);
            char mark = text[at], pair = Compose(text[at - 1], mark);
            if (pair != mark)
            {
                rest[at - 1] = pair;
                composed--;
                rest = rest.Slice(at);
            }
            else
            {
                rest[at] = mark;
                rest = rest.Slice(at + 1);
            }
            text = text.Slice(at + 1);
        }
        text.CopyTo(rest);
        return result;
    }

    private static char Compose(char letter, char mark)
    {
        char[]? table = Tables[mark - FirstMark];
        if (table is not null && table[letter] is not Unknown and char known) return known;
        return Ask(letter, mark);
    }

    private static char Ask(char letter, char mark)
    {
        string pair = new([letter, mark]), normalized = pair.Normalize(NormalizationForm.FormC);
        char result = normalized.Length == 1 ? normalized[0] : normalized == pair ? mark : Other;
        char[] table = Tables[mark - FirstMark] ?? Interlocked.CompareExchange(ref Tables[mark - FirstMark], new char[FirstMark], null) ?? Tables[mark - FirstMark]!;
        table[letter] = result;
        return result;
    }
}
#endif
