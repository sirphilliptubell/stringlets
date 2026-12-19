# Spec Delta

## ADDED Requirements

### Requirement: Casing-converting appends and inserts
`StringletBuilder` and `ValueStringletBuilder` SHALL provide `Append(Stringlet, Casing)`, `Append(string?, Casing)`,
`Insert(int, Stringlet, Casing)` and `Insert(int, string?, Casing)`. They SHALL add the value's text converted as
`casing` specifies (see the casing-conversion capability). A null string or null Stringlet appends nothing.
`StringletBuilder`'s overloads SHALL return the same instance.

#### Scenario: Append converts
- **WHEN** `Append(Stringlet over "Hello", Casing.UpperInvariant)` is called on an empty builder
- **THEN** `ToString()` returns "HELLO"

#### Scenario: Insert converts
- **WHEN** a builder holds "ad", and `Insert(1, "BC", Casing.LowerInvariant)` is called
- **THEN** `ToString()` returns "abcd"

#### Scenario: Matches StringBuilder with a pre-converted value
- **WHEN** any sequence of operations includes casing appends and inserts
- **THEN** the builder's text equals a `StringBuilder` given the same sequence with each value converted first by the matching BCL method

### Requirement: Casing is applied at the call
A casing append or insert SHALL convert the text once, at the time of the call. Culture-sensitive values SHALL use
`CultureInfo.CurrentCulture` as it is then. Later changes to `CurrentCulture` SHALL NOT affect the builder's text, and
every builder member (indexer, `Equals`, `CopyTo`, `GetChunks`, `Replace`, `ToString`, `ToStringlet`) SHALL see the
converted text.

#### Scenario: Culture change after append
- **WHEN** `Append("i", Casing.Upper)` is called under tr-TR, then `CurrentCulture` is set to en-US
- **THEN** `ToString()` returns "İ"

#### Scenario: Chunks expose converted text
- **WHEN** a long Stringlet is appended with `Casing.UpperInvariant`, then `GetChunks()` is enumerated
- **THEN** the concatenated chunks equal the uppercased text

### Requirement: Casing append allocation and referencing
`Append(x, Casing.Unchanged)` SHALL behave exactly like `Append(x)`, including zero-copy referencing above the
threshold. With any other casing value, the converted text SHALL be copied into builder-owned storage, and the source
string SHALL NOT be referenced. Once the builder's pooled storage has grown, casing appends SHALL NOT allocate.

#### Scenario: Unchanged keeps zero-copy
- **WHEN** a 1000-char Stringlet is appended with `Casing.Unchanged`
- **THEN** no characters are copied and nothing is allocated, as with `Append(Stringlet)`

#### Scenario: Reused builder does not allocate
- **WHEN** a builder that was cleared after an earlier run repeats the same sequence of casing appends
- **THEN** the appends allocate nothing

### Requirement: Casing overload resolution
The casing overloads SHALL NOT change which overload existing calls bind to. A call with an `int` argument, including
the literal `0`, SHALL keep binding to the existing `(…, int)` overloads where one exists.

#### Scenario: Insert with an int count
- **WHEN** `Insert(0, "ab", 0)` is compiled
- **THEN** it binds to `Insert(int, string?, int count)`, not to the casing overload
