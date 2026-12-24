#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// The two-view <see cref="Concat(Stringlet, Stringlet)"/> on .NET Framework, copied as in <see cref="JoinFramework"/>:
    /// each view's fields are copied to locals and its range checked against its own string, so a torn view throws. By
    /// reference, because copying the two views costs several ns.
    /// </summary>
    private static unsafe string ConcatFramework(in Stringlet str0, in Stringlet str1)
    {
        string? text0 = str0._value, text1 = str1._value;
        int start0 = str0._start, length0 = str0._length, start1 = str1._start, length1 = str1._length;
        if (text0 is null || (uint)start0 > (uint)text0.Length || (uint)length0 > (uint)(text0.Length - start0)) ThrowHelper.ThrowArgumentOutOfRange(nameof(str0));
        if (text1 is null || (uint)start1 > (uint)text1.Length || (uint)length1 > (uint)(text1.Length - start1)) ThrowHelper.ThrowArgumentOutOfRange(nameof(str1));
        long total = (long)length0 + length1;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        string result = new('\0', (int)total);
        fixed (char* destination = result)
        fixed (char* source0 = text0)
        fixed (char* source1 = text1)
        {
            Buffer.MemoryCopy(source0 + start0, destination, total * sizeof(char), (long)length0 * sizeof(char));
            Buffer.MemoryCopy(source1 + start1, destination + length0, (total - length0) * sizeof(char), (long)length1 * sizeof(char));
        }
        return result;
    }
}
#endif
