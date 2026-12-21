# stringlet-equality Specification

## Purpose

Defines how Stringlets are compared, hashed, and ordered so they behave like `string` values in equality checks, sorting, and hash-based collections, including hash-code parity with `string`.

## Requirements

### Requirement: Content-based ordinal equality
`Equals`, `==`, and `!=` SHALL compare character content ordinally, independent of source string or offset. Operators SHALL exist for (Stringlet, Stringlet), (Stringlet, string), and (string, Stringlet) without ambiguity. Null equals only null.

#### Scenario: Same text from different sources
- **WHEN** `a = new Stringlet("xxhello", 2, 5)` and `b = new Stringlet("hello!!", 0, 5)`
- **THEN** `a == b` is true and `a.Equals(b)` is true

#### Scenario: Comparing with a string literal
- **WHEN** `s == "hello"` is written with `s` a Stringlet
- **THEN** it compiles without ambiguity and compares by content

### Requirement: Comparison-aware equality
Stringlet SHALL provide `Equals(Stringlet, StringComparison)` and static `Equals(a, b, StringComparison)` matching `string` semantics.

#### Scenario: Ignore case
- **WHEN** `s.Equals("HELLO", StringComparison.OrdinalIgnoreCase)` is called on `"hello"`
- **THEN** it returns true

### Requirement: Hash code parity with string
`GetHashCode()` SHALL return the same value as `string.GetHashCode()` for the same content within the same process, on every supported runtime (.NET Core/.NET, .NET Framework, and others), including when the netstandard2.0 build is used.

#### Scenario: Slice hash equals string hash
- **WHEN** `s = new Stringlet("xxhello", 2, 5)`
- **THEN** `s.GetHashCode() == "hello".GetHashCode()`

#### Scenario: Parity on .NET Framework
- **WHEN** the test suite runs on .NET Framework 4.8 against the netstandard2.0 build
- **THEN** hash parity holds for randomized inputs

### Requirement: Ordering
Stringlet SHALL implement `IComparable<Stringlet>` and `IComparable` with `CompareTo` using the same (culture-sensitive) semantics as `string.CompareTo`, and static `Compare`/`CompareOrdinal` overloads matching `string`.

#### Scenario: CompareTo matches string
- **WHEN** `a.CompareTo(b)` is called for Stringlets `a`, `b`
- **THEN** its sign equals the sign of `a.ToString().CompareTo(b.ToString())`

### Requirement: StringletComparer
A `StringletComparer` SHALL provide `Ordinal`, `OrdinalIgnoreCase`, `CurrentCulture`, `CurrentCultureIgnoreCase`, `InvariantCulture`, and `InvariantCultureIgnoreCase` instances implementing `IEqualityComparer<Stringlet>` and `IComparer<Stringlet>`, with results identical to the corresponding `StringComparer`.

#### Scenario: Case-insensitive dictionary
- **WHEN** a `Dictionary<Stringlet, int>` uses `StringletComparer.OrdinalIgnoreCase` and contains key `"Hello"`
- **THEN** looking up `"HELLO"` succeeds

### Requirement: Alternate lookup on net9+ targets
On target frameworks with `IAlternateEqualityComparer` (net10.0, net11.0), `StringletComparer` instances SHALL implement `IAlternateEqualityComparer<string, Stringlet>`, so a `Dictionary<Stringlet, TValue>` can be queried with a `string` without conversion.

#### Scenario: Query with string key
- **WHEN** `dict.GetAlternateLookup<string>()` is used on a `Dictionary<Stringlet, int>` created with `StringletComparer.Ordinal`
- **THEN** lookups by `string` find entries with equal content

### Requirement: Ignore-case equality and ordering on ASCII text without allocation on netstandard2.0
On the netstandard2.0 build, `Equals` and `Compare` with `StringComparison.OrdinalIgnoreCase`, and the `Equals` and
`Compare` of `StringletComparer.OrdinalIgnoreCase`, SHALL allocate nothing when every character they compare before
reaching a result is ASCII. Results SHALL equal the running runtime's `string` method in every case: the same
equality, and a comparison of the same sign.

#### Scenario: Keyword match on .NET Framework
- **WHEN** `word.Equals("select", StringComparison.OrdinalIgnoreCase)` is called on a slice `"SELECT"` of a longer
  string, using the netstandard2.0 build
- **THEN** it returns true and allocates nothing

#### Scenario: Ordering folds to upper case
- **WHEN** `Stringlet.Compare(a, b, StringComparison.OrdinalIgnoreCase)` is called with `a` = `"_"` and `b` = `"a"`,
  using the netstandard2.0 build
- **THEN** the result is positive, as `string.Compare("_", "a", StringComparison.OrdinalIgnoreCase)` is, because
  `'a'` compares as `'A'` (0x41), below `'_'` (0x5F)

#### Scenario: Different lengths
- **WHEN** `Equals` with `OrdinalIgnoreCase` is called on views of different lengths, using the netstandard2.0 build
- **THEN** it returns false and allocates nothing, whatever characters they contain

#### Scenario: Non-ASCII text keeps the runtime's answer
- **WHEN** the views contain characters outside ASCII where they are compared, such as `"ı"` against `"I"`, using the
  netstandard2.0 build
- **THEN** the result equals the running runtime's `string.Equals` or the sign of its `string.Compare`, on .NET
  Framework and on .NET
