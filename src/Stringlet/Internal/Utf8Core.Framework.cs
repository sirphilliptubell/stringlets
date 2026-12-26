#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
using System;

namespace Stringlets;

// UTF-8 over a pinned string, for .NET Framework, where a portable span costs a call per character. The runtime's own
// pointer encoder is slower than this on short and on accented text.
internal static partial class Utf8Core
{
    // Set in a ulong of four characters when any of them is not ASCII.
    private const ulong NonAsciiBits = 0xFF80_FF80_FF80_FF80UL;

    // Repeats a 16-bit value in each of the four characters of a ulong.
    private const ulong EachChar = 0x0001_0001_0001_0001UL;

    /// <summary>
    /// <see cref="TryEncode(ReadOnlySpan{char}, Span{byte}, out int)"/> over a window of a string. The window is checked
    /// against that string, so a torn view can't read past it.
    /// </summary>
    public static unsafe bool TryEncode(string value, int start, int length, Span<byte> destination, out int bytesWritten)
    {
        if ((uint)start > (uint)value.Length || (uint)length > (uint)(value.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        fixed (char* text = value)
        {
            if (!AlwaysFits(length, destination.Length) && CountPinned(text + start, length) > destination.Length)
            {
                bytesWritten = 0;
                return false;
            }
            fixed (byte* d = destination) bytesWritten = EncodePinned(text + start, length, d, destination.Length);
            return true;
        }
    }

    /// <summary><see cref="GetByteCount(ReadOnlySpan{char})"/> over a window of a string, checked as in <c>TryEncode</c>.</summary>
    public static unsafe int GetByteCount(string value, int start, int length)
    {
        if ((uint)start > (uint)value.Length || (uint)length > (uint)(value.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        fixed (char* text = value) return checked((int)CountPinned(text + start, length));
    }

    /// <summary>A window of a string as a new UTF-8 array: counted, then encoded, both from the pinned string.</summary>
    public static unsafe byte[] ToArray(string value, int start, int length)
    {
        if ((uint)start > (uint)value.Length || (uint)length > (uint)(value.Length - start)) ThrowHelper.ThrowArgumentOutOfRange(nameof(start));
        fixed (char* text = value)
        {
            byte[] result = NewArray(checked((int)CountPinned(text + start, length)));
            fixed (byte* d = result) EncodePinned(text + start, length, d, result.Length);
            return result;
        }
    }

    /// <summary>
    /// The shortest span worth pinning, which costs about 20 ns on .NET Framework: accented text breaks even here, ASCII
    /// already at 16. The callers check it, because a check in <see cref="Encode"/> slows its loop down.
    /// </summary>
    public const int MinPinnedSpan = 48;

    /// <summary><see cref="Encode"/> for a span of at least <see cref="MinPinnedSpan"/> characters.</summary>
    public static unsafe int EncodePinned(ReadOnlySpan<char> source, Span<byte> destination)
    {
        fixed (char* text = source)
        fixed (byte* d = destination)
            return EncodePinned(text, source.Length, d, destination.Length);
    }

    /// <summary>The number of UTF-8 bytes of <paramref name="length"/> characters; an unpaired surrogate counts as U+FFFD.</summary>
    private static unsafe long CountPinned(char* source, int length)
    {
        long count = length;
        int i = 0;
        while (i <= length - 8 && ((*(ulong*)(source + i) | *(ulong*)(source + i + 4)) & NonAsciiBits) == 0) i += 8;
        while (i < length)
        {
            if (i <= length - 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & NonAsciiBits) == 0)
                {
                    i += 4;
                    continue;
                }
                // Bit 15 of each character: clear only for a surrogate, which leaves nothing of 0xD800 in its top five bits.
                ulong y = (x ^ (0xD800 * EachChar)) & (0xF800 * EachChar);
                if ((((y & (0x7FFF * EachChar)) + (0x7FFF * EachChar) | y) & (0x8000 * EachChar)) == 0x8000 * EachChar)
                {
                    // Bit 15 again: one more byte from U+0080 on, and another from U+0800 on. No sum reaches the next character.
                    ulong two = ((x & (0x7F80 * EachChar)) + (0x7F80 * EachChar) | x) & (0x8000 * EachChar);
                    ulong three = ((x & (0x7800 * EachChar)) + (0x7800 * EachChar) | x) & (0x8000 * EachChar);
                    count += (long)((((two >> 15) + (three >> 15)) * EachChar) >> 48);
                    i += 4;
                    continue;
                }
            }
            // The last characters, or four with a surrogate among them; a pair may end one past them.
            int stop = Math.Min(length, i + 4);
            do
            {
                char c = source[i++];
                if (c < 0x80) continue;
                if (c < 0x800) count++;
                else
                {
                    count += 2; // 3 bytes, or a pair's 4 for 2 characters
                    if (char.IsHighSurrogate(c) && i < length && char.IsLowSurrogate(source[i])) i++;
                }
            } while (i < stop);
        }
        return count;
    }

    /// <summary>
    /// Encodes <paramref name="length"/> characters and returns the bytes written. Each character is read once and each
    /// write is checked against <paramref name="capacity"/>: a builder's text can change after it was counted.
    /// </summary>
    private static unsafe int EncodePinned(char* source, int length, byte* destination, int capacity)
    {
        int i = 0;
        // ASCII from the start: one byte for each character.
        int ascii = Math.Min(length, capacity) - 8;
        while (i <= ascii)
        {
            ulong x = *(ulong*)(source + i), y = *(ulong*)(source + i + 4);
            if (((x | y) & NonAsciiBits) != 0) break;
            x |= x >> 8;
            y |= y >> 8;
            *(uint*)(destination + i) = (ushort)x | ((uint)(x >> 32) << 16);
            *(uint*)(destination + i + 4) = (ushort)y | ((uint)(y >> 32) << 16);
            i += 8;
        }
        int w = i;
        while (i < length)
        {
            if (length - i >= 4)
            {
                ulong x = *(ulong*)(source + i);
                if ((x & NonAsciiBits) == 0)
                {
                    if (capacity - w < 4) ThrowTooShort();
                    x |= x >> 8;
                    *(uint*)(destination + w) = (ushort)x | ((uint)(x >> 32) << 16);
                    i += 4;
                    w += 4;
                    continue;
                }
            }
            uint c = source[i++];
            if (c < 0x80)
            {
                if (w >= capacity) ThrowTooShort();
                destination[w++] = (byte)c;
                continue;
            }
            if (c < 0x800)
            {
                if (capacity - w < 2) ThrowTooShort();
                destination[w] = (byte)(0xC0 | (c >> 6));
                destination[w + 1] = (byte)(0x80 | (c & 0x3F));
                w += 2;
                continue;
            }
            if (c - 0xD800 < 0x800)
            {
                uint low;
                if (c < 0xDC00 && i < length && (low = (uint)source[i] - 0xDC00) < 0x400)
                {
                    if (capacity - w < 4) ThrowTooShort();
                    i++;
                    c = 0x10000 + ((c - 0xD800) << 10) + low;
                    destination[w] = (byte)(0xF0 | (c >> 18));
                    destination[w + 1] = (byte)(0x80 | ((c >> 12) & 0x3F));
                    destination[w + 2] = (byte)(0x80 | ((c >> 6) & 0x3F));
                    destination[w + 3] = (byte)(0x80 | (c & 0x3F));
                    w += 4;
                    continue;
                }
                c = 0xFFFD; // an unpaired surrogate
            }
            if (capacity - w < 3) ThrowTooShort();
            destination[w] = (byte)(0xE0 | (c >> 12));
            destination[w + 1] = (byte)(0x80 | ((c >> 6) & 0x3F));
            destination[w + 2] = (byte)(0x80 | (c & 0x3F));
            w += 3;
        }
        return w;
    }

    private static void ThrowTooShort() => ThrowHelper.ThrowArgument("Destination is too short.", "destination");
}
#endif
