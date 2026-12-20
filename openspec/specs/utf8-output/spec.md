# utf8-output Specification

## Purpose

Lets callers turn a Stringlet's or a builder's text into UTF-8 bytes, counted, encoded into a buffer or into one new
array, with the same bytes `Encoding.UTF8` produces and without materializing a string first.

## Requirements

### Requirement: UTF-8 byte count
`Stringlet`, `StringletBuilder` and `ValueStringletBuilder` SHALL provide `GetUtf8ByteCount()`, returning the number of
bytes `Encoding.UTF8.GetByteCount` returns for the same text, on every target.

#### Scenario: Mixed-width text
- **WHEN** `GetUtf8ByteCount()` is called on a Stringlet over `"aé€😀"`
- **THEN** it returns 10 (1 + 2 + 3 + 4)

#### Scenario: Empty and null-state views
- **WHEN** `GetUtf8ByteCount()` is called on an empty Stringlet or on `default(Stringlet)`
- **THEN** it returns 0

### Requirement: Encoding into a span
`Stringlet`, `StringletBuilder` and `ValueStringletBuilder` SHALL provide `TryEncodeToUtf8(Span<byte> destination,
out int bytesWritten)` and `EncodeToUtf8(Span<byte> destination)`, writing the same bytes `Encoding.UTF8` produces for
the text at the start of the destination and reporting how many were written.

#### Scenario: Destination large enough
- **WHEN** `TryEncodeToUtf8` is called on a Stringlet over `"café"` sliced from a longer string, with a 16-byte
  destination
- **THEN** it returns true, `bytesWritten` is 5, and the first 5 bytes are `63 61 66 C3 A9`

#### Scenario: EncodeToUtf8 returns the byte count
- **WHEN** `EncodeToUtf8` is called with a destination at least `GetUtf8ByteCount()` long
- **THEN** it returns the number of bytes written, equal to `GetUtf8ByteCount()`

### Requirement: Short destinations
When the destination is shorter than the encoded text, `TryEncodeToUtf8` SHALL return false with `bytesWritten` 0 and
leave the destination unchanged, and `EncodeToUtf8` SHALL throw `ArgumentException` and leave the destination
unchanged.

#### Scenario: One byte short
- **WHEN** `TryEncodeToUtf8` is called on a Stringlet over `"é"` with a 1-byte destination holding `0xFF`
- **THEN** it returns false, `bytesWritten` is 0, and the destination still holds `0xFF`

#### Scenario: EncodeToUtf8 too short
- **WHEN** `EncodeToUtf8` is called with a destination shorter than `GetUtf8ByteCount()`
- **THEN** it throws `ArgumentException`

### Requirement: Encoding into a new array
`Stringlet`, `StringletBuilder` and `ValueStringletBuilder` SHALL provide `ToUtf8Bytes()`, returning a new array of
exactly `GetUtf8ByteCount()` bytes equal to `Encoding.UTF8.GetBytes` of the text, allocating only that array.

#### Scenario: Slice to bytes
- **WHEN** `ToUtf8Bytes()` is called on a Stringlet over `"cat"` sliced from `"the cat sat"`
- **THEN** it returns the 3 bytes `63 61 74`

#### Scenario: Empty text
- **WHEN** `ToUtf8Bytes()` is called on an empty or null-state Stringlet, or an empty builder
- **THEN** it returns an empty array

#### Scenario: Only the result is allocated
- **WHEN** `ToUtf8Bytes()` is called on a Stringlet of 100 ASCII characters
- **THEN** the only allocation is the 100-byte result array

### Requirement: Invalid UTF-16 is replaced
Every UTF-8 member SHALL encode an unpaired surrogate as U+FFFD (`EF BF BD`), as `Encoding.UTF8` does, and SHALL never
throw because of the text's content.

#### Scenario: Lone high surrogate
- **WHEN** `ToUtf8Bytes()` is called on a Stringlet over `"a\uD83D"`
- **THEN** it returns `61 EF BF BD`

#### Scenario: Slice that cuts a surrogate pair
- **WHEN** a Stringlet is sliced so that it starts with the low half of a surrogate pair
- **THEN** that low surrogate encodes as `EF BF BD`, matching `Encoding.UTF8` on the same characters

### Requirement: Builder text is encoded as a whole
The builder UTF-8 members SHALL encode the builder's text as a single sequence of characters, whatever its internal
pieces are, so the result equals encoding `ToString()`, without creating that string.

#### Scenario: Surrogate pair split across appends
- **WHEN** a `StringletBuilder` is built with `Append("\uD83D")` then `Append("\uDE00")` and `ToUtf8Bytes()` is called
- **THEN** it returns `F0 9F 98 80` (😀), not two replacement characters

#### Scenario: Many pieces
- **WHEN** a `StringletBuilder` holds text from many appended strings and Stringlets
- **THEN** `GetUtf8ByteCount()`, `TryEncodeToUtf8` and `ToUtf8Bytes()` agree with `Encoding.UTF8` on `ToString()`

#### Scenario: No intermediate string
- **WHEN** `TryEncodeToUtf8` is called on a `StringletBuilder` with a large enough destination
- **THEN** nothing is allocated

### Requirement: UTF-8 formatting
On net8.0 and later, `Stringlet` SHALL implement `IUtf8SpanFormattable`, writing the same bytes as `TryEncodeToUtf8`
and ignoring the format and provider, as it does for `ISpanFormattable`.

#### Scenario: Utf8.TryWrite with a Stringlet hole
- **WHEN** `Utf8.TryWrite(buffer, $"[{s}]", out int written)` is called with a Stringlet over `"é"`
- **THEN** it returns true and the buffer holds `5B C3 A9 5D`, with nothing allocated

#### Scenario: Format is ignored
- **WHEN** a Stringlet is formatted through `IUtf8SpanFormattable.TryFormat` with format `"U"`
- **THEN** the bytes are the unchanged text

#### Scenario: Destination too short
- **WHEN** `IUtf8SpanFormattable.TryFormat` is called with a destination shorter than the encoded text
- **THEN** it returns false with `bytesWritten` 0
