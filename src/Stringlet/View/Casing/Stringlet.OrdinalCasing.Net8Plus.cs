#if NET8_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Stringlets;

public readonly partial struct Stringlet
{
    /// <summary>
    /// For at least eight characters: ASCII text eight at a time, the last eight overlapping the ones before. From the first
    /// eight that hold another character, the rest goes to <see cref="OrdinalCasing.Change"/>.
    /// </summary>
    private Stringlet ChangeCaseOrdinal(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length, lastBlock = n - Vector128<ushort>.Count;
        ref ushort s = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(src));
        Vector128<short> belowFirst = Vector128.Create((short)((toUpper ? 'a' : 'A') - 1)), aboveLast = Vector128.Create((short)((toUpper ? 'z' : 'Z') + 1));

        // The first eight characters with one that changes or is not ASCII.
        int i = 0;
        while (true)
        {
            Vector128<ushort> chars = Vector128.LoadUnsafe(ref s, (nuint)i);
            if (((chars & Vector128.Create((ushort)0xFF80)) | CaseBits(chars, belowFirst, aboveLast)) != Vector128<ushort>.Zero) break;
            if (i == lastBlock) return this;
            i = Math.Min(i + Vector128<ushort>.Count, lastBlock);
        }

        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref ushort d = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(destination));
        if (i != 0) src.Slice(0, i).CopyTo(destination);
        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<short> belowFirst2 = Vector256.Create(belowFirst, belowFirst), aboveLast2 = Vector256.Create(aboveLast, aboveLast);
            for (; i <= n - Vector256<ushort>.Count; i += Vector256<ushort>.Count)
            {
                Vector256<ushort> chars = Vector256.LoadUnsafe(ref s, (nuint)i);
                if ((chars & Vector256.Create((ushort)0xFF80)) != Vector256<ushort>.Zero) goto Rest;
                Vector256<short> letters = Vector256.GreaterThan(chars.AsInt16(), belowFirst2) & Vector256.LessThan(chars.AsInt16(), aboveLast2);
                (chars ^ (letters.AsUInt16() & Vector256.Create((ushort)0x20))).StoreUnsafe(ref d, (nuint)i);
            }
            if (i == n) goto Done;
        }
        for (; i < lastBlock; i += Vector128<ushort>.Count)
        {
            Vector128<ushort> chars = Vector128.LoadUnsafe(ref s, (nuint)i);
            if ((chars & Vector128.Create((ushort)0xFF80)) != Vector128<ushort>.Zero) goto Rest;
            (chars ^ CaseBits(chars, belowFirst, aboveLast)).StoreUnsafe(ref d, (nuint)i);
        }
        {
            Vector128<ushort> chars = Vector128.LoadUnsafe(ref s, (nuint)lastBlock);
            if ((chars & Vector128.Create((ushort)0xFF80)) != Vector128<ushort>.Zero) goto Rest;
            (chars ^ CaseBits(chars, belowFirst, aboveLast)).StoreUnsafe(ref d, (nuint)lastBlock);
            goto Done;
        }
    Rest:
        OrdinalCasing.Change(src.Slice(i), destination.Slice(i), toUpper);
    Done:
        return new Stringlet(result);
    }

    /// <summary>0x20 for each character between the bounds, which are ASCII, and 0 for the others.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<ushort> CaseBits(Vector128<ushort> chars, Vector128<short> belowFirst, Vector128<short> aboveLast) =>
        (Vector128.GreaterThan(chars.AsInt16(), belowFirst) & Vector128.LessThan(chars.AsInt16(), aboveLast)).AsUInt16() & Vector128.Create((ushort)0x20);

    /// <summary>For fewer than eight characters.</summary>
    private Stringlet ChangeCaseOrdinalShort(bool toUpper)
    {
        ReadOnlySpan<char> src = AsSpan();
        int n = src.Length;
        ref char s = ref MemoryMarshal.GetReference(src);
        char firstLetter = toUpper ? 'a' : 'A';
        ulong first = firstLetter * 0x0001_0001_0001_0001UL;
        ulong end = (firstLetter + 26UL) * 0x0001_0001_0001_0001UL;

        // The first character that changes or is not ASCII.
        int i = 0;
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0 || CaseBits(chars, first, end) != 0) break;
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80 || (uint)(c - firstLetter) < 26) break;
        }
        if (i == n) return this;

        string result = StringFactory.AllocateForFill(n, out Span<char> destination);
        ref char d = ref MemoryMarshal.GetReference(destination);
        src.Slice(0, i).CopyTo(destination);
        for (; i <= n - 4; i += 4)
        {
            ulong chars = Unsafe.ReadUnaligned<ulong>(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref s, i)));
            if ((chars & AsciiLanes) != 0) break;
            Unsafe.WriteUnaligned(ref Unsafe.As<char, byte>(ref Unsafe.Add(ref d, i)), chars ^ CaseBits(chars, first, end));
        }
        for (; i < n; i++)
        {
            char c = Unsafe.Add(ref s, i);
            if (c >= 0x80)
            {
                OrdinalCasing.Change(src.Slice(i), destination.Slice(i), toUpper);
                break;
            }
            Unsafe.Add(ref d, i) = (uint)(c - firstLetter) < 26 ? (char)(c ^ 0x20) : c;
        }
        return new Stringlet(result);
    }
}
#endif
