# casing-conversion Specification

## Purpose

Lets callers get an upper- or lowercased copy of a Stringlet as a string, or into their own buffer, in a single step,
without storing any transform state on the Stringlet itself.

## Requirements

### Requirement: Casing enum
The library SHALL provide a public, non-flags enum `Casing` in namespace `Stringlets`, with underlying type `byte`.
Its members SHALL be: `Unchanged` = 0, `Upper`, `Lower`, `UpperInvariant`, `LowerInvariant`, `UpperAscii` and `LowerAscii`.

#### Scenario: Default value is Unchanged
- **WHEN** a `Casing` variable is default-initialized
- **THEN** its value is `Casing.Unchanged`

#### Scenario: Enum shape
- **WHEN** the `Casing` type is inspected through reflection
- **THEN** its underlying type is `byte`, it has no `[Flags]` attribute, and it has exactly the seven named members

### Requirement: Casing semantics
Each `Casing` value SHALL produce the same characters as the matching BCL conversion:
- `Unchanged`: the text as is.
- `Upper` / `Lower`: `ToUpper` / `ToLower` with `CultureInfo.CurrentCulture`, read at the time of the call.
- `UpperInvariant` / `LowerInvariant`: `ToUpperInvariant` / `ToLowerInvariant`.
- `UpperAscii` / `LowerAscii`: change only ASCII letters `a`–`z` / `A`–`Z` and leave every other char as is.
The result SHALL always have the same length as the input.

#### Scenario: Invariant matches the BCL
- **WHEN** `ToString(Casing.UpperInvariant)` is called on any view, including surrogate pairs and non-ASCII letters
- **THEN** the result is ordinally equal to `view.ToString().ToUpperInvariant()`

#### Scenario: Current culture read at the call
- **WHEN** `CurrentCulture` is tr-TR and `ToString(Casing.Upper)` is called on a view over "i"
- **THEN** the result is "İ" (U+0130)

#### Scenario: ASCII casing leaves non-ASCII alone
- **WHEN** `ToString(Casing.UpperAscii)` is called on a view over "straße é"
- **THEN** the result is "STRAßE é"

### Requirement: Undefined casing values are rejected
Every member that takes a `Casing` SHALL throw `ArgumentOutOfRangeException` with parameter name `casing` when the value
is not a defined member. It SHALL throw before writing anything or changing any state.

#### Scenario: Undefined value
- **WHEN** `ToString((Casing)200)` is called
- **THEN** `ArgumentOutOfRangeException` is thrown with `ParamName` "casing"

### Requirement: Cased string materialization
`Stringlet.ToString(Casing casing)` SHALL return the view's text converted as `casing` specifies, allocating at most one
string. It SHALL return `OriginalString` itself, without allocating, when the view covers the whole string and the
conversion changes no character. For the null state it SHALL return `string.Empty`.

#### Scenario: Slice is converted with one allocation
- **WHEN** `ToString(Casing.UpperInvariant)` is called on a 100-char slice of a longer string with lowercase letters
- **THEN** the result is the uppercased slice, and the call allocates exactly one string of 100 chars

#### Scenario: Unchanged whole string is returned as is
- **WHEN** `ToString(Casing.LowerInvariant)` is called on a whole-string view over "abc"
- **THEN** the returned string is the same reference as `OriginalString` and nothing is allocated

#### Scenario: Unchanged matches ToString
- **WHEN** `ToString(Casing.Unchanged)` is called on any view
- **THEN** the result equals `ToString()`, with the same allocation behaviour

### Requirement: Cased copy into a caller buffer
`Stringlet.CopyTo(Span<char> destination, Casing casing)` SHALL write the converted text to the start of `destination`
without allocating. It SHALL throw `ArgumentException` (parameter `destination`) when `destination` is shorter than the
view. `TryCopyTo(Span<char> destination, Casing casing)` SHALL return false and leave `destination` unmodified in that
case, and otherwise write the converted text and return true.

#### Scenario: Copy converts in place
- **WHEN** `CopyTo(buffer, Casing.LowerInvariant)` is called on a view over "HeLLo" with a 10-char buffer
- **THEN** the first 5 chars of the buffer are "hello", the rest are untouched, and nothing is allocated

#### Scenario: Short destination
- **WHEN** `TryCopyTo(buffer, Casing.UpperInvariant)` is called with a buffer shorter than the view
- **THEN** it returns false and the buffer is unchanged

### Requirement: Stringlet layout is unchanged
Adding casing support SHALL NOT add fields to `Stringlet`; its size SHALL remain 16 bytes on 64-bit runtimes.

#### Scenario: Size check
- **WHEN** `Unsafe.SizeOf<Stringlet>()` is evaluated on a 64-bit runtime
- **THEN** it returns 16
