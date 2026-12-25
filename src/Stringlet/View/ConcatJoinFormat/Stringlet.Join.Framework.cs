#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;

namespace Stringlets;

public readonly partial struct Stringlet
{
    // Join over an array on .NET Framework, without a span over the separator, the array or the parts.

    private static unsafe Stringlet JoinArray(char separator, Stringlet[] values) =>
        DictionaryHashing.RuntimeHashes ? JoinSpans(new Stringlet(separator.ToString()), values) : JoinArray(&separator, 1, values);

    private static unsafe Stringlet JoinArray(in Stringlet separator, Stringlet[] values)
    {
        if (DictionaryHashing.RuntimeHashes) return JoinSpans(separator, values);
        string? text = separator._value;
        int start = separator._start, length = separator._length;
        if (length == 0) return JoinArray(null, 0, values);
        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(separator));
        fixed (char* chars = text) return JoinArray(chars + start, length, values);
    }

    // Out of line, so JoinArray has no span locals for .NET Framework to clear.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Stringlet JoinSpans(in Stringlet separator, Stringlet[] values) => JoinCore(separator.AsSpan(), values);

    /// <summary>
    /// Each part's fields are read once into locals and checked against their own string and the room left in the result, so
    /// a torn view, or an array that changes meanwhile, throws instead of reading or writing outside a string.
    /// </summary>
    private static unsafe Stringlet JoinArray(char* separator, int separatorLength, Stringlet[] values)
    {
        if (values.Length <= 1) return values.Length == 0 || values[0]._value is null ? Empty : values[0];
        long sum = (long)(values.Length - 1) * separatorLength;
        for (int i = 0; i < values.Length; i++) sum += values[i]._length;
        if (sum > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
        if (sum == 0) return Empty;

        int total = (int)sum;
        string result = new('\0', total);
        fixed (char* destination = result)
        {
            int pos = 0;
            for (int i = 0; i < values.Length; i++)
            {
                if (i != 0)
                {
                    if (separatorLength > total - pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                    // The usual separators are one or two characters.
                    if (separatorLength <= 2)
                    {
                        if (separatorLength != 0) destination[pos] = separator[0];
                        if (separatorLength == 2) destination[pos + 1] = separator[1];
                    }
                    else
                    {
                        Buffer.MemoryCopy(separator, destination + pos, (long)separatorLength * sizeof(char), (long)separatorLength * sizeof(char));
                    }
                    pos += separatorLength;
                }
                string? text = values[i]._value;
                int start = values[i]._start, length = values[i]._length;
                if (length == 0) continue;
                if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || length > total - pos)
                {
                    ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                }
                fixed (char* chars = text)
                {
                    char* from = chars + start, to = destination + pos;
                    if (length <= ShortJoinCopy)
                    {
                        int k = 0;
                        for (; length - k >= 4; k += 4) *(ulong*)(to + k) = *(ulong*)(from + k);
                        for (; k < length; k++) to[k] = from[k];
                    }
                    else
                    {
                        Buffer.MemoryCopy(from, to, (long)length * sizeof(char), (long)length * sizeof(char));
                    }
                }
                pos += length;
            }
        }
        return new Stringlet(result);
    }

    /// <summary>
    /// Join over part of an array. In a class of its own, because adding methods to the struct moved the code of others, and
    /// Concat and Join of whole arrays read 5-14 ns slower in the benchmarks with the same code.
    /// </summary>
    private static class RangeJoin
    {
        internal static unsafe Stringlet JoinRange(char separator, Stringlet[] values, int startIndex, int count)
        {
            CheckJoinRange(values, startIndex, count);
            if (DictionaryHashing.RuntimeHashes) return JoinRangeSpans(new Stringlet(separator.ToString()), values, startIndex, count);
            return JoinRange(&separator, 1, values, startIndex, count);
        }

        internal static unsafe Stringlet JoinRange(in Stringlet separator, Stringlet[] values, int startIndex, int count)
        {
            CheckJoinRange(values, startIndex, count);
            if (DictionaryHashing.RuntimeHashes) return JoinRangeSpans(separator, values, startIndex, count);
            string? text = separator._value;
            int start = separator._start, length = separator._length;
            if (length == 0) return JoinRange(null, 0, values, startIndex, count);
            if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(separator));
            fixed (char* chars = text) return JoinRange(chars + start, length, values, startIndex, count);
        }

        // Out of line, so JoinRange has no span locals for .NET Framework to clear.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Stringlet JoinRangeSpans(in Stringlet separator, Stringlet[] values, int startIndex, int count) =>
            JoinCore(separator.AsSpan(), new ReadOnlySpan<Stringlet>(values, startIndex, count));

        /// <summary>
        /// As <see cref="JoinArray(char*, int, Stringlet[])"/>, for part of an array: a method of its own, because a start and an
        /// end made whole arrays slower.
        /// </summary>
        private static unsafe Stringlet JoinRange(char* separator, int separatorLength, Stringlet[] values, int first, int count)
        {
            if (count <= 1) return count == 0 || values[first]._value is null ? Empty : values[first];
            int end = first + count;
            long sum = (long)(count - 1) * separatorLength;
            for (int k = first; k < end; k++) sum += values[k]._length;
            if (sum > int.MaxValue) ThrowHelper.ThrowOutOfMemory();
            if (sum == 0) return Empty;

            int total = (int)sum;
            string result = new('\0', total);
            fixed (char* destination = result)
            {
                int pos = 0;
                int i = first;
                while (true)
                {
                    string? text = values[i]._value;
                    int start = values[i]._start, length = values[i]._length;
                    if (length != 0)
                    {
                        if (text is null || (uint)start > (uint)text.Length || (uint)length > (uint)(text.Length - start) || length > total - pos)
                        {
                            ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                        }
                        fixed (char* chars = text)
                        {
                            char* from = chars + start, to = destination + pos;
                            if (length <= ShortJoinCopy)
                            {
                                int k = 0;
                                for (; length - k >= 4; k += 4) *(ulong*)(to + k) = *(ulong*)(from + k);
                                for (; k < length; k++) to[k] = from[k];
                            }
                            else
                            {
                                Buffer.MemoryCopy(from, to, (long)length * sizeof(char), (long)length * sizeof(char));
                            }
                        }
                        pos += length;
                    }
                    if (++i == end) break;

                    if (separatorLength > total - pos) ThrowHelper.ThrowArgumentOutOfRange(nameof(values));
                    // The usual separators are one or two characters.
                    if (separatorLength <= 2)
                    {
                        if (separatorLength != 0) destination[pos] = separator[0];
                        if (separatorLength == 2) destination[pos + 1] = separator[1];
                    }
                    else
                    {
                        Buffer.MemoryCopy(separator, destination + pos, (long)separatorLength * sizeof(char), (long)separatorLength * sizeof(char));
                    }
                    pos += separatorLength;
                }
            }
            return new Stringlet(result);
        }

        private static void CheckJoinRange(Stringlet[] value, int startIndex, int count)
        {
            if (value is null) ThrowHelper.ThrowArgumentNull(nameof(value));
            if (startIndex < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
            if (count < 0) ThrowHelper.ThrowArgumentOutOfRange(nameof(count));
            if (startIndex > value.Length - count) ThrowHelper.ThrowArgumentOutOfRange(nameof(startIndex));
        }
    }

    /// <summary>Up to this many characters, a loop copies a part faster than <c>Buffer.MemoryCopy</c>.</summary>
    private const int ShortJoinCopy = 16;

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
