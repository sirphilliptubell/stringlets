## ADDED Requirements

### Requirement: Ignore-case search on ASCII text without allocation on netstandard2.0
On the netstandard2.0 build, `StartsWith`, `EndsWith`, `IndexOf`, `LastIndexOf` and `Contains` with
`StringComparison.OrdinalIgnoreCase` SHALL allocate nothing when the value and the part of the view searched are all
ASCII. Results SHALL equal the running runtime's `string` method in every case, ASCII or not.

#### Scenario: Header name on .NET Framework
- **WHEN** `line.StartsWith("content-type:", StringComparison.OrdinalIgnoreCase)` is called on a slice
  `"Content-Type: text/html"` of a longer string, using the netstandard2.0 build
- **THEN** it returns true and allocates nothing

#### Scenario: Search within a slice
- **WHEN** `s.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase)` and `s.IndexOf('e', StringComparison.OrdinalIgnoreCase)`
  are called on an ASCII slice of a longer string, using the netstandard2.0 build
- **THEN** each returns the index `string.IndexOf` returns for the same text and arguments, and allocates nothing

#### Scenario: Split-once helpers inherit it
- **WHEN** `TrySplitFirst`, `TrySplitLast` or `RemovePrefix` is called with `OrdinalIgnoreCase` on ASCII text, using
  the netstandard2.0 build
- **THEN** it allocates nothing

#### Scenario: Non-ASCII text keeps the runtime's answer
- **WHEN** the view or the value contains a character outside ASCII, such as `"ı"`, `"ſ"` or the Kelvin sign, and an
  `OrdinalIgnoreCase` search member is called, using the netstandard2.0 build
- **THEN** the result equals the running runtime's `string` method for the same text, on .NET Framework and on .NET

### Requirement: Ordinal LastIndexOf without allocation on netstandard2.0
On the netstandard2.0 build, `LastIndexOf(Stringlet, ...)` with `StringComparison.Ordinal`, a non-empty value, and a
start index and count inside the view SHALL allocate nothing. For every other argument, including an empty value or
an index at the end of the view, results and exceptions SHALL equal the running runtime's `string.LastIndexOf`.

#### Scenario: File extension
- **WHEN** `name.LastIndexOf(".", StringComparison.Ordinal)` is called on a slice `"archive.tar.gz"` of a longer
  string, using the netstandard2.0 build
- **THEN** it returns 11 and allocates nothing

#### Scenario: Edge-case arguments match the runtime
- **WHEN** `LastIndexOf` is called with an empty value, a start index equal to the view's length, a count of zero, or
  an out-of-range argument, using the netstandard2.0 build on .NET Framework 4.8 and on .NET
- **THEN** the result, or the exception type, equals that of `string.LastIndexOf` on the same runtime

### Requirement: No-match ignore-case Replace without allocation on netstandard2.0
On the netstandard2.0 build, `Replace(oldValue, newValue, StringComparison.OrdinalIgnoreCase)` SHALL return the same
view without allocating when the view and `oldValue` are all ASCII and `oldValue` does not occur in the view.

#### Scenario: Nothing to replace
- **WHEN** `s.Replace("zzz", "y", StringComparison.OrdinalIgnoreCase)` is called on an ASCII slice that does not
  contain `"zzz"` in any case, using the netstandard2.0 build
- **THEN** the result is the same view (same source, start and length) and zero bytes are allocated
