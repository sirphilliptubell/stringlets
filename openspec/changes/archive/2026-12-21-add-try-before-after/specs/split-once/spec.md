## ADDED Requirements

### Requirement: Non-throwing search methods
`Stringlet` SHALL provide `TryBefore`, `TryAfter`, `TryBeforeLast` and `TryAfterLast`, each with a `char` overload, a
`Stringlet` overload (ordinal) and a `Stringlet` + `StringComparison` overload, returning the view in an `out
Stringlet result`. Each SHALL return what `TrySplitFirst` (or `TrySplitLast` for the `Last` forms) returns for the
same arguments, and `result` SHALL be what `Before`, `After`, `BeforeLast` or `AfterLast` returns.

#### Scenario: Separator found
- **WHEN** `"key=value"` calls `TryAfter('=', out result)`
- **THEN** it returns true and `result` is `"value"`

#### Scenario: Separator missing
- **WHEN** `"localhost"` calls `TryBefore(':', out before)` and `TryAfter(':', out after)`
- **THEN** both return false, `before` is the same view as the input, and `after` is the empty view at its end

#### Scenario: Last occurrence
- **WHEN** `"archive.tar.gz"` calls `TryBeforeLast('.', out name)` and `TryAfterLast('.', out extension)`
- **THEN** both return true, with `name` `"archive.tar"` and `extension` `"gz"`

#### Scenario: Ignoring case
- **WHEN** `"Content-Type: text"` calls `TryAfter("content-type: ", StringComparison.OrdinalIgnoreCase, out value)`
- **THEN** it returns true and `value` is `"text"`

#### Scenario: Same results as the split methods
- **WHEN** any source, separator and comparison are given to the four `Try` methods
- **THEN** each returns the same bool as `TrySplitFirst` or `TrySplitLast`, and its result has the same source
  string, start and length as the matching non-`Try` method's

### Requirement: Non-throwing search arguments and allocation
The `Try` search methods SHALL validate their arguments as `TrySplitFirst` does (`ArgumentNullException` for a
null-state separator, `ArgumentException` with parameter name `comparisonType` for a comparison other than `Ordinal`
or `OrdinalIgnoreCase`) and SHALL allocate nothing on any target.

#### Scenario: Null-state separator
- **WHEN** `"a=b"` calls `TryAfter(default(Stringlet), out _)`
- **THEN** it throws `ArgumentNullException` with parameter name `separator`

#### Scenario: No allocation
- **WHEN** a loop calls each `Try` method with `char` and `Stringlet` separators, both comparisons
- **THEN** the loop allocates 0 bytes
