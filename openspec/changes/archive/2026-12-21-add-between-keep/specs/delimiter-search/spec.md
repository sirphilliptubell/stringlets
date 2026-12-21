## ADDED Requirements

### Requirement: Keeping delimiters
`Between`, `TryBetween` and `EnumerateBetween` SHALL each have overloads that take a `Keep` value after the
delimiters and any comparison. `Keep` is a flags enum backed by `byte`, with `None = 0`, `Left = 1`, `Right = 2` and
`Both = 3`. `Left` SHALL widen each result to start where the left delimiter starts, and `Right` to end where the
right delimiter ends. The overloads without a `Keep` SHALL behave as `Keep.None`.

#### Scenario: Keep the left delimiter
- **WHEN** `"za bz"` calls `Between("a", "b", Keep.Left)`
- **THEN** it returns `"a "`

#### Scenario: Keep the right delimiter
- **WHEN** `"za bz"` calls `Between("a", "b", Keep.Right)`
- **THEN** it returns `" b"`

#### Scenario: Keep both delimiters
- **WHEN** `"f(x)"` calls `Between('(', ')', Keep.Both)`
- **THEN** it returns `"(x)"`, a view over the same source string starting at index 1

#### Scenario: Keep none is the default
- **WHEN** `"f(x)"` calls `Between('(', ')', Keep.None)` and `Between('(', ')')`
- **THEN** both return `"x"`

#### Scenario: Every occurrence with delimiters
- **WHEN** `"{a} {b}"` calls `EnumerateBetween('{', '}', Keep.Both)`
- **THEN** it yields `"{a}"` and `"{b}"`

### Requirement: Kept delimiters come from the source
A kept delimiter SHALL be the source's text where the delimiter matched, so under `OrdinalIgnoreCase` it keeps the
source's casing.

#### Scenario: Ignore-case match
- **WHEN** `"<B>bold</B>"` calls `Between("<b>", "</b>", StringComparison.OrdinalIgnoreCase, Keep.Both)`
- **THEN** it returns `"<B>bold</B>"`

### Requirement: Keep doesn't change a miss
When either delimiter is missing, the `Keep` overloads SHALL return what the overloads without `Keep` return: `Between`
the empty view at the end of the source view, `TryBetween` false with that view, and `EnumerateBetween` no further
items.

#### Scenario: Missing right delimiter
- **WHEN** `"f(x"` calls `TryBetween('(', ')', Keep.Both, out result)`
- **THEN** it returns false and `result` is the empty view at index 3

### Requirement: Keep argument
The `Keep` overloads SHALL throw `ArgumentOutOfRangeException` with parameter name `keep` for a value that is not a
combination of `Left` and `Right`, and otherwise validate their arguments as the overloads without `Keep` do.

#### Scenario: Undefined value
- **WHEN** `"f(x)"` calls `Between('(', ')', (Keep)4)`
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `keep`

### Requirement: Keeping delimiters doesn't allocate
The `Keep` overloads of `Between`, `TryBetween` and `EnumerateBetween` (enumerated with `foreach`) SHALL allocate
nothing on any target.

#### Scenario: Keep in a loop
- **WHEN** a loop calls `Between('(', ')', Keep.Both)` and enumerates `EnumerateBetween('{', '}', Keep.Left)`
- **THEN** the loop allocates 0 bytes
