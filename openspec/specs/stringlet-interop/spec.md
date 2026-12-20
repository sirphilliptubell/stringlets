# stringlet-interop Specification

## Purpose

Defines how Stringlet integrates with the rest of .NET: string interpolation and formatting, JSON serialization, and calls into BCL APIs that accept spans, without introducing ambiguities or hidden allocations.

## Requirements

### Requirement: Allocation-free interpolation
On net6.0 and later, Stringlet SHALL implement `ISpanFormattable` (and `IFormattable`) so that using it in an interpolated string copies its characters directly without materializing an intermediate string.

#### Scenario: Interpolating a slice
- **WHEN** `$"[{s}]"` is evaluated with `s` a slice `"uick B"` on net8.0
- **THEN** the result is `"[uick B]"` and no intermediate string for `s` is allocated

### Requirement: JSON serialization
On net6.0 and later, Stringlet SHALL serialize with `System.Text.Json` as a JSON string (or `null` for the null state) and deserialize from a JSON string or null, without requiring consumer configuration.

#### Scenario: Round trip
- **WHEN** a record `{ Name: Stringlet }` with `Name` a slice `"uick B"` is serialized and deserialized
- **THEN** the JSON is `{"Name":"uick B"}` and the deserialized `Name` equals `"uick B"`

#### Scenario: Null
- **WHEN** a null Stringlet is serialized
- **THEN** the JSON value is `null`, and deserializing `null` yields a Stringlet with `IsNull` true

### Requirement: BCL span-overload compatibility
Passing a Stringlet to a BCL API whose only applicable overload takes `ReadOnlySpan<char>` (at least `int.Parse`/`TryParse`, `double.Parse`, `Guid.Parse`, `Path.GetFileName` on targets that have those overloads) SHALL compile and bind to the span overload.

#### Scenario: Span-only API
- **WHEN** `int.Parse(s, CultureInfo.InvariantCulture)` is compiled against net8.0 with `s` a Stringlet
- **THEN** it compiles, binds to the `ReadOnlySpan<char>` overload, and parses the view's characters

#### Scenario: Regression guard
- **WHEN** a change makes a verified span-only call ambiguous or bind to an `object` overload
- **THEN** the compile-test project fails the build

### Requirement: Span-or-object BCL overloads
Where a BCL method has both a `ReadOnlySpan<char>` and an `object` overload (at least `StringBuilder.Append`, `TextWriter.Write`, `Console.Write`, `string.Concat`), passing a Stringlet SHALL fail to compile as ambiguous rather than silently bind to `object`. The README SHALL document these cases with the `AsSpan()` workaround.

#### Scenario: Span or object
- **WHEN** `sb.Append(s)` is compiled against net8.0 with `s` a Stringlet
- **THEN** compilation fails with an ambiguity error, and `sb.Append(s.AsSpan())` appends the view's characters without allocating a string

### Requirement: Bundled analyzer and code fix
The package SHALL include a Roslyn analyzer and code fix (in `analyzers/dotnet/cs`) that: offers a code fix inserting `.AsSpan()` on the Stringlet argument for an ambiguity error (CS0121) between a `ReadOnlySpan<char>` and an `object` overload; and reports a warning `STRINGLET001` when a Stringlet is converted to `object` for a parameter of a method that has a sibling overload taking `ReadOnlySpan<char>` in the same position, with the same code fix.

#### Scenario: Fixing the ambiguity
- **WHEN** `sb.Append(s)` fails with CS0121 and the user applies the offered fix
- **THEN** the code becomes `sb.Append(s.AsSpan())` and compiles

#### Scenario: Silent boxing
- **WHEN** a Stringlet is passed to a method's `object` parameter and that method group also has a `ReadOnlySpan<char>` overload at that position
- **THEN** `STRINGLET001` is reported at the argument, and the fix inserts `.AsSpan()`

#### Scenario: No false positives
- **WHEN** a Stringlet is passed to an `object` parameter of a method with no span sibling (for example `list.Add(s)` on `List<object>`)
- **THEN** no diagnostic is reported
