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

    /// <summary>The overload that arrays bind to: a join without a separator, except that a single view with text is returned as it is.</summary>
    private static unsafe Stringlet ConcatViews(Stringlet[] values)
    {
        if (DictionaryHashing.RuntimeHashes) return ConcatViews(values.AsSpan());
        int nonEmpty = 0, last = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (values[i]._length == 0) continue;
            nonEmpty++;
            last = i;
        }
        return nonEmpty == 1 ? values[last] : nonEmpty == 0 ? Empty : JoinArray(null, 0, values);
    }

    /// <summary>Three or four views; <paramref name="str3"/> is empty for three. As above.</summary>
    private static unsafe string ConcatFramework(in Stringlet str0, in Stringlet str1, in Stringlet str2, in Stringlet str3)
    {
        string text0 = str0._value ?? string.Empty, text1 = str1._value ?? string.Empty, text2 = str2._value ?? string.Empty, text3 = str3._value ?? string.Empty;
        int start0 = str0._start, start1 = str1._start, start2 = str2._start, start3 = str3._start;
        int length0 = str0._length, length1 = str1._length, length2 = str2._length, length3 = str3._length;
        CheckRange(text0, start0, length0);
        CheckRange(text1, start1, length1);
        CheckRange(text2, start2, length2);
        CheckRange(text3, start3, length3);
        long total = (long)length0 + length1 + length2 + length3;
        if (total > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        string result = new('\0', (int)total);
        fixed (char* destination = result)
        {
            char* d = destination;
            fixed (char* source = text0) PinnedCopy.Copy(source + start0, d, length0);
            d += length0;
            fixed (char* source = text1) PinnedCopy.Copy(source + start1, d, length1);
            d += length1;
            fixed (char* source = text2) PinnedCopy.Copy(source + start2, d, length2);
            d += length2;
            fixed (char* source = text3) PinnedCopy.Copy(source + start3, d, length3);
        }
        return result;
    }
}
#endif
