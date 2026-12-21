# number-parsing Specification

## Purpose

Lets code parse integers and GUIDs out of a Stringlet with invariant culture, with the same results as the BCL and
without allocating, using the same call on every target, netstandard2.0 and .NET Framework included.

## Requirements

### Requirement: Parsing integers
A Stringlet SHALL parse its characters as a `byte`, `sbyte`, `short`, `ushort`, `int`, `uint`, `long` or `ulong` with `TryParse(out T)` and a throwing `Parse<TypeName>()` (for example `ParseInt32()`), using invariant culture and `NumberStyles.Integer` by default, on every target.

#### Scenario: Decimal with white space and sign
- **WHEN** `" -42 "` is parsed with `TryParse(out int n)`
- **THEN** it returns true and `n` is -42

#### Scenario: A slice
- **WHEN** a slice `"1234"` of `"id:1234;"` is parsed with `ParseInt32()`
- **THEN** the result is 1234

#### Scenario: Each integer type
- **WHEN** `"200"` is parsed as each integer type
- **THEN** `byte`, `short`, `ushort`, `int`, `uint`, `long` and `ulong` give 200, and `sbyte` fails with overflow

### Requirement: Same results as the BCL
For every input, each integer `TryParse`/`Parse` SHALL give the same success, value and exception type as the BCL's span overload with the same style and invariant culture on modern .NET, including its handling of white space (`\t`, `\n`, `\v`, `\f`, `\r`, space), trailing `\0` characters, and format errors taking precedence over overflow.

#### Scenario: Overflow
- **WHEN** `"99999999999"` is parsed with `ParseInt32()`
- **THEN** it throws `OverflowException`

#### Scenario: Format error after too many digits
- **WHEN** `"99999999999x"` is parsed with `ParseInt32()`
- **THEN** it throws `FormatException`

#### Scenario: Negative zero and negative unsigned
- **WHEN** `"-0"` and `"-1"` are parsed with `TryParse(out uint u)`
- **THEN** `"-0"` gives true and 0, and `"-1"` gives false (`ParseUInt32()` throws `OverflowException`)

#### Scenario: Rejected characters
- **WHEN** `""`, `" "`, `"-"`, `"+-1"`, `"1_000"`, an Arabic-Indic digit, or a no-break space before `"42"` is parsed with `TryParse(out int n)`
- **THEN** each returns false and `n` is 0

#### Scenario: Trailing null characters
- **WHEN** `"42\0\0"` and `"42\0x"` are parsed with `TryParse(out int n)`
- **THEN** the first gives true and 42, and the second gives false

#### Scenario: Differential check
- **WHEN** random inputs (digits, signs, white space, `\0`, hex letters and other characters, of varying length and at varying offsets in their source string) are parsed as each integer type with each supported style
- **THEN** every result matches the BCL's on .NET 10, both with the net10.0 build and with the netstandard2.0 build

### Requirement: Hexadecimal
With `NumberStyles.HexNumber`, the integer members SHALL accept optional surrounding white space and hex digits (either case) without sign or prefix, reading the digits as the type's two's-complement bits, as the BCL does.

#### Scenario: Two's complement
- **WHEN** `"FFFFFFFF"` is parsed with `TryParse(NumberStyles.HexNumber, out int n)`
- **THEN** it returns true and `n` is -1

#### Scenario: Leading zeros and overflow
- **WHEN** `"0000000080000000"` and `"100000000"` are parsed with `ParseInt32(NumberStyles.HexNumber)`
- **THEN** the first gives `int.MinValue` and the second throws `OverflowException`

#### Scenario: Prefix and sign rejected
- **WHEN** `"0x1F"` or `"-1"` is parsed with `TryParse(NumberStyles.HexNumber, out int n)`
- **THEN** it returns false

### Requirement: Supported styles
The integer members SHALL accept only `NumberStyles.Integer` and `NumberStyles.HexNumber`, and SHALL throw `ArgumentException` (parameter `style`) for any other value, from both `TryParse` and `Parse*`, before looking at the characters.

#### Scenario: Unsupported style
- **WHEN** `TryParse(NumberStyles.Number, out int n)` is called
- **THEN** it throws `ArgumentException` whose `ParamName` is `style`

### Requirement: Parsing GUIDs
A Stringlet SHALL parse its characters as a `Guid` with `TryParse(out Guid)` and `ParseGuid()`, accepting exactly the inputs the BCL's `Guid.Parse(ReadOnlySpan<char>)` accepts on modern .NET (the `D`, `N`, `B`, `P` and `X` formats, surrounding white space, and its other accepted forms) with the same results, and throwing `FormatException` otherwise.

#### Scenario: Each format
- **WHEN** the same GUID in `D`, `N`, `B`, `P` and `X` format, and in `D` format with surrounding spaces, is parsed with `ParseGuid()`
- **THEN** each gives that GUID

#### Scenario: Invalid
- **WHEN** a `D`-format GUID missing its last digit is parsed with `TryParse(out Guid g)`
- **THEN** it returns false and `g` is `Guid.Empty`

#### Scenario: Differential check
- **WHEN** random GUID strings in every format, and mutations of them (a character changed, removed or added, white space inserted, letter case changed), are parsed
- **THEN** every result matches `Guid.TryParse` on .NET 10, both with the net10.0 build and with the netstandard2.0 build

### Requirement: Null and empty
The null state SHALL parse like an empty view: every `TryParse` returns false with a default result, and every `Parse*` throws `FormatException`.

#### Scenario: Null state
- **WHEN** `default(Stringlet).TryParse(out int n)` and `default(Stringlet).ParseGuid()` are called
- **THEN** the first returns false with `n` 0, and the second throws `FormatException`

### Requirement: No allocation
`TryParse` SHALL not allocate on any target, whether it succeeds or fails, and a successful `Parse*` SHALL not allocate.

#### Scenario: Parsing a slice
- **WHEN** a slice is parsed with `TryParse` as `int`, `ulong` (in both styles) and `Guid`, successfully and unsuccessfully, on net8.0 or later
- **THEN** no managed memory is allocated

#### Scenario: netstandard2.0 build
- **WHEN** the same calls run against the netstandard2.0 build on .NET 10
- **THEN** no managed memory is allocated
