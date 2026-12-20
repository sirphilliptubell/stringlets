# Proposal

## Why

Most text that a parser slices up ends up in a stream, a socket or a UTF-8 buffer. Today getting a Stringlet's text
into UTF-8 means going through `ToString()` on netstandard2.0 (which has no span `Encoding` overloads), stitching a
`StringletBuilder`'s chunks together by hand, and on .NET 8+ `Utf8.TryWrite($"{s}")` cannot see the Stringlet as UTF-8
because it does not implement `IUtf8SpanFormattable`, so it is formatted to UTF-16 first and transcoded.

## What Changes

- `Stringlet` implements `IUtf8SpanFormattable` on net8.0 and later (explicitly, like `ISpanFormattable`; the format
  is ignored). `Utf8.TryWrite` and other UTF-8 formatters then write the view's characters straight into the bytes.
- New `Stringlet` members, on every target:
  - `int GetUtf8ByteCount()`: the number of bytes the view encodes to.
  - `bool TryEncodeToUtf8(Span<byte> destination, out int bytesWritten)`: encodes into the destination if it fits;
    otherwise returns false, writes 0 and leaves the destination unchanged.
  - `int EncodeToUtf8(Span<byte> destination)`: the same, throwing `ArgumentException` when the destination is too
    short.
  - `byte[] ToUtf8Bytes()`: one exactly sized array.
- The same four members (`GetUtf8ByteCount`, `TryEncodeToUtf8`, `EncodeToUtf8`, `ToUtf8Bytes`) on
  `StringletBuilder`, encoding chunk by chunk without building the string, and on `ValueStringletBuilder`.
- Encoding matches `Encoding.UTF8` exactly: an unpaired surrogate becomes U+FFFD (`EF BF BD`), including a surrogate
  pair split across two builder chunks, which encodes as the pair.
- netstandard2.0 gets a small built-in UTF-16 to UTF-8 transcoder, since `System.Text.Unicode.Utf8` and the span
  `Encoding` overloads do not exist there and the library does not allow unsafe code.

Out of scope: decoding UTF-8 into a Stringlet (that has to allocate a string; `Encoding.UTF8.GetString` already does
it), writing to `Stream`, `IBufferWriter<byte>` or `TextWriter` (to-do #7), other encodings, and new analyzers (a
separate change).

## Capabilities

### New Capabilities
- `utf8-output`: encoding a Stringlet's or a builder's text as UTF-8 (byte count, encoding into a span or a new
  array) and UTF-8 formatting through `IUtf8SpanFormattable`.

### Modified Capabilities

## Impact

- New code in `src/Stringlet`: a `Stringlet.Utf8.cs` partial, UTF-8 members in `StringletBuilder` and
  `ValueStringletBuilder`, and an internal `Utf8Core` transcoder for netstandard2.0.
- `PublicAPI.Unshipped.txt` for every target; `IUtf8SpanFormattable.TryFormat` only on net8, net10 and net11.
- Stringlets.Embedded consumers get the new source too; no new polyfills are expected (to be confirmed by the
  generator tests).
- Tests (CsCheck against `Encoding.UTF8` as the oracle, allocation tests, netstandard2.0 rerun), benchmarks, README.
- No breaking changes; the struct stays 16 bytes.
