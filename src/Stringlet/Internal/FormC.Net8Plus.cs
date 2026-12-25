#if NET8_0_OR_GREATER
using System;

namespace Stringlets;

internal static partial class FormC
{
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
}
#endif
