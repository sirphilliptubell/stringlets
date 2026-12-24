#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// PadLeft and PadRight on .NET Framework, where getting a span over the new string and copying into it are slow. The
    /// fields are copied to locals and checked against their own string, and the copy is bounded by the room left in the
    /// result, so a torn view throws instead of reading or writing outside a string.
    /// </summary>
    private unsafe string PadFramework(int totalWidth, char paddingChar, bool left)
    {
        string text = _value ?? string.Empty;
        int start = _start, length = _length;
        int count = totalWidth - length;
        if ((uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(totalWidth));
        string result = new('\0', totalWidth);
        fixed (char* destination = result)
        fixed (char* source = text)
        {
            char* copy = left ? destination + count : destination, pad = left ? destination : destination + length;
            Buffer.MemoryCopy(source + start, copy, (long)length * sizeof(char), (long)length * sizeof(char));
            ulong four = paddingChar * 0x0001_0001_0001_0001UL;
            int i = 0;
            for (; count - i >= 4; i += 4) *(ulong*)(pad + i) = four;
            for (; i < count; i++) pad[i] = paddingChar;
        }
        return result;
    }
}
#endif
