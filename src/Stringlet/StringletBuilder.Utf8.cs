using System;

namespace Stringlets;

// UTF-8 output without building the string. Short pieces are gathered in a stack window so the encoder runs on long
// contiguous runs; long pieces are encoded in place. A trailing high surrogate is held back until the next char is
// known, so a pair split across pieces encodes as the one character it is and results match Encoding.UTF8 on ToString().
public sealed partial class StringletBuilder
{
    /// <summary>Returns the number of bytes the text encodes to in UTF-8.</summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("h").Append("é");
    /// Console.WriteLine(builder.GetUtf8ByteCount()); // 3
    /// </code>
    /// </example>
    public int GetUtf8ByteCount() => Transcode(default, countOnly: true);

    /// <summary>
    /// Encodes the text as UTF-8 into <paramref name="destination"/> if it fits; otherwise returns false, sets
    /// <paramref name="bytesWritten"/> to 0 and leaves the destination unchanged.
    /// </summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("h").Append("é");
    /// Console.WriteLine(builder.TryEncodeToUtf8(new byte[2], out int written)); // False
    /// Console.WriteLine(builder.TryEncodeToUtf8(new byte[8], out written)); // True
    /// Console.WriteLine(written); // 3
    /// </code>
    /// </example>
    public bool TryEncodeToUtf8(Span<byte> destination, out int bytesWritten)
    {
        if (!Utf8Core.AlwaysFits(_length, destination.Length) && GetUtf8ByteCount() > destination.Length)
        {
            bytesWritten = 0;
            return false;
        }
        bytesWritten = Transcode(destination, countOnly: false);
        return true;
    }

    /// <summary>Encodes the text as UTF-8 into <paramref name="destination"/> and returns the number of bytes written.</summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short; it is left unchanged.</exception>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("h").Append("é");
    /// byte[] buffer = new byte[8];
    /// Console.WriteLine(builder.EncodeToUtf8(buffer)); // 3
    /// </code>
    /// </example>
    public int EncodeToUtf8(Span<byte> destination)
    {
        if (!TryEncodeToUtf8(destination, out int written)) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        return written;
    }

    /// <summary>Encodes the text as UTF-8 into a new array of exactly the right size.</summary>
    /// <example>
    /// <code>
    /// var builder = new StringletBuilder().Append("h").Append("é");
    /// Console.WriteLine(builder.ToUtf8Bytes().Length); // 3
    /// </code>
    /// </example>
    public byte[] ToUtf8Bytes() => Utf8Core.ToArray(_length, new Utf8Encoder(this));

    private readonly struct Utf8Encoder : Utf8Core.IEncoder
    {
        private readonly StringletBuilder _builder;

        public Utf8Encoder(StringletBuilder builder) => _builder = builder;

        public int Count() => _builder.Transcode(default, countOnly: true);

        public int Encode(Span<byte> destination) => _builder.Transcode(destination, countOnly: false);
    }

    /// <summary>Short pieces of text are gathered in a window of this many characters and encoded together.</summary>
    private const int Utf8Window = 256;

    /// <summary>
    /// A piece from this length on is encoded in place. On .NET Framework that is every piece that isn't copied when it is appended; elsewhere
    /// a call of the encoder costs more than copying to the window, so only a piece that would fill it is, when the window is empty.
    /// </summary>
#if NETCOREAPP3_0_OR_GREATER
    private const int Utf8InPlace = Utf8Window;
#else
    private const int Utf8InPlace = CopyThreshold + 1;
#endif

    /// <summary>
    /// Counts the UTF-8 bytes of the text or encodes it into <paramref name="destination"/> (which must be large
    /// enough), returning the byte count either way.
    /// </summary>
    private int Transcode(Span<byte> destination, bool countOnly)
    {
        Span<char> window = stackalloc char[Utf8Window];
        int held = 0;     // chars waiting in the window
        long total = 0;
        for (int i = 0; i < _count; i++)
        {
            ReadOnlySpan<char> piece = _segments[i].Span;
            while (!piece.IsEmpty)
            {
#if !NETCOREAPP3_0_OR_GREATER
                if (held != 0 && piece.Length >= Utf8InPlace) held = Flush(window, held, destination, ref total, countOnly);
#endif
                if (held == 0 && piece.Length >= Utf8InPlace)
                {
                    // Long piece: encode in place, holding back a trailing high surrogate.
                    int n = char.IsHighSurrogate(piece[piece.Length - 1]) ? piece.Length - 1 : piece.Length;
                    total += Run(piece.Slice(0, n), destination, total, countOnly);
                    if (n < piece.Length) window[held++] = piece[n];
                    break;
                }
                int k = Math.Min(piece.Length, Utf8Window - held);
                piece.Slice(0, k).CopyTo(window.Slice(held));
                held += k;
                piece = piece.Slice(k);
                if (held == Utf8Window) held = Flush(window, held, destination, ref total, countOnly);
            }
        }
        if (held > 0) total += Run(window.Slice(0, held), destination, total, countOnly);
        return checked((int)total);
    }

    /// <summary>Encodes the window except a trailing high surrogate, which moves to the front; returns the chars left.</summary>
    private static int Flush(Span<char> window, int held, Span<byte> destination, ref long total, bool countOnly)
    {
        int n = char.IsHighSurrogate(window[held - 1]) ? held - 1 : held;
        total += Run(window.Slice(0, n), destination, total, countOnly);
        if (n == held) return 0;
        window[0] = window[n];
        return 1;
    }

    private static int Run(ReadOnlySpan<char> chars, Span<byte> destination, long written, bool countOnly) =>
        countOnly ? Utf8Core.GetByteCount(chars) : Utf8Core.Encode(chars, destination.Slice((int)written));
}
