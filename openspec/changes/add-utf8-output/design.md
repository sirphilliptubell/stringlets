# Design

## Context

See proposal.md for why. Relevant current state:

- `Stringlet` implements `ISpanFormattable` explicitly on net6+ (format ignored) and `IFormattable` on netstandard2.0,
  in `Stringlet.Interop.cs`. Its char `TryCopyTo` returns false and leaves the destination unchanged when it is too
  short; `CopyTo` throws `ArgumentException`.
- `StringletBuilder` holds its text as pieces (`GetChunks()`), and adjacent pieces can split a surrogate pair.
  `ValueStringletBuilder` is contiguous (`AsSpan()`).
- The library compiles with `AllowUnsafeBlocks=false`, and Stringlets.Embedded compiles the same source into consumer
  projects, which may not allow unsafe code either.
- On netstandard2.0 (System.Memory), `System.Text.Unicode.Utf8` and the span overloads of `Encoding` do not exist.
  On net6+ both do: `Encoding.UTF8.GetByteCount(ReadOnlySpan<char>)` and `Utf8.FromUtf16(...,
  replaceInvalidSequences: true)`, both vectorized and both replacing unpaired surrogates with U+FFFD.

## Goals / Non-Goals

**Goals:**
- Byte-for-byte agreement with `Encoding.UTF8` on every target, including invalid UTF-16.
- No allocation except the result array of `ToUtf8Bytes()`.
- On net6+, use the runtime's vectorized transcoder rather than our own.

**Non-Goals:**
- A vectorized transcoder for netstandard2.0. A simple loop with an ASCII fast path is enough there.
- UTF-8 members that take a `Casing` (encode while converting case). They can be added later if asked for.

## Decisions

### D1. Names follow `Rune`: `TryEncodeToUtf8`, `EncodeToUtf8`, `GetUtf8ByteCount`, `ToUtf8Bytes`
`Rune.TryEncodeToUtf8(Span<byte>, out int)` and `Rune.EncodeToUtf8(Span<byte>)` are the BCL's names for this exact
operation on a text value, so a Stringlet reads the same way.
- Alternative: overload `TryCopyTo(Span<byte>, out int)`. Rejected: "copy" implies the same element type, and a
  `byte` overload beside the `char` one invites mistakes.
- Alternative: `Encoding`-style `GetBytes`. Rejected: on a text value, it reads as "get the bytes of the struct".

### D2. Backends: runtime APIs on net6+, an internal transcoder on netstandard2.0
An internal `Utf8Core` exposes `GetByteCount(ReadOnlySpan<char>)` and `TryEncode(ReadOnlySpan<char>, Span<byte>, out
int)`.
- On net6+ these call `Encoding.UTF8.GetByteCount(span)` and `Encoding.UTF8.GetBytes(span, span)`. The default
  `Encoding.UTF8` replaces an unpaired surrogate with U+FFFD. The first version used `Utf8.FromUtf16(...,
  replaceInvalidSequences: true)`, which gives the same bytes, but measured 1–6 ns slower per call.
- On netstandard2.0 they run a scalar loop: an ASCII run first, then 2-byte, 3-byte, 4-byte (valid pair) and `EF BF
  BD` (unpaired surrogate) cases.
- Alternative: `Encoding.UTF8.GetBytes(char*, int, byte*, int)` on netstandard2.0. Rejected: it needs unsafe code,
  which the library and embedding consumers do not enable.
- Alternative: copy into a rented `char[]` and call the array overloads. Rejected: it costs an extra copy and pool
  traffic for every call.

### D3. A short destination is detected before writing
UTF-16 to UTF-8 grows each char by at most 3 bytes (a surrogate pair is 2 chars and 4 bytes). So:
- If `destination.Length >= length * 3`, encode directly; it cannot fail.
- Otherwise, count first and return false (or throw) when the count does not fit, then encode.

This keeps the guarantee the char `TryCopyTo` gives: the destination is left unchanged on failure.
- Alternative: let the encoder write what fits and report false, as `Utf8.FromUtf16` does. Rejected: it differs from
  the existing `TryCopyTo` contract, and callers who retry with a bigger buffer gain nothing from a partial write.

### D4. `ToUtf8Bytes` allocates exactly; a builder skips the counting pass where it can
The result is always exactly sized, and empty text returns `Array.Empty<byte>()`.
- A Stringlet, or a `ValueStringletBuilder`, is counted (one vectorized call), then encoded.
- A `StringletBuilder` whose worst case (3 bytes per char) fits 1 MB is encoded into a buffer rented from
  `ArrayPool<byte>` (1 MB is pooled on every target), then copied out; a larger one is counted, then encoded.

Counting a builder walks its pieces, which costs nearly as much as encoding. For a 100-piece builder, counting first
made `ToUtf8Bytes()` take 6.4 μs, against 4.1 μs for `Encoding.UTF8.GetBytes(ToString())`; staging brought it to
4.9 μs.
- Tried and dropped: staging Stringlets of up to 256 chars in a 768-byte stack buffer. It was slower for short text
  (8 chars: 30 ns against 19 ns), since the buffer is zeroed, and helped only on longer non-ASCII text.
- Alternative: allocate `length * 3` and trim. Rejected: that is two allocations, and up to 3x the memory.

### D5. Builder pieces go through a stack window, holding back a trailing high surrogate
`StringletBuilder` copies short pieces into a 256-char `stackalloc` window and encodes the window in one call when it
fills. A piece of 256 chars or more, met with the window empty, is encoded in place. Whenever a run being encoded ends
with a high surrogate, that char is held back in the window. The next char then completes the pair, or the end of the
text encodes it alone as U+FFFD. Counting uses the same walk, so it equals the count of `ToString()`.
- `ValueStringletBuilder` is contiguous and calls `Utf8Core` on `AsSpan()` directly.
- First version: encode each piece separately, pairing across pieces by lookahead. Replaced because it cost two
  encoder calls per piece. With 100 × 40-char pieces, `ToUtf8Bytes()` took 6.6 μs against 4.3 μs for
  `Encoding.UTF8.GetBytes(ToString())`.
- Alternative: copy into a pooled `char[]` and encode once. Rejected: a large builder would rent (or allocate) an
  array as long as its text.
- Alternative: a `System.Text.Encoder` with `flush: false`. Rejected: it allocates an encoder per call.

### D6. `IUtf8SpanFormattable` is implemented explicitly on net8+ only
The interface first appears in .NET 8. `TryFormat(Span<byte>, out int, ReadOnlySpan<char>, IFormatProvider?)`
delegates to `TryEncodeToUtf8` and ignores the format, matching the existing `ISpanFormattable`. Being explicit keeps
`TryFormat` off the public surface, as it is for chars today.
- The builders do not implement it. `StringBuilder` does not implement `ISpanFormattable` either, and a builder as an
  interpolation hole is rare.

### D7. Null-state views encode as empty
A `default(Stringlet)` already behaves as empty for `AsSpan()`, `TryCopyTo` and formatting. The UTF-8 members do the
same: count 0, `bytesWritten` 0, an empty array.

### D8. A new `utf8-output` capability holds both the Stringlet and builder requirements
Casing put its builder overloads in `stringlet-builder`. Here the behavior that matters (agreement with
`Encoding.UTF8`, replacement, and the split-pair case) is the same on all three types, so one capability states it
once.

## Risks / Trade-offs

- [The netstandard2.0 transcoder disagrees with `Encoding.UTF8` on some input] → CsCheck property tests compare every
  member with `Encoding.UTF8.GetBytes(string)` on random UTF-16, weighted toward surrogates (lone high, lone low,
  reversed pairs, pairs at slice edges). They run on net48 and in the netstandard2.0 rerun project.
- [The builder window gets a split pair wrong] → Property tests build builders from random cut points over random
  text, with pieces up to 600 chars, so pairs land on piece and window boundaries, and compare with encoding
  `ToString()`. Disabling the hold-back makes them fail.
- [A short destination costs an extra counting pass] → This happens only below the `length * 3` bound. Callers who
  size with `GetUtf8ByteCount()`, or generously, never pay it.
- [netstandard2.0 is slower than `Encoding.UTF8`'s vectorized path on .NET Framework] → Acceptable for now. The
  benchmarks report it, and an ASCII fast path covers the common case.
