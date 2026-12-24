#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// <see cref="JoinCore(ReadOnlySpan{char}, ReadOnlySpan{Stringlet})"/>'s result on .NET Framework, copied with
    /// <c>Buffer.MemoryCopy</c> from each part's string. Each view is copied to a local and its range checked
    /// against that local's string, and every copy is bounded by the room left in the result, so a torn view throws.
    /// </summary>
    private static unsafe string JoinFramework(ReadOnlySpan<char> separator, ReadOnlySpan<Stringlet> values, int total)
    {
        string result = new('\0', total);
        fixed (char* destination = result)
        fixed (char* sep = separator)
        {
            int pos = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (i != 0)
                {
                    Buffer.MemoryCopy(sep, destination + pos, (long)(total - pos) * sizeof(char), (long)separator.Length * sizeof(char));
                    pos += separator.Length;
                }
                Stringlet part = values[i];
                string? text = part._value;
                int start = part._start, length = part._length;
                if (length == 0) continue;
                if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                fixed (char* source = text)
                {
                    Buffer.MemoryCopy(source + start, destination + pos, (long)(total - pos) * sizeof(char), (long)length * sizeof(char));
                }
                pos += length;
            }
        }
        return result;
    }
}
#endif
