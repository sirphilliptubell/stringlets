#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // .NET Framework paths for Remove and Insert: the fields are copied to locals and checked against their own string,
    // and each copy is bounded by the room left in the result, so a torn view throws instead of reading past its string.

    private unsafe string RemoveFramework(int startIndex, int count)
    {
        string? text = _value;
        int start = _start, length = _length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)
            || (uint)startIndex > (uint)length || (uint)count > (uint)(length - startIndex))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        }
        int total = length - count;
        string result = new('\0', total);
        fixed (char* destination = result)
        fixed (char* source = text)
        {
            Buffer.MemoryCopy(source + start, destination, (long)total * sizeof(char), (long)startIndex * sizeof(char));
            Buffer.MemoryCopy(source + start + startIndex + count, destination + startIndex, (long)(total - startIndex) * sizeof(char), (long)(total - startIndex) * sizeof(char));
        }
        return result;
    }

    private unsafe string InsertFramework(int startIndex, in Stringlet value)
    {
        string? text = _value, inserted = value._value;
        int start = _start, length = _length, valueStart = value._start, valueLength = value._length;
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || (uint)startIndex > (uint)length
            || inserted is null || (uint)valueStart > (uint)inserted.Length || (uint)valueLength > (uint)(inserted.Length - valueStart))
        {
            ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        }
        long total = (long)length + valueLength;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        string result = new('\0', (int)total);
        fixed (char* destination = result)
        fixed (char* source = text)
        fixed (char* insertedChars = inserted)
        {
            Buffer.MemoryCopy(source + start, destination, total * sizeof(char), (long)startIndex * sizeof(char));
            Buffer.MemoryCopy(insertedChars + valueStart, destination + startIndex, (total - startIndex) * sizeof(char), (long)valueLength * sizeof(char));
            Buffer.MemoryCopy(source + start + startIndex, destination + startIndex + valueLength, (total - startIndex - valueLength) * sizeof(char), (long)(length - startIndex) * sizeof(char));
        }
        return result;
    }
}
#endif
