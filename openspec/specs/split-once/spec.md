# split-once Specification

## Purpose

Lets callers split a Stringlet once, at the first or last occurrence of a separator, into zero-copy views of the text
before and after it, without index arithmetic.

## Requirements

### Requirement: Split at the first occurrence
`Stringlet` SHALL provide `TrySplitFirst(char separator, out Stringlet before, out Stringlet after)`,
`TrySplitFirst(Stringlet separator, out Stringlet before, out Stringlet after)` and
`TrySplitFirst(Stringlet separator, StringComparison comparisonType, out Stringlet before, out Stringlet after)`.
When the separator occurs, it SHALL return true, with `before` the view up to its first occurrence and `after` the view
following it, both over the same source string.

#### Scenario: Key and value
- **WHEN** `"name=Ishmael=sailor"` calls `TrySplitFirst('=', out var key, out var value)`
- **THEN** it returns true, `key` is `"name"` and `value` is `"Ishmael=sailor"`

#### Scenario: Multi-character separator
- **WHEN** `"a::b::c"` calls `TrySplitFirst("::", out var before, out var after)`
- **THEN** `before` is `"a"` and `after` is `"b::c"`

#### Scenario: Views over the source
- **WHEN** a slice of a longer string is split
- **THEN** `before` and `after` have the slice's `OriginalString` and nothing is allocated

#### Scenario: Separator at the edges
- **WHEN** `"=x"` and `"x="` call `TrySplitFirst('=', ...)`
- **THEN** the first gives `before` `""` and `after` `"x"`, and the second gives `before` `"x"` and `after` `""`

### Requirement: Split at the last occurrence
`Stringlet` SHALL provide `TrySplitLast` with the same three overloads, splitting at the last occurrence of the
separator instead of the first, with the same results otherwise.

#### Scenario: File extension
- **WHEN** `"archive.tar.gz"` calls `TrySplitLast('.', out var name, out var extension)`
- **THEN** it returns true, `name` is `"archive.tar"` and `extension` is `"gz"`

#### Scenario: Overlapping separator
- **WHEN** `"aaa"` calls `TrySplitLast("aa", out var before, out var after)`
- **THEN** `before` is `"a"` and `after` is `""`, as `LastIndexOf("aa", StringComparison.Ordinal)` gives index 1

### Requirement: Separator not found
When the separator doesn't occur, `TrySplitFirst` and `TrySplitLast` SHALL return false, with `before` equal to this
view (the same source and range) and `after` the empty view at its end, which is not the null state unless this view is.

#### Scenario: No separator
- **WHEN** `"localhost"` calls `TrySplitFirst(':', out var host, out var port)`
- **THEN** it returns false, `host` is the same view as the input and `port` is empty and not the null state

### Requirement: Empty separator
An empty `Stringlet` separator SHALL match at the start for `TrySplitFirst` (true, `before` empty, `after` the whole
view) and at the end for `TrySplitLast` (true, `before` the whole view, `after` empty), on every target, including
.NET Framework, whose `LastIndexOf("")` returns `Length - 1`.

#### Scenario: Empty separator
- **WHEN** `"abc"` calls `TrySplitFirst("", ...)` and `TrySplitLast("", ...)`
- **THEN** the first gives `""` and `"abc"`, and the second gives `"abc"` and `""`, both returning true

### Requirement: Null state and argument validation
The null state SHALL be searched as an empty view, and every output view of it SHALL be the null state. A null-state
`Stringlet` separator SHALL throw `ArgumentNullException` with parameter name `separator`. A comparison other than
`Ordinal` or `OrdinalIgnoreCase` SHALL throw `ArgumentException` with parameter name `comparisonType`, and an undefined
`StringComparison` value SHALL throw it too.

#### Scenario: Null-state source
- **WHEN** `default(Stringlet)` calls `TrySplitFirst('=', out var a, out var b)` and `TrySplitFirst("", out var c, out var d)`
- **THEN** the first returns false and the second true, as `IndexOf` on an empty view gives, and `a`, `b`, `c` and `d`
  are all the null state

#### Scenario: Null-state separator
- **WHEN** `"a=b"` calls `TrySplitFirst(default(Stringlet), out _, out _)`
- **THEN** it throws `ArgumentNullException` with parameter name `separator`

#### Scenario: Culture comparison rejected
- **WHEN** `TrySplitFirst("x", StringComparison.CurrentCulture, out _, out _)` is called
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

### Requirement: Ignore-case comparison
With `StringComparison.OrdinalIgnoreCase`, the separator SHALL be found exactly where
`IndexOf`/`LastIndexOf(separator, StringComparison.OrdinalIgnoreCase)` finds it, and the outputs SHALL exclude the
matched characters.

#### Scenario: Case-insensitive separator
- **WHEN** `"SELECT a FROM t"` calls `TrySplitFirst(" from ", StringComparison.OrdinalIgnoreCase, out var cols, out var table)`
- **THEN** `cols` is `"SELECT a"` and `table` is `"t"`

### Requirement: Consistency with IndexOf
For every input and non-empty separator, the results SHALL equal slicing this view around the index that ordinal (or
ordinal-ignore-case) `IndexOf` or `LastIndexOf` returns, on every target. Neither method SHALL allocate.

#### Scenario: Property against IndexOf
- **WHEN** random views and non-empty separators, including non-ASCII letters, are split with each overload
- **THEN** the return value and outputs equal those computed from `IndexOf`/`LastIndexOf` and `Slice`, and no call
  allocates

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
