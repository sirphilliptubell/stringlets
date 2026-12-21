## MODIFIED Requirements

### Requirement: Range between two slices
`Stringlet` SHALL provide `GapTo(Stringlet other)`, returning the view of the shared source string from this view's
end to `other`'s start. It SHALL require `other` to start at or after this view's end. It SHALL have no member named
`Between` that takes one `Stringlet`; `Between` searches for delimiters (capability `delimiter-search`).

#### Scenario: Text between two tokens
- **WHEN** `quick` and `fox` are the slices `"quick"` and `"fox"` of `"The quick brown fox jumps"`
- **THEN** `quick.GapTo(fox)` is `" brown "`

#### Scenario: Adjacent slices
- **WHEN** `other` starts exactly where this view ends
- **THEN** the result is the empty view at that position, not the null state

#### Scenario: Composing for the remaining case
- **WHEN** `quick.Following.Through(fox)` is evaluated on the same slices
- **THEN** it is `" brown fox"`

#### Scenario: One string argument doesn't bind to the slice method
- **WHEN** code calls `text.Between("quick ")` with a single string argument
- **THEN** it doesn't compile, instead of compiling and throwing because the literal is a different string

### Requirement: Range argument errors
`Through`, `Until` and `GapTo` SHALL throw `ArgumentNullException` when `other` is the null state, otherwise
`ArgumentException` when the two views are not over the same string object (including when this view is the null
state), and otherwise `ArgumentOutOfRangeException` when `other` is out of order. Each SHALL use parameter name `other`
and a message naming the problem and pointing to the `Try` form.

#### Scenario: Different source strings
- **WHEN** a slice of one string calls `Through` with a slice of a different string object that has the same text
- **THEN** it throws `ArgumentException` with parameter name `other`

#### Scenario: Wrong order
- **WHEN** `fox.Until(quick)` is called, where `quick` comes before `fox` in their source
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `other`

#### Scenario: Overlap for Between
- **WHEN** `a.GapTo(b)` is called where `b` starts inside `a`
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `other`

#### Scenario: Null-state argument
- **WHEN** any of the three is called with `default(Stringlet)`
- **THEN** it throws `ArgumentNullException` with parameter name `other`

### Requirement: Non-throwing range forms
`Stringlet` SHALL provide `TryThrough`, `TryUntil` and `TryGapTo`, each taking `Stringlet other` and
`out Stringlet result`. Where the throwing form would succeed they SHALL return `true` with its result; otherwise they
SHALL return `false` with `result` the null state, and never throw.

#### Scenario: Lines from different blocks
- **WHEN** two slices of different string objects are passed to `TryThrough`
- **THEN** it returns false and `result` is the null state

#### Scenario: Success
- **WHEN** `quick.TryGapTo(fox, out var middle)` is called on slices of one source
- **THEN** it returns true and `middle` is `" brown "`

#### Scenario: Null state on either side
- **WHEN** this view or `other` is the null state
- **THEN** each `Try` form returns false
