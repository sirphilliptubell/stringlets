## ADDED Requirements

### Requirement: Text before or after a separator
`Stringlet` SHALL provide `Before`, `After`, `BeforeLast` and `AfterLast`, each with a `char` overload, a `Stringlet`
overload (ordinal) and a `Stringlet` + `StringComparison` overload. `Before(x)` and `After(x)` SHALL return the views
that `TrySplitFirst(x, ...)` returns as `before` and `after`, and `BeforeLast(x)` and `AfterLast(x)` those of
`TrySplitLast(x, ...)`, for every input, including a missing, empty or null-state separator and a null-state source.

#### Scenario: Chained search
- **WHEN** `"quick brown fox"` calls `Before("brown").Trim()` and `After("brown").Trim()`
- **THEN** they return `"quick"` and `"fox"`

#### Scenario: Last occurrence
- **WHEN** `"archive.tar.gz"` calls `BeforeLast('.')` and `AfterLast('.')`
- **THEN** they return `"archive.tar"` and `"gz"`

#### Scenario: Separator not found
- **WHEN** `"localhost"` calls `Before(':')` and `After(':')`
- **THEN** `Before` returns the same view as the input and `After` returns the empty view at its end, which is not the
  null state

#### Scenario: Ignoring case
- **WHEN** `"quick Brown"` calls `Before("brown")` and `Before("brown", StringComparison.OrdinalIgnoreCase)`
- **THEN** the first returns `"quick Brown"`, because the ordinal search finds nothing, and the second returns
  `"quick "`

#### Scenario: Same results as the split methods
- **WHEN** any source, separator and comparison are given to `Before`, `After`, `BeforeLast` and `AfterLast`
- **THEN** each result has the same source string, start and length as the matching output of `TrySplitFirst` or
  `TrySplitLast`

### Requirement: Search method arguments
The search methods SHALL validate their arguments as `TrySplitFirst` does: a null-state `Stringlet` separator throws
`ArgumentNullException` with parameter name `separator`, and a comparison other than `Ordinal` or `OrdinalIgnoreCase`,
or an undefined `StringComparison` value, throws `ArgumentException` with parameter name `comparisonType`.

#### Scenario: Null-state separator
- **WHEN** `"a=b"` calls `After(default(Stringlet))`
- **THEN** it throws `ArgumentNullException` with parameter name `separator`

#### Scenario: Culture comparison rejected
- **WHEN** `"a=b"` calls `Before("=", StringComparison.InvariantCulture)`
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

### Requirement: Search methods don't allocate
The search methods SHALL return views over the source string and allocate nothing for ordinal comparisons, on every
target, and for `OrdinalIgnoreCase` wherever `TrySplitFirst` doesn't allocate.

#### Scenario: Ordinal search
- **WHEN** `Before`, `After`, `BeforeLast` and `AfterLast` run with an ordinal separator on .NET 8 or later
- **THEN** no bytes are allocated
