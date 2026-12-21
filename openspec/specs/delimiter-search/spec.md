# delimiter-search Specification

## Purpose

Lets code take the text between two delimiters in a Stringlet, once or for every occurrence, as zero-copy views
without index arithmetic.

## Requirements

### Requirement: Text between two delimiters
`Stringlet` SHALL provide `Between(left, right)` with `(char, char)`, `(Stringlet, Stringlet)` and `(Stringlet,
Stringlet, StringComparison)` overloads. It SHALL find the first occurrence of `left`, then the first occurrence of
`right` starting where that `left` ends, and return the view between them, over the same source string.

#### Scenario: Words between two markers
- **WHEN** `"The quick brown fox jumped"` calls `Between("quick ", "ed")`
- **THEN** it returns `"brown fox jump"`

#### Scenario: Characters as delimiters
- **WHEN** `"a[b]c"` calls `Between('[', ']')`
- **THEN** it returns `"b"`

#### Scenario: The same delimiter on both sides
- **WHEN** `"xax"` calls `Between("x", "x")`
- **THEN** it returns `"a"`, because `right` is searched only after `left` ends

#### Scenario: Nested delimiters are not balanced
- **WHEN** `"[a[b]c]"` calls `Between('[', ']')`
- **THEN** it returns `"a[b"`

#### Scenario: Adjacent delimiters
- **WHEN** `"()"` calls `Between('(', ')')`
- **THEN** it returns the empty view between them, which is not the null state

### Requirement: Missing delimiter
When `left` doesn't occur, or `right` doesn't occur after it, `Between` SHALL return the empty view at the end of this
view, which is not the null state unless this view is.

#### Scenario: Left delimiter missing
- **WHEN** `"no markers here"` calls `Between("[", "]")`
- **THEN** it returns an empty view at the end of the input

#### Scenario: Right delimiter missing
- **WHEN** `"[open"` calls `Between('[', ']')`
- **THEN** it returns an empty view at the end of the input

#### Scenario: Right delimiter only before the left one
- **WHEN** `"]x["` calls `Between('[', ']')`
- **THEN** it returns an empty view at the end of the input

### Requirement: Non-throwing form
`Stringlet` SHALL provide `TryBetween(left, right, out Stringlet result)` with the same three overload shapes. It SHALL
return true when both delimiters are found and false otherwise, and `result` SHALL always be exactly what `Between`
returns for the same arguments. It SHALL throw only for the argument errors `Between` throws for.

#### Scenario: Found
- **WHEN** `"key=\"value\""` calls `TryBetween('"', '"', out var value)`
- **THEN** it returns true and `value` is `"value"`

#### Scenario: Not found
- **WHEN** `"key=value"` calls `TryBetween('"', '"', out var value)`
- **THEN** it returns false and `value` is the empty view at the end of the input

#### Scenario: Empty match is still found
- **WHEN** `"()"` calls `TryBetween('(', ')', out var inner)`
- **THEN** it returns true and `inner` is empty

### Requirement: Empty delimiters in single searches
An empty `Stringlet` `left` SHALL match at the start of this view, and an empty `right` SHALL match immediately after
`left`, so `Between("", right)` equals the text before the first `right` and `Between(left, "")` is the empty view
right after the first `left`.

#### Scenario: Empty left
- **WHEN** `"key=value"` calls `TryBetween("", "=", out var key)`
- **THEN** it returns true and `key` is `"key"`

#### Scenario: Empty right
- **WHEN** `"key=value"` calls `TryBetween("=", "", out var rest)`
- **THEN** it returns true and `rest` is the empty view at index 4

### Requirement: Ignore-case delimiters
With `StringComparison.OrdinalIgnoreCase`, both delimiters SHALL be found where `IndexOf(delimiter,
StringComparison.OrdinalIgnoreCase)` finds them, and the result SHALL exclude the matched characters.

#### Scenario: Tags in any case
- **WHEN** `"<B>bold</b>"` calls `Between("<b>", "</b>", StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns `"bold"`

### Requirement: Every text between delimiters
`Stringlet` SHALL provide `EnumerateBetween(left, right)` with the same three overload shapes, yielding every match
left to right: after each match the search for the next `left` SHALL resume where that match's `right` ends. A `left`
with no `right` after it SHALL end the sequence. The first element SHALL equal `TryBetween`'s result when it returns
true, and the sequence SHALL be empty when it returns false.

#### Scenario: Several matches
- **WHEN** `"<a><b><c>"` calls `EnumerateBetween('<', '>')`
- **THEN** it yields `"a"`, `"b"` and `"c"`

#### Scenario: Unclosed last delimiter
- **WHEN** `"[a] [b"` calls `EnumerateBetween('[', ']')`
- **THEN** it yields only `"a"`

#### Scenario: Text between matches is skipped
- **WHEN** `"x(1)y(2)z"` calls `EnumerateBetween('(', ')')`
- **THEN** it yields `"1"` and `"2"`

### Requirement: Enumerable shape
`EnumerateBetween` SHALL return a struct with a `GetEnumerator()` method that `foreach` uses without allocating, and
the struct SHALL implement `IEnumerable<Stringlet>` so LINQ and collection initializers work.

#### Scenario: LINQ
- **WHEN** `"<a><b>".EnumerateBetween('<', '>').Select(s => s.ToString()).ToList()` is evaluated
- **THEN** it is the list `["a", "b"]`

### Requirement: Delimiter search arguments
A null-state `Stringlet` `left` or `right` SHALL throw `ArgumentNullException` with parameter name `left` or `right`.
A comparison other than `Ordinal` or `OrdinalIgnoreCase`, or an undefined value, SHALL throw `ArgumentException` with
parameter name `comparisonType`. `EnumerateBetween` SHALL throw `ArgumentException` for an empty `left` or `right`,
when called. The null-state source SHALL be searched as empty, and every view returned for it SHALL be the null state.

#### Scenario: Null-state delimiter
- **WHEN** `"a(b)"` calls `Between(default(Stringlet), ")")`
- **THEN** it throws `ArgumentNullException` with parameter name `left`

#### Scenario: Culture comparison rejected
- **WHEN** `"a(b)"` calls `TryBetween("(", ")", StringComparison.CurrentCulture, out _)`
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

#### Scenario: Empty delimiter in the enumerator
- **WHEN** `"abc"` calls `EnumerateBetween("", "c")`
- **THEN** it throws `ArgumentException` with parameter name `left` at the call, not when enumerated

#### Scenario: Null-state source
- **WHEN** `default(Stringlet)` calls `Between('(', ')')`
- **THEN** it returns the null state

### Requirement: Consistency with IndexOf
For every input, both comparisons and non-empty delimiters, `Between` and `TryBetween` SHALL return the view computed
from `IndexOf(left)` and then `IndexOf(right)` on the remainder, and `EnumerateBetween` the views from repeating that
search, on every target.

#### Scenario: Property against IndexOf
- **WHEN** random views, including slices of longer strings and non-ASCII text, are searched with random delimiters
- **THEN** every result has the source string, start and length computed from `IndexOf` and `Slice`

### Requirement: Delimiter search doesn't allocate
`Between`, `TryBetween` and enumerating `EnumerateBetween` with `foreach` SHALL allocate nothing for ordinal
comparisons on every target, and for `OrdinalIgnoreCase` wherever `IndexOf` with that comparison doesn't allocate.

#### Scenario: Allocation
- **WHEN** each method runs with ordinal and ignore-case delimiters on ASCII text on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Delimiter search documentation
`docs/migrating.md` SHALL list `Between`, `TryBetween` and `EnumerateBetween` in its additions table and show them in
a compiled example, stating what a missing delimiter returns and that nested delimiters are not balanced.

#### Scenario: Documentation examples compile
- **WHEN** the documentation snippet tests compile and run the examples
- **THEN** they compile and print the values their comments state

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
