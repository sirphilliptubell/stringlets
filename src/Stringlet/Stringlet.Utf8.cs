using System;

namespace Stringlets;

// UTF-8 output. Results match Encoding.UTF8: an unpaired surrogate encodes as U+FFFD (EF BF BD).
#if NET8_0_OR_GREATER
public readonly partial struct Stringlet : IUtf8SpanFormattable
#else
public readonly partial struct Stringlet
#endif
{
    /// <summary>Returns the number of bytes this view encodes to in UTF-8.</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("héllo".AsStringlet().GetUtf8ByteCount()); // 6
    /// </code>
    /// </example>
    public int GetUtf8ByteCount()
    {
#if !NET6_0_OR_GREATER
        // .NET Framework: read the view's string, not a portable span (change perf-parity-round-1).
        if (!DictionaryHashing.RuntimeHashes) return _length == 0 ? 0 : Utf8Core.GetByteCount(_value!, _start, _length);
#endif
        return Utf8Core.GetByteCount(AsSpan());
    }

    /// <summary>
    /// Encodes this view as UTF-8 into <paramref name="destination"/> if it fits; otherwise returns false, sets
    /// <paramref name="bytesWritten"/> to 0 and leaves the destination unchanged.
    /// </summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("héllo".AsStringlet().TryEncodeToUtf8(new byte[4], out int written)); // False
    /// Console.WriteLine("héllo".AsStringlet().TryEncodeToUtf8(new byte[8], out written)); // True
    /// Console.WriteLine(written); // 6
    /// </code>
    /// </example>
    public bool TryEncodeToUtf8(Span<byte> destination, out int bytesWritten)
    {
#if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
        if (_value is string text) return Utf8Core.TryEncode(text, _start, _length, destination, out bytesWritten);
#endif
        return Utf8Core.TryEncode(AsSpan(), destination, out bytesWritten);
    }

    /// <summary>Encodes this view as UTF-8 into <paramref name="destination"/> and returns the number of bytes written.</summary>
    /// <exception cref="ArgumentException"><paramref name="destination"/> is too short; it is left unchanged.</exception>
    /// <example>
    /// <code>
    /// byte[] buffer = new byte[16];
    /// Console.WriteLine("héllo".AsStringlet().EncodeToUtf8(buffer)); // 6
    /// </code>
    /// </example>
    public int EncodeToUtf8(Span<byte> destination)
    {
        if (!TryEncodeToUtf8(destination, out int written)) ThrowHelper.ThrowArgument("Destination is too short.", nameof(destination));
        return written;
    }

    /// <summary>Encodes this view as UTF-8 into a new array of exactly the right size.</summary>
    /// <example>
    /// <code>
    /// Console.WriteLine("hé".AsStringlet().ToUtf8Bytes().Length); // 3
    /// </code>
    /// </example>
    public byte[] ToUtf8Bytes()
    {
#if !NET6_0_OR_GREATER
        if (!DictionaryHashing.RuntimeHashes) return _length == 0 ? Array.Empty<byte>() : Utf8Core.ToArray(_value!, _start, _length);
#endif
        return Utf8Core.ToArray(AsSpan());
    }

#if NET8_0_OR_GREATER
    /// <summary>Encodes the characters of the view as UTF-8 into <paramref name="utf8Destination"/>; <paramref name="format"/> is ignored.</summary>
    bool IUtf8SpanFormattable.TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider) =>
        Utf8Core.TryEncode(AsSpan(), utf8Destination, out bytesWritten);
#endif
}
