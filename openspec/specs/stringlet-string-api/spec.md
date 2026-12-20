# stringlet-string-api Specification

## Purpose

Defines the `System.String`-compatible API surface of Stringlet, so that replacing `string` with `Stringlet` mostly compiles and behaves identically, while slicing stays zero-copy and unavoidable allocations are minimized.

## Requirements

### Requirement: Mirrored instance surface
Stringlet SHALL provide every public instance member of `System.String` as of .NET 10 with the same names, parameter lists, and overloads, on every target framework (including netstandard2.0), except `Clone`, `GetTypeCode`, and `IConvertible` members. Members that return `string` on `System.String` SHALL return `Stringlet`; members returning `string[]` SHALL return `Stringlet[]`.

#### Scenario: Newer overloads on netstandard2.0
- **WHEN** code calls `s.Split(',', StringSplitOptions.TrimEntries)`, `s.Contains('x')`, and `s.ReplaceLineEndings()` against the netstandard2.0 build
- **THEN** it compiles and returns the same content as `string` on .NET 10

#### Scenario: Chained calls keep the type
- **WHEN** `x.Replace("a", "b").Trim().Substring(2).ToUpperInvariant()` is written with `x` a Stringlet
- **THEN** it compiles and the result is a Stringlet

### Requirement: .NET 11 instance additions
Stringlet SHALL provide the instance members added to `System.String` in .NET 11 on every target where their parameter types exist: members taking `System.Text.Rune` on net6.0 and later, all others on every target including netstandard2.0. They SHALL behave as on .NET 11.

#### Scenario: .NET 11 additions on older targets
- **WHEN** code calls `s.ToUpperOrdinal()`, `s.StartsWith('x', StringComparison.OrdinalIgnoreCase)` or `s.LastIndexOf('x', StringComparison.OrdinalIgnoreCase)` against the netstandard2.0 or net8.0 build
- **THEN** it compiles and returns the same result as `string` on .NET 11

#### Scenario: Rune overloads
- **WHEN** code calls `s.IndexOf(new Rune(0x1F600))` or `s.Split(rune)` against net8.0 or later
- **THEN** it compiles and returns the same result as `string` on .NET 11

### Requirement: Mirrored static surface
Stringlet SHALL provide the public static members of `System.String` (`Empty`, `IsNullOrEmpty`, `IsNullOrWhiteSpace`, `Concat`, `Join`, `Format`, `Compare`, `CompareOrdinal`, `Equals`, `Create`) accepting Stringlet arguments where `string` takes strings, returning Stringlet where `string` returns string, except `Intern`, `IsInterned`, and `Copy`.

#### Scenario: Find-and-replace of the type keyword
- **WHEN** `Stringlet.Join(", ", parts)` is called with `parts` a `Stringlet[]`
- **THEN** it returns a Stringlet with the same content as `string.Join(", ", parts-as-strings)`

### Requirement: Exact behavioral fidelity
For every mirrored member, the result content, exceptions, and comparison semantics SHALL equal those of the same call on the equivalent `string` on the same runtime and culture, including culture-sensitive defaults (e.g. `StartsWith(string)`, `IndexOf(string)`, `CompareTo`, `ToUpper()`).

#### Scenario: Culture-sensitive default preserved
- **WHEN** `s.StartsWith(prefix)` is called with no `StringComparison`
- **THEN** the result equals `s.ToString().StartsWith(prefix)` under the current culture

#### Scenario: Differential equivalence on slices
- **WHEN** any mirrored operation is applied to a Stringlet that is a mid-string slice of a larger source, and to the equivalent string
- **THEN** results are equal in content (and in exception type, when one is thrown)

### Requirement: Zero-copy slicing operations
Operations whose result is a contiguous region of the input (`Substring`, `Trim`/`TrimStart`/`TrimEnd`, `Slice`, `Remove` at the start or end, pieces returned by `Split`) SHALL return Stringlets over the same source string without allocating a string.

#### Scenario: Trim allocates nothing
- **WHEN** `new Stringlet("  abc  ").Trim()` is called
- **THEN** the result is `"abc"`, shares the source string, and zero bytes are allocated

### Requirement: Allocation avoidance for producing operations
Operations that create characters (`Replace`, `ToUpper`/`ToLower` variants, `Insert`, `Remove`, `PadLeft`/`PadRight`, `Normalize`, `ReplaceLineEndings`) SHALL return a Stringlet over a newly allocated string only when the result differs from the input, and SHALL return the input unchanged without allocating otherwise.

#### Scenario: Replace with no match
- **WHEN** `s.Replace("zzz", "y")` is called on a Stringlet not containing `"zzz"`
- **THEN** the result is the same view (same source, start, length) and zero bytes are allocated

#### Scenario: Pad not needed
- **WHEN** `s.PadLeft(3)` is called on a 5-char Stringlet
- **THEN** the same view is returned without allocation

### Requirement: Split returns an array of views
`Split` SHALL return `Stringlet[]` for all `string.Split` overloads (including `StringSplitOptions.TrimEntries` on every target), where each element is a view over the original source string.

#### Scenario: Split pieces share source
- **WHEN** `parts = new Stringlet("a,b,c").Split(',')`
- **THEN** `parts.Length` is 3 and every element's `OriginalString` is the input's source string

### Requirement: Streaming split and line enumeration
Stringlet SHALL provide `EnumerateSplit(...)` (mirroring the `Split` overload parameters) and `EnumerateLines()`, returning struct enumerables whose `Current` is a Stringlet, which allocate nothing during enumeration. `EnumerateLines` SHALL recognize the same line terminators as `string.ReplaceLineEndings`.

#### Scenario: Enumerate lines of a large text
- **WHEN** `foreach (var line in text.EnumerateLines())` runs over a multi-megabyte Stringlet
- **THEN** each line equals the corresponding line from `text.ToString().Split` on line terminators, and zero bytes are allocated

#### Scenario: Pieces can be stored
- **WHEN** a piece from `EnumerateSplit(',')` is added to a `List<Stringlet>`
- **THEN** it compiles and the stored value remains valid after enumeration ends

### Requirement: Operators
Stringlet SHALL support `+` (concatenation producing a Stringlet over a new string) with Stringlet and string operands, matching `string` concatenation semantics including null handling.

#### Scenario: Concatenation
- **WHEN** `r = (Stringlet)"ab" + "cd"`
- **THEN** `r` is a Stringlet equal to `"abcd"`
