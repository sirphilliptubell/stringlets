#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
namespace Stringlets;

public readonly partial struct Stringlet
{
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
}
#endif
