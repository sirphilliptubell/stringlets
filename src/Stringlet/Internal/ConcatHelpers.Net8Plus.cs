#if NET8_0_OR_GREATER
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace Stringlets;

/// <summary>Concat and Insert of short texts on .NET 8 and later, copied without a call for each.</summary>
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

#if NET10_0_OR_GREATER
    /// <summary>A range of <paramref name="text"/> padded at its end to <paramref name="width"/>.</summary>
    public static string PadRight(string? text, int start, int length, int width, char padding) =>
        string.Create(width, (text, start, length, padding), static (destination, s) =>
        {
            s.text.AsSpan(s.start, s.length).CopyTo(destination);
            destination.Slice(s.length).Fill(s.padding);
        });

    /// <summary><paramref name="text"/>, of 1 to <see cref="Short"/> characters, padded at its end to <paramref name="width"/>.</summary>
    public static string PadRight(ReadOnlySpan<char> text, int width, char padding)
    {
        string result = new(padding, width);
        CopyShort(ref MemoryMarshal.GetReference(text), ref MemoryMarshal.GetReference(result.AsSpan()), (uint)text.Length);
        return result;
    }
#endif

    /// <summary><paramref name="text"/> with <paramref name="value"/> at <paramref name="index"/>; no part is longer than <see cref="Short"/>.</summary>
    public static string Insert(ReadOnlySpan<char> text, int index, ReadOnlySpan<char> value)
    {
        string result = new('\0', text.Length + value.Length);
        ref char destination = ref MemoryMarshal.GetReference(result.AsSpan());
        ReadOnlySpan<char> before = text.Slice(0, index), after = text.Slice(index);
        if (before.Length != 0) CopyShort(ref MemoryMarshal.GetReference(before), ref destination, (uint)before.Length);
        CopyShort(ref MemoryMarshal.GetReference(value), ref Unsafe.Add(ref destination, index), (uint)value.Length);
        if (after.Length != 0) CopyShort(ref MemoryMarshal.GetReference(after), ref Unsafe.Add(ref destination, index + value.Length), (uint)after.Length);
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
