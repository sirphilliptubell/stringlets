#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>The length from which the ASCII scans read sixteen characters at a time; shorter text gains nothing from it.</summary>
    private const int WideAsciiFrom = 32;

    /// <summary>
    /// <see cref="IsAsciiView"/> on .NET Framework: eight characters at a time, as two 64-bit reads. The fields are
    /// copied to locals and checked against their own string first, so a torn view throws instead of reading past it.
    /// </summary>
    private unsafe bool IsAsciiFramework()
    {
        string? text = _value;
        int start = _start, length = _length;
        if (length == 0) return true;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange("this");
        fixed (char* chars = text)
        {
            char* c = chars + start;
            int i = 0;
            if (length >= WideAsciiFrom)
            {
                while (i <= length - 16 && ((*(ulong*)(c + i) | *(ulong*)(c + i + 4) | *(ulong*)(c + i + 8) | *(ulong*)(c + i + 12)) & 0xFF80_FF80_FF80_FF80UL) == 0) i += 16;
            }
            for (; i <= length - 8; i += 8)
            {
                if (((*(ulong*)(c + i) | *(ulong*)(c + i + 4)) & 0xFF80_FF80_FF80_FF80UL) != 0) return false;
            }
            for (; i < length; i++)
            {
                if (c[i] > 0x7F) return false;
            }
        }
        return true;
    }

    /// <summary>
    /// The first character that text in form C may not hold as it is, or that joins the one before it. Unicode keeps all text
    /// below it in form C, in every version.
    /// </summary>
    private const char FirstCombiningMark = '\u0300';

    /// <summary><see cref="IsBelowCombiningMarks"/> on .NET Framework, read as <see cref="IsAsciiFramework"/> reads.</summary>
    private unsafe bool IsBelowCombiningMarksFramework()
    {
        const ulong ToBit15 = (0x8000 - FirstCombiningMark) * EachChar;
        int start = _start, length = _length;
        if (length == 0) return true;
        string text = _value!;
        CheckRange(text, start, length);
        fixed (char* chars = text)
        {
            char* c = chars + start;
            if (c[0] >= FirstCombiningMark || c[length - 1] >= FirstCombiningMark) return false;
            int i = 0;
            // ASCII text by its own shorter test, up to the first other character.
            if (length >= WideAsciiFrom)
            {
                while (i <= length - 16 && ((*(ulong*)(c + i) | *(ulong*)(c + i + 4) | *(ulong*)(c + i + 8) | *(ulong*)(c + i + 12)) & 0xFF80_FF80_FF80_FF80UL) == 0) i += 16;
            }
            while (i <= length - 8 && ((*(ulong*)(c + i) | *(ulong*)(c + i + 4)) & 0xFF80_FF80_FF80_FF80UL) == 0) i += 8;
            for (; i <= length - 8; i += 8)
            {
                // A sum sets bit 15 of a character from U+0300 on. It overflows into the next only from U+8300 on, where the
                // character's own bit 15 is set.
                ulong x = *(ulong*)(c + i), y = *(ulong*)(c + i + 4);
                if (((x | (x + ToBit15) | y | (y + ToBit15)) & 0x8000 * EachChar) != 0) return false;
            }
            for (; i < length; i++)
            {
                if (c[i] >= FirstCombiningMark) return false;
            }
        }
        return true;
    }
}
#endif
