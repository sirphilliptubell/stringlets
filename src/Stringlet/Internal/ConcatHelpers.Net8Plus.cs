#if NET8_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Stringlets;

/// <summary>Concat of short texts on .NET 8 and later, copied without a call for each.</summary>
internal static class ConcatHelpers
{
    /// <summary>Up to this length, a text is copied with two loads and two stores that may overlap.</summary>
    public const int Short = 16;

    public static string Two(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        string result = new('\0', first.Length + second.Length);
        ref char destination = ref MemoryMarshal.GetReference(result.AsSpan());
        CopyShort(ref MemoryMarshal.GetReference(first), ref destination, (uint)first.Length);
        CopyShort(ref MemoryMarshal.GetReference(second), ref Unsafe.Add(ref destination, first.Length), (uint)second.Length);
        return result;
    }

    /// <summary>
    /// Copies 1 to <see cref="Short"/> characters. An empty span, which only a torn view can have here, throws: its
    /// reference is null, and everything is read before anything is written.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void CopyShort(ref char source, ref char destination, nuint length)
    {
        ref byte s = ref Unsafe.As<char, byte>(ref source), d = ref Unsafe.As<char, byte>(ref destination);
        nuint last = length * 2;
        if (length >= 8)
        {
            last -= 16;
            Vector128<byte> a = Vector128.LoadUnsafe(ref s), b = Vector128.LoadUnsafe(ref s, last);
            a.StoreUnsafe(ref d);
            b.StoreUnsafe(ref d, last);
        }
        else if (length >= 4)
        {
            last -= 8;
            ulong a = Unsafe.ReadUnaligned<ulong>(ref s), b = Unsafe.ReadUnaligned<ulong>(ref Unsafe.AddByteOffset(ref s, last));
            Unsafe.WriteUnaligned(ref d, a);
            Unsafe.WriteUnaligned(ref Unsafe.AddByteOffset(ref d, last), b);
        }
        else if (length >= 2)
        {
            last -= 4;
            uint a = Unsafe.ReadUnaligned<uint>(ref s), b = Unsafe.ReadUnaligned<uint>(ref Unsafe.AddByteOffset(ref s, last));
            Unsafe.WriteUnaligned(ref d, a);
            Unsafe.WriteUnaligned(ref Unsafe.AddByteOffset(ref d, last), b);
        }
        else
        {
            destination = source;
        }
    }
}
#endif
