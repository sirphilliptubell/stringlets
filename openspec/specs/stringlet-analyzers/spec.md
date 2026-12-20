# stringlet-analyzers Specification

## Purpose

Diagnostics and code fixes shipped with the Stringlets packages that point out code which copies or misuses a
Stringlet where the Stringlet itself would do, and rewrite it to the copy-free form.

## Requirements

### Requirement: Needless string conversion passed as an argument
The analyzer SHALL report `STRINGLET002` at an argument that is `s.ToString()` or `(string)s` on a Stringlet `s` when
the same call, with that argument replaced by `s` or by `s.AsSpan()`, binds without errors to an overload whose
parameter in that position is `Stringlet` or `ReadOnlySpan<char>`. Instance, static and extension methods and
constructors SHALL all count.

#### Scenario: Builder append
- **WHEN** code calls `sb.Append(s.ToString())` on a `StringBuilder`
- **THEN** `STRINGLET002` is reported at `s.ToString()`

#### Scenario: Span parse overload
- **WHEN** code calls `int.Parse(s.ToString())` on .NET 6 or later
- **THEN** `STRINGLET002` is reported at `s.ToString()`

#### Scenario: Stringlet lookup extension
- **WHEN** code calls `dict.TryGetValue((string)s, out var v)` on a `Dictionary<string, int>`
- **THEN** `STRINGLET002` is reported at `(string)s`

#### Scenario: Stringlet's own overloads
- **WHEN** code calls `a.StartsWith(b.ToString())` where `a` and `b` are Stringlets
- **THEN** `STRINGLET002` is reported at `b.ToString()`

#### Scenario: Only a string parameter exists
- **WHEN** code calls `list.Add(s.ToString())` on a `List<string>`, or `dict.Add(s.ToString(), 1)`
- **THEN** no diagnostic is reported

#### Scenario: Only an object overload would bind
- **WHEN** the only overload the call would bind to without the conversion takes `object` in that position
- **THEN** no diagnostic is reported

### Requirement: Needless string conversion in an interpolation hole
The analyzer SHALL report `STRINGLET002` at an interpolation hole whose expression is `s.ToString()` or `(string)s` on a
Stringlet `s` when the interpolated string is built by an interpolated-string handler that can format the Stringlet
without a string: a handler with an `AppendFormatted` overload taking `Stringlet`, or any handler when the Stringlet
type implements `ISpanFormattable`.

#### Scenario: Interpolated string on .NET 6 or later
- **WHEN** code writes `string t = $"id={s.ToString()}";` targeting .NET 6 or later
- **THEN** `STRINGLET002` is reported at `s.ToString()`

#### Scenario: Stringlet builder handler on any target
- **WHEN** code writes `builder.Append($"id={s.ToString()}")` on a `StringletBuilder`, targeting netstandard2.0
- **THEN** `STRINGLET002` is reported at `s.ToString()`

#### Scenario: Interpolation without a handler
- **WHEN** code writes `string t = $"id={s.ToString()}";` against the netstandard2.0 build of Stringlet, where the
  string is built by `string.Format`
- **THEN** no diagnostic is reported

### Requirement: Code fix for a needless string conversion
A code fix SHALL be offered for `STRINGLET002` that replaces the conversion with `s` when that binds to a `Stringlet` or
`ReadOnlySpan<char>` overload, and otherwise with `s.AsSpan()`. The fixed code SHALL compile and bind to that overload;
alignment and format in an interpolation hole SHALL be kept.

#### Scenario: Fix to the Stringlet itself
- **WHEN** the fix is applied to `dict.TryGetValue(s.ToString(), out var v)`
- **THEN** the code becomes `dict.TryGetValue(s, out var v)` and calls the Stringlet lookup extension

#### Scenario: Fix to a span where the bare Stringlet is ambiguous
- **WHEN** the fix is applied to `sb.Append(s.ToString())` on a `StringBuilder`
- **THEN** the code becomes `sb.Append(s.AsSpan())`

#### Scenario: Fix in an interpolation hole
- **WHEN** the fix is applied to `$"[{s.ToString(),8}]"`
- **THEN** the code becomes `$"[{s,8}]"`

### Requirement: Ignored format specifier on a Stringlet
The analyzer SHALL report `STRINGLET003` at the format specifier of an interpolation hole whose expression has the
Stringlet type, because Stringlet formats as its characters and ignores the specifier. A code fix SHALL remove the
specifier and keep any alignment.

#### Scenario: Specifier reported and removed
- **WHEN** code writes `$"{s:U}"`
- **THEN** `STRINGLET003` is reported, and the fix changes it to `$"{s}"`

#### Scenario: Alignment kept
- **WHEN** the fix is applied to `$"{s,-10:x}"`
- **THEN** the code becomes `$"{s,-10}"`

#### Scenario: Alignment alone is fine
- **WHEN** code writes `$"{s,10}"`
- **THEN** no diagnostic is reported

### Requirement: Severity and identity of the new rules
`STRINGLET002` (category Performance) and `STRINGLET003` (category Usage) SHALL be enabled by default with Info severity,
link to the README's Analyzer section, and be listed in the analyzer release tracking file.

#### Scenario: Builds that treat warnings as errors
- **WHEN** a project with `TreatWarningsAsErrors` contains code that triggers either rule
- **THEN** the build still succeeds and the diagnostic appears as a suggestion

### Requirement: Rules work with embedded Stringlet
Both rules and their code fixes SHALL recognise the Stringlet type that Stringlets.Embedded compiles into a project,
under that project's configured namespace.

#### Scenario: Renamed namespace
- **WHEN** a project embeds Stringlet under namespace `MyLib.Text` and calls `sb.Append(s.ToString())`
- **THEN** `STRINGLET002` is reported and the fix produces `sb.Append(s.AsSpan())`
