# affix-removal Specification

## Purpose

Lets callers remove one prefix or suffix from a Stringlet when it is present, getting the rest as a zero-copy view,
without repeating the affix's length.

## Requirements

### Requirement: Remove a prefix or suffix
`Stringlet` SHALL provide `RemovePrefix(char)`, `RemovePrefix(Stringlet)`, `RemovePrefix(Stringlet, StringComparison)`,
and the same three `RemoveSuffix` overloads. When this view starts (or ends) with the value, they SHALL return the view
without it; otherwise they SHALL return this view unchanged. Only one occurrence SHALL be removed.

#### Scenario: Prefix present
- **WHEN** `"/api/orders"` calls `RemovePrefix("/api")`
- **THEN** it returns `"/orders"`, a view over the same source

#### Scenario: Prefix absent
- **WHEN** `"/web/home"` calls `RemovePrefix("/api")`
- **THEN** it returns the same view (same source, start and length)

#### Scenario: Only one occurrence
- **WHEN** `"--verbose"` calls `RemovePrefix('-')` and `"file.txt.txt"` calls `RemoveSuffix(".txt")`
- **THEN** they return `"-verbose"` and `"file.txt"`

### Requirement: Try to remove a prefix or suffix
`Stringlet` SHALL provide `TryRemovePrefix` and `TryRemoveSuffix` with the same parameters as `RemovePrefix` plus a
final `out Stringlet rest`. They SHALL return true and set `rest` to the view without the affix when it is present,
and return false and set `rest` to this view otherwise.

#### Scenario: Command dispatch
- **WHEN** `"GET /index"` calls `TryRemovePrefix("GET ", out var path)`
- **THEN** it returns true and `path` is `"/index"`

#### Scenario: Absent
- **WHEN** `"POST /x"` calls `TryRemovePrefix("GET ", out var path)`
- **THEN** it returns false and `path` is the same view as the input

### Requirement: Comparison rules
The overloads without `StringComparison` SHALL compare ordinally. The `StringComparison` overloads SHALL accept
`Ordinal` and `OrdinalIgnoreCase`, matching exactly when `StartsWith`/`EndsWith` with that comparison return true.
Other comparisons and undefined values SHALL throw `ArgumentException` with parameter name `comparisonType`.

#### Scenario: Ordinal by default
- **WHEN** `"Content-Type"` calls `RemovePrefix("content-")`
- **THEN** it returns `"Content-Type"` unchanged

#### Scenario: Ignore case
- **WHEN** `"Content-Type"` calls `RemovePrefix("content-", StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns `"Type"`

#### Scenario: Culture comparison rejected
- **WHEN** `RemoveSuffix("x", StringComparison.InvariantCulture)` is called
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

### Requirement: Edge values
An empty affix SHALL always be present and removing it SHALL return this view. A null-state affix SHALL throw
`ArgumentNullException` with the affix parameter's name. The null state SHALL be matched as an empty view, and every
view returned from it SHALL be the null state.

#### Scenario: Empty affix
- **WHEN** `"abc"` calls `TryRemoveSuffix("", out var rest)`
- **THEN** it returns true and `rest` is the same view as the input

#### Scenario: Null-state source
- **WHEN** `default(Stringlet)` calls `RemovePrefix("a")`, `TryRemovePrefix("a", out var rest)` and
  `TryRemovePrefix("", out var rest2)`
- **THEN** the first returns the null state, the second returns false and the third true, as `StartsWith` on an empty
  view gives, and `rest` and `rest2` are the null state

#### Scenario: Null-state affix
- **WHEN** `"abc"` calls `RemovePrefix(default(Stringlet))`
- **THEN** it throws `ArgumentNullException`

### Requirement: Consistency and allocation
For every input, the results SHALL equal checking `StartsWith`/`EndsWith` with the same comparison and slicing off the
affix's length, on every target. None of these members SHALL allocate.

#### Scenario: Property against StartsWith
- **WHEN** random views and affixes, including empty ones and non-ASCII letters, are passed to each overload
- **THEN** the results equal those computed from `StartsWith`/`EndsWith` and `Slice`, and no call allocates
