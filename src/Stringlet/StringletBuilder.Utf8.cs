using System;

namespace Stringlets;

// UTF-8 output without building the string. Short pieces are gathered in a stack window so the encoder runs on long
// contiguous runs; long pieces are encoded in place. A trailing high surrogate is held back until the next char is
// known, so a pair split across pieces encodes as the one character it is and results match Encoding.UTF8 on ToString().
public sealed partial class StringletBuilder
{
    /// <summary>Returns the number of bytes the text encodes to in UTF-8.</summary>
    public int GetUtf8ByteCount() => Transcode(default, countOnly: true);

    /// <summary>
    /// Encodes the text as UTF-8 into <paramref name="destination"/> if it fits; otherwise returns false, sets
    /// <paramref name="bytesWritten"/> to 0 and leaves the destination unchanged.
    /// </summary>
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
    public int EncodeToUtf8(Span<byte> destination)
    {
        if (!TryEncodeToUtf8(destination, out int written)) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        return written;
    }

    /// <summary>Encodes the text as UTF-8 into a new array of exactly the right size.</summary>
    public byte[] ToUtf8Bytes() => Utf8Core.ToArray(_length, new Utf8Encoder(this));

    private readonly struct Utf8Encoder : Utf8Core.IEncoder
    {
        private readonly StringletBuilder _builder;

        public Utf8Encoder(StringletBuilder builder) => _builder = builder;

        public int Count() => _builder.Transcode(default, countOnly: true);

        public int Encode(Span<byte> destination) => _builder.Transcode(destination, countOnly: false);
    }

    private const int Utf8Window = 256;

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
                if (held == 0 && piece.Length >= Utf8Window)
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

    /// <summary>Encodes a full window except a trailing high surrogate, which moves to the front; returns the chars left.</summary>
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
