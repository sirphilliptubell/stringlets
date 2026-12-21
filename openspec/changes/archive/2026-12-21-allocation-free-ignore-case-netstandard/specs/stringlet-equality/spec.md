## ADDED Requirements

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
