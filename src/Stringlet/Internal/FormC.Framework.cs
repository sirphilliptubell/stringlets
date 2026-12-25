#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

/// <summary>
/// On .NET Framework, over the pinned string of a view. Both methods check the range against that string first and never read or
/// write outside it.
/// </summary>
internal static partial class FormC
{
    private const ulong EachChar = 0x0001_0001_0001_0001UL;

    /// <summary>As on .NET 8: counts the pairs that become one character, or stops at the first when <paramref name="any"/> is enough.</summary>
    internal static unsafe bool TryCountComposed(string text, int start, int length, bool any, out int composed)
    {
        composed = 0;
        Stringlet.CheckRange(text, start, length);
        fixed (char* chars = text)
        {
            char* c = chars + start;
            if (length == 0 || c[0] >= FirstMark || c[length - 1] >= FirstMark + MarkCount) return false;
            int at = 0;
            while (true)
            {
                at = IndexOfNotBelow(FirstMark, c, at, length);
                if (at == length) return true;
                char mark = c[at], letter = c[at - 1];
                if (mark >= FirstMark + MarkCount || letter >= FirstMark) return false;
                if (at + 1 < length && c[at + 1] >= FirstMark) return false;
                char result = Compose(letter, mark);
                if (result == Other) return false;
                at++;
                if (result != mark)
                {
                    composed++;
                    // Text that isn't valid throws, whatever comes before; only characters far above U+8000 can make it so.
                    if (any) return IndexOfNotBelow('\u8000', c, at, length) == length;
                }
            }
        }
    }

    /// <summary>The form C of text that <see cref="TryCountComposed"/> counted.</summary>
    internal static unsafe string Compose(string text, int start, int length, int composed)
    {
        Stringlet.CheckRange(text, start, length);
        string result = new('\0', length - composed);
        fixed (char* chars = text)
        fixed (char* destination = result)
        {
            char* c = chars + start;
            int at = 0, to = 0;
            while (composed != 0)
            {
                int next = IndexOfNotBelow(FirstMark, c, at, length);
                Copy(c + at, destination + to, next - at);
                to += next - at;
                char mark = c[next], pair = Compose(c[next - 1], mark);
                if (pair != mark)
                {
                    destination[to - 1] = pair;
                    composed--;
                }
                else
                {
                    destination[to++] = mark;
                }
                at = next + 1;
            }
            Copy(c + at, destination + to, length - at);
        }
        return result;
    }

    private static unsafe void Copy(char* source, char* destination, int length)
    {
        if (length >= 32)
        {
            System.Buffer.MemoryCopy(source, destination, (long)length * sizeof(char), (long)length * sizeof(char));
            return;
        }
        int i = 0;
        for (; i <= length - 4; i += 4) *(ulong*)(destination + i) = *(ulong*)(source + i);
        for (; i < length; i++) destination[i] = source[i];
    }

    /// <summary>The first character from <paramref name="at"/> on that is <paramref name="limit"/> or above, or <paramref name="length"/>. The limit is at most U+8000.</summary>
    private static unsafe int IndexOfNotBelow(char limit, char* c, int at, int length)
    {
        // ASCII text by its own shorter test, sixteen characters at a time.
        if (length - at >= 32)
        {
            while (at <= length - 16 && ((*(ulong*)(c + at) | *(ulong*)(c + at + 4) | *(ulong*)(c + at + 8) | *(ulong*)(c + at + 12)) & 0xFF80_FF80_FF80_FF80UL) == 0) at += 16;
        }
        // Adding this sets bit 15 of a character from the limit on. It overflows into the next only where the character's own bit 15
        // is set.
        ulong toBit15 = (0x8000 - (ulong)limit) * EachChar;
        for (; at <= length - 4; at += 4)
        {
            ulong x = *(ulong*)(c + at);
            if (((x | (x + toBit15)) & 0x8000 * EachChar) != 0) break;
        }
        while (at < length && c[at] < limit) at++;
        return at;
    }
}
#endif
