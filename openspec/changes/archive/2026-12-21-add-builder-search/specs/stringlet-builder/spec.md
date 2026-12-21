## ADDED Requirements

### Requirement: Searching a builder
`StringletBuilder` and `ValueStringletBuilder` SHALL provide `Contains`, `IndexOf`, `LastIndexOf`, `StartsWith` and
`EndsWith`, each taking a `Stringlet` or a `char` value and optionally a `StringComparison`; `IndexOf` and
`LastIndexOf` SHALL also take an optional `startIndex`. Each SHALL return what the same `string` member returns, on
.NET 11, for the builder's current text with the same arguments and comparison.

#### Scenario: Checking what was built
- **WHEN** a builder holds `"Content-Type: text/html"` and calls `Contains("text/")` and `IndexOf(':')`
- **THEN** they return true and 12

#### Scenario: Match across appended pieces
- **WHEN** a `StringletBuilder` appends `"ab"` and then `"cd"` as separate references and calls `IndexOf("bc")`
- **THEN** it returns 1

#### Scenario: Searching backward from an index
- **WHEN** a builder holding `"a.b.c"` calls `LastIndexOf('.', 2)`
- **THEN** it returns 1

### Requirement: Builder search defaults to ordinal
When no `StringComparison` is given, the builder search members SHALL compare ordinally, unlike `string.IndexOf(string)`
and `string.StartsWith(string)`, which are culture-sensitive.

#### Scenario: No culture matching
- **WHEN** a builder holding `"strasse"` calls `StartsWith("straße")` with no comparison
- **THEN** it returns false, on every target and culture

### Requirement: Ignore-case builder search
With `StringComparison.OrdinalIgnoreCase`, the builder search members SHALL match where the same `string` member with
that comparison matches.

#### Scenario: Header check in any case
- **WHEN** a builder holding `"Content-Type: TEXT/HTML; Charset=utf-8"` calls `Contains("charset=",
  StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns true

### Requirement: Comparing a builder ignoring case
Both builders SHALL provide `Equals(Stringlet value, StringComparison comparisonType)`, returning whether the
builder's text equals `value` under the comparison. `Equals(ReadOnlySpan<char>)` SHALL stay ordinal, as on
`StringBuilder`.

#### Scenario: Equal ignoring case
- **WHEN** a builder holding `"GET"` calls `Equals("get", StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns true, and `Equals("get", StringComparison.Ordinal)` returns false

### Requirement: Replacing ignoring case
Both builders SHALL provide `Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType)` and
`Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count, StringComparison comparisonType)`,
replacing every non-overlapping match left to right. The resulting text SHALL equal `string.Replace(oldValue,
newValue, comparisonType)` on the text in range, on .NET 11. A null-state or empty `newValue` SHALL remove the matches.

#### Scenario: Removing a token in any case
- **WHEN** a builder holding `"a X-Debug b x-debug c"` calls `Replace("x-debug ", "", StringComparison.OrdinalIgnoreCase)`
- **THEN** its text is `"a b c"`

#### Scenario: Within a range
- **WHEN** a builder holding `"AaAa"` calls `Replace("a", "-", 2, 2, StringComparison.OrdinalIgnoreCase)`
- **THEN** its text is `"Aa--"`

#### Scenario: Unmatched text keeps its references
- **WHEN** a `StringletBuilder` built from references to two long strings replaces a short match in the first
- **THEN** the second string's text is still referenced, not copied, as for the ordinal `Replace`

### Requirement: Builder search arguments
The new members SHALL throw `ArgumentNullException` for a null-state search value or `oldValue`, `ArgumentException`
with parameter name `comparisonType` for a comparison other than `Ordinal` or `OrdinalIgnoreCase` or an undefined
value, `ArgumentException` for an empty `oldValue` as `StringBuilder.Replace` does, and `ArgumentOutOfRangeException`
for a `startIndex` or range outside the text.

#### Scenario: Culture comparison rejected
- **WHEN** a builder calls `IndexOf("x", StringComparison.CurrentCulture)`
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

#### Scenario: Empty old value
- **WHEN** a builder calls `Replace("", "x", StringComparison.OrdinalIgnoreCase)`
- **THEN** it throws `ArgumentException`

### Requirement: Comparing with the null state
`Equals(Stringlet value, StringComparison comparisonType)` SHALL return false for a null-state `value`, as
`string.Equals` does for null, rather than throw.

#### Scenario: Null-state value
- **WHEN** a builder holding `""` calls `Equals(default(Stringlet), StringComparison.Ordinal)`
- **THEN** it returns false

### Requirement: Empty search value
An empty search value SHALL give the result the same `string` member gives for an empty value on .NET 11, on every
target, including .NET Framework, whose `LastIndexOf("")` differs.

#### Scenario: Empty search value
- **WHEN** a builder holding `"abc"` calls `IndexOf("")` and `Contains("")`
- **THEN** they return 0 and true

### Requirement: Builder search doesn't build the text
The builder search and comparison members SHALL not allocate the builder's text as a string; on .NET 8 or later they
SHALL allocate nothing on the managed heap, for both comparisons. On netstandard2.0, `OrdinalIgnoreCase` SHALL allocate
nothing on ASCII text. Ignore-case `Replace` SHALL allocate only what the ordinal `Replace` allocates for the same edit.

#### Scenario: Allocation
- **WHEN** each search member runs on a `StringletBuilder` of several referenced pieces on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Builder search fidelity
For random sequences of appends and edits, every new member SHALL return what the same call on `ToString()` returns
(for `Replace`, leave the same text), with matches placed across segment boundaries, and the model-based fidelity test
SHALL include the new operations.

#### Scenario: Differential test
- **WHEN** random builders, values (including matches spanning pieces and non-ASCII letters) and both comparisons are
  checked against the `string` members of `ToString()`
- **THEN** every result matches, on every test target and the netstandard2.0 build

### Requirement: Builder search documentation
`docs/builders.md` SHALL document the search, comparison and ignore-case `Replace` members, state that they default to
ordinal, and show removing text with `Replace(value, "")`. `docs/migrating.md` SHALL list them in its additions table.

#### Scenario: Documentation examples compile
- **WHEN** the documentation snippet tests compile and run the examples
- **THEN** they compile and print the values their comments state
