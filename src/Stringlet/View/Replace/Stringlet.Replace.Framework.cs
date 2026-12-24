#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

// Replace(char, char) on .NET Framework, where indexing a portable span costs a call per character. The text is read from
// the pinned string, four characters at a time, after its range is checked against the string held in the parameter, so
// a torn view can't read past it.
public readonly partial struct Stringlet
{
    private const ulong EachChar = 0x0001_0001_0001_0001UL;
    private const ulong LowBits = 0x7FFF_7FFF_7FFF_7FFFUL;

    /// <summary>A new string with every <paramref name="oldChar"/> replaced.</summary>
    private static unsafe string ReplacePinned(string text, int start, int length, char oldChar, char newChar)
    {
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        ulong old = oldChar * EachChar;
        fixed (char* p = text)
        {
            char* s = p + start;
            string result = new('\0', length);
            ulong change = (ulong)(uint)(oldChar ^ newChar) * EachChar;
            fixed (char* d = result)
            {
                int i = 0;
                for (; length - i >= 4; i += 4)
                {
                    // (x & LowBits) + LowBits | x has a character's top bit clear only when that character of x is 0.
                    ulong c = *(ulong*)(s + i), x = c ^ old;
                    ulong matches = (~(((x & LowBits) + LowBits) | x) & ~LowBits) >> 15; // 1 in each matching character
                    *(ulong*)(d + i) = c ^ (matches * 0xFFFF & change);
                }
                for (; i < length; i++)
                {
                    char c = s[i];
                    d[i] = c == oldChar ? newChar : c;
                }
            }
            return result;
        }
    }
}
#endif
