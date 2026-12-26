using System;
#if NET6_0_OR_GREATER
using System.Text;
#endif

namespace Stringlets;

/// <summary>
/// UTF-16 to UTF-8 transcoding with <see cref="System.Text.Encoding.UTF8"/>'s results: an unpaired surrogate becomes
/// U+FFFD. Uses the runtime's vectorized transcoder where it exists, and a scalar loop on netstandard2.0.
/// </summary>
internal static partial class Utf8Core
{
    /// <summary>The most UTF-8 bytes one UTF-16 char can produce (a surrogate pair is 2 chars, 4 bytes).</summary>
    public const int MaxBytesPerChar = 3;

    /// <summary>True when <paramref name="destinationLength"/> holds any encoding of <paramref name="charCount"/> chars.</summary>
    public static bool AlwaysFits(int charCount, int destinationLength) => destinationLength / MaxBytesPerChar >= charCount;

    /// <summary>Returns the number of bytes <paramref name="source"/> encodes to.</summary>
    /// <exception cref="OverflowException">The count exceeds <see cref="int.MaxValue"/>.</exception>
    public static int GetByteCount(ReadOnlySpan<char> source)
    {
        if (source.IsEmpty) return 0;
#if NET6_0_OR_GREATER
        return Encoding.UTF8.GetByteCount(source);
#else
        long count = source.Length;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c < 0x80) continue;
            if (c < 0x800) count += 1;
            else if (char.IsHighSurrogate(c) && i + 1 < source.Length && char.IsLowSurrogate(source[i + 1]))
            {
                count += 2; // 2 chars, 4 bytes
                i++;
            }
            else count += 2; // 3 bytes: a BMP char, or U+FFFD for an unpaired surrogate
        }
        return checked((int)count);
#endif
    }

#if !NET6_0_OR_GREATER && !STRINGLET_UNSAFE
    /// <summary>
    /// <see cref="GetByteCount(ReadOnlySpan{char})"/> over a window of a string, read with the string indexer, which costs
    /// about half a portable span read on .NET Framework (change perf-parity-round-1).
    /// </summary>
    public static int GetByteCount(string value, int start, int length)
    {
        long count = length;
        for (int i = start, end = start + length; i < end; i++)
        {
            char c = value[i];
            if (c < 0x80) continue;
            if (c < 0x800) count += 1;
            else if (char.IsHighSurrogate(c) && i + 1 < end && char.IsLowSurrogate(value[i + 1]))
            {
                count += 2;
                i++;
            }
            else count += 2;
        }
        return checked((int)count);
    }

    /// <summary>
    /// A window of a string as a new UTF-8 array: counted with the string indexer, encoded by the runtime's encoder,
    /// which replaces unpaired surrogates with U+FFFD as <see cref="Encode(ReadOnlySpan{char}, Span{byte})"/> does.
    /// </summary>
    public static byte[] ToArray(string value, int start, int length)
    {
        byte[] result = NewArray(GetByteCount(value, start, length));
        if (length != 0) System.Text.Encoding.UTF8.GetBytes(value, start, length, result, 0);
        return result;
    }
#endif

    /// <summary>Encodes <paramref name="source"/> into <paramref name="destination"/>, which must be large enough; returns the bytes written.</summary>
    public static int Encode(ReadOnlySpan<char> source, Span<byte> destination)
    {
#if NET6_0_OR_GREATER
        // Encoding.UTF8's fallback replaces an unpaired surrogate with U+FFFD; it is faster here than Utf8.FromUtf16.
        return Encoding.UTF8.GetBytes(source, destination);
#else
        int w = 0;
        for (int i = 0; i < source.Length; i++)
        {
            char c = source[i];
            if (c < 0x80)
            {
                destination[w++] = (byte)c;
            }
            else if (c < 0x800)
            {
                destination[w + 1] = (byte)(0x80 | (c & 0x3F));
                destination[w] = (byte)(0xC0 | (c >> 6));
                w += 2;
            }
            else if (!char.IsSurrogate(c))
            {
                WriteThree(destination, ref w, c);
            }
            else if (char.IsHighSurrogate(c) && i + 1 < source.Length && char.IsLowSurrogate(source[i + 1]))
            {
                int cp = char.ConvertToUtf32(c, source[++i]);
                destination[w + 3] = (byte)(0x80 | (cp & 0x3F));
                destination[w + 2] = (byte)(0x80 | ((cp >> 6) & 0x3F));
                destination[w + 1] = (byte)(0x80 | ((cp >> 12) & 0x3F));
                destination[w] = (byte)(0xF0 | (cp >> 18));
                w += 4;
            }
            else
            {
                WriteThree(destination, ref w, '\uFFFD');
            }
        }
        return w;

        static void WriteThree(Span<byte> destination, ref int w, char c)
        {
            destination[w + 2] = (byte)(0x80 | (c & 0x3F));
            destination[w + 1] = (byte)(0x80 | ((c >> 6) & 0x3F));
            destination[w] = (byte)(0xE0 | (c >> 12));
            w += 3;
        }
#endif
    }

    /// <summary>
    /// Encodes <paramref name="source"/> if it fits, leaving <paramref name="destination"/> unchanged otherwise (it counts
    /// first only when the destination might be too short).
    /// </summary>
    public static bool TryEncode(ReadOnlySpan<char> source, Span<byte> destination, out int bytesWritten)
    {
        if (!AlwaysFits(source.Length, destination.Length) && GetByteCount(source) > destination.Length)
        {
            bytesWritten = 0;
            return false;
        }
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (source.Length >= MinPinnedSpan)
        {
            bytesWritten = EncodePinned(source, destination);
            return true;
        }
#endif
        bytesWritten = Encode(source, destination);
        return true;
    }

    /// <summary>Returns a new array of exactly <paramref name="count"/> bytes, uninitialized where the runtime allows.</summary>
    public static byte[] NewArray(int count) =>
        count == 0 ? Array.Empty<byte>()
#if NET6_0_OR_GREATER
        : GC.AllocateUninitializedArray<byte>(count);
#else
        : new byte[count];
#endif

    /// <summary>Largest encoding staged in a pooled buffer by <see cref="ToArray{TEncoder}(int, TEncoder)"/> (pooled on every target).</summary>
    private const int MaxPooledBytes = 1024 * 1024;

    /// <summary>Encodes <paramref name="source"/> into a new array of exactly the right size.</summary>
    public static byte[] ToArray(ReadOnlySpan<char> source)
    {
#if NET8_0_OR_GREATER
        // ASCII text (most text): one byte per char, narrowed by the Ascii helpers without Encoding's virtual calls
        // and fallback setup.
        if (System.Text.Ascii.IsValid(source))
        {
            byte[] ascii = NewArray(source.Length);
            System.Text.Ascii.FromUtf16(source, ascii, out _);
            return ascii;
        }
#endif
        byte[] result = NewArray(GetByteCount(source));
        Encode(source, result);
        return result;
    }

    /// <summary>Encodes text through <see cref="IEncoder"/>, so callers whose text is not one span share the sizing logic.</summary>
    public interface IEncoder
    {
        int Count();

        /// <summary>Encodes into <paramref name="destination"/>, which is large enough, and returns the bytes written.</summary>
        int Encode(Span<byte> destination);
    }

    /// <summary>
    /// Returns a new array of exactly the encoded size of <paramref name="charCount"/> chars. When the worst case fits a
    /// pooled buffer, encodes there and copies out, skipping the counting pass; otherwise counts, then encodes.
    /// </summary>
    public static byte[] ToArray<TEncoder>(int charCount, TEncoder encoder) where TEncoder : IEncoder
    {
        if (charCount == 0) return Array.Empty<byte>();
        if (charCount <= MaxPooledBytes / MaxBytesPerChar)
        {
            byte[] rented = System.Buffers.ArrayPool<byte>.Shared.Rent(charCount * MaxBytesPerChar);
            try
            {
                int written = encoder.Encode(rented);
                byte[] exact = NewArray(written);
                rented.AsSpan(0, written).CopyTo(exact);
                return exact;
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(rented);
            }
        }
        byte[] result = NewArray(encoder.Count());
        encoder.Encode(result);
        return result;
    }
}
