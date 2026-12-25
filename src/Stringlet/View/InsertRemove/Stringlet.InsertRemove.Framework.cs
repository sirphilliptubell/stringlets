#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // .NET Framework paths for Remove and Insert: the fields are copied to locals and checked against their own string,
    // and the result has exactly the room those checked lengths need, so a torn view throws instead of reading past its string.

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
            PinnedCopy.Copy(source + start, destination, startIndex);
            PinnedCopy.Copy(insertedChars + valueStart, destination + startIndex, valueLength);
            PinnedCopy.Copy(source + start + startIndex, destination + startIndex + valueLength, length - startIndex);
        }
        return result;
    }
}
#endif
