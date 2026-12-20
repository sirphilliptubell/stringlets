# stringlet-core Specification

## Purpose

Defines what a Stringlet is: a zero-copy, heap-storable view over a region of a string, including how it is constructed, converted, indexed, enumerated, how null is represented, and how a view releases its source string.

## Requirements

### Requirement: Zero-copy view over a source string
A Stringlet SHALL represent a contiguous region (start, length) of a source string without copying characters, and every slicing operation SHALL produce a Stringlet over the same source string.

#### Scenario: Chained slicing shares the source
- **WHEN** `a = new Stringlet("The Quick Brown")`, `b = a.Substring(4)`, `c = b.Substring(1, 6)`
- **THEN** `c.ToString()` is `"uick B"`, `c.Length` is 6, and `ReferenceEquals(c.OriginalString, a.OriginalString)` is true

### Requirement: Construction and validation
Public constructors SHALL accept a string, a string with start index, and a string with start index and length, and SHALL throw `ArgumentOutOfRangeException` when the region falls outside the string. Constructors mirroring `string`'s (`char[]`, `char`+count, `ReadOnlySpan<char>`) SHALL allocate a new source string.

#### Scenario: Out-of-range region
- **WHEN** `new Stringlet("abc", 2, 5)` is called
- **THEN** `ArgumentOutOfRangeException` is thrown

#### Scenario: Repeated-char constructor
- **WHEN** `new Stringlet('x', 3)` is called
- **THEN** the result equals `"xxx"` and `IsWholeString` is true

### Requirement: Source introspection
A Stringlet SHALL expose `OriginalString`, `Start`, `Length`, and `IsWholeString` (true when the view covers the entire source string).

#### Scenario: Introspecting a slice
- **WHEN** `s = new Stringlet("hello world").Substring(6)`
- **THEN** `s.Start` is 6, `s.Length` is 5, `s.OriginalString` is `"hello world"`, and `s.IsWholeString` is false

### Requirement: Materialization
`ToString()` SHALL return the characters of the view as a string, returning the source string reference itself without allocation when `IsWholeString` is true.

#### Scenario: Whole-string ToString is free
- **WHEN** `src = "abc"; s = new Stringlet(src)`
- **THEN** `ReferenceEquals(s.ToString(), src)` is true

#### Scenario: Slice ToString
- **WHEN** `s = new Stringlet("abcdef", 1, 3)`
- **THEN** `s.ToString()` is `"bcd"`

### Requirement: Conversions
There SHALL be an implicit conversion from `string` to Stringlet, an explicit conversion from Stringlet to `string` (same result as `ToString()`, except a null Stringlet converts to `null`), and an implicit conversion from Stringlet to `ReadOnlySpan<char>`. There SHALL NOT be an implicit conversion from Stringlet to `string`.

#### Scenario: Implicit from string
- **WHEN** `Stringlet s = "abc";`
- **THEN** it compiles and `s.Length` is 3

#### Scenario: No implicit to string
- **WHEN** code assigns a Stringlet to a `string` variable without a cast
- **THEN** compilation fails

#### Scenario: Implicit to span
- **WHEN** `int.Parse(new Stringlet("x123", 1, 3))` is compiled for net6.0 or later
- **THEN** it compiles, returns 123, and allocates no string

### Requirement: Null state
`default(Stringlet)` and a Stringlet created from a null string SHALL be a distinct null state: `IsNull` is true, it equals `null` and not `""`, `(string)s` is `null`, `ToString()` returns `""`, and instance members SHALL behave as on an empty Stringlet instead of throwing.

#### Scenario: Null versus empty
- **WHEN** `Stringlet n = null; Stringlet e = "";`
- **THEN** `n.IsNull` is true, `n == null` is true, `n == e` is false, `n.Length` is 0, and `Stringlet.IsNullOrEmpty(n)` and `Stringlet.IsNullOrEmpty(e)` are both true

### Requirement: Indexing and ranges
The indexer SHALL return the character at a position relative to the view and throw `IndexOutOfRangeException` outside `[0, Length)`. Range syntax (`s[a..b]`) SHALL produce a zero-copy Stringlet on every target framework.

#### Scenario: Index relative to the view
- **WHEN** `s = new Stringlet("abcdef", 2, 3)`
- **THEN** `s[0]` is `'c'` and `s[3]` throws `IndexOutOfRangeException`

#### Scenario: Range slicing
- **WHEN** `s = (Stringlet)"The Quick Brown"; r = s[4..^6]`
- **THEN** `r.ToString()` is `"Quick"` and `r.OriginalString` is the same reference as `s.OriginalString`

### Requirement: Character enumeration
Stringlet SHALL implement `IEnumerable<char>` and SHALL expose a public struct `GetEnumerator()` so that `foreach` does not allocate.

#### Scenario: Foreach without allocation
- **WHEN** iterating a Stringlet with `foreach`
- **THEN** the characters of the view are yielded in order and zero bytes are allocated

#### Scenario: LINQ compiles
- **WHEN** `s.Count(char.IsDigit)` is written against a Stringlet
- **THEN** it compiles and returns the same result as on the equivalent string

### Requirement: Detaching from the source
`Detach()` SHALL return a Stringlet whose source string is exactly its own characters (returning `this` when already `IsWholeString`). `Detach(int retainedThreshold)` SHALL detach only when `OriginalString.Length - Length` exceeds `retainedThreshold`, otherwise returning `this`.

#### Scenario: Detach a small slice
- **WHEN** `s = bigText.Substring(10, 5).Detach()`
- **THEN** `s.IsWholeString` is true, `s.OriginalString.Length` is 5, and the content is unchanged

#### Scenario: Threshold not exceeded
- **WHEN** `s` is a 1,999,000-char slice of a 2,000,000-char string and `s.Detach(1_000_000)` is called
- **THEN** the same view is returned (no copy)

#### Scenario: Threshold exceeded
- **WHEN** `s` is a 10-char slice of a 2,000,000-char string and `s.Detach(1_000_000)` is called
- **THEN** a detached Stringlet of 10 chars is returned

### Requirement: Debugger display
In the debugger, a Stringlet SHALL display its content and its size relative to the source, e.g. `"uick B" (6 of 15 chars from source)`.

#### Scenario: Debugger shows retention
- **WHEN** a 6-char slice of a 15-char string is inspected in a debugger
- **THEN** the display text is `"uick B" (6 of 15 chars from source)`
