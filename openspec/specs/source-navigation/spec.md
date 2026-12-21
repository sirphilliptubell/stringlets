# source-navigation Specification

## Purpose

Lets code reach the text around a Stringlet in its source string, and the range between two slices of the same source,
as zero-copy views, without `OriginalString` and `Start` arithmetic.

## Requirements

### Requirement: Text preceding and following a view
`Stringlet` SHALL provide the properties `Preceding` and `Following`. `Preceding` SHALL be the view of the source
string from its start to this view's start, and `Following` the view from this view's end to the end of the source
string. For the null state both SHALL be the null state.

#### Scenario: Around a word
- **WHEN** `quick` is the slice `"quick"` of `"The quick brown"`
- **THEN** `quick.Preceding` is `"The "` and `quick.Following` is `" brown"`, both over the same source string

#### Scenario: At the edges
- **WHEN** a view starts at the start of its source string, or ends at its end
- **THEN** `Preceding`, or `Following`, is the empty view at that position over the same source string, not the null
  state

#### Scenario: Whole string and null state
- **WHEN** a view covers its whole source string, and when the view is `default(Stringlet)`
- **THEN** both properties are empty views of the source in the first case, and the null state in the second

#### Scenario: Copies lose the surrounding text
- **WHEN** a slice is copied with `Detach()`
- **THEN** the copy's `Preceding` and `Following` are empty, because the copy is its own source string

### Requirement: Range from one slice through another
`Stringlet` SHALL provide `Through(Stringlet other)`, returning the view of the shared source string from this view's
start to `other`'s end. It SHALL require `other` to end at or after this view's start.

#### Scenario: Joining tokens
- **WHEN** `quick` and `fox` are the slices `"quick"` and `"fox"` of `"The quick brown fox jumps"`
- **THEN** `quick.Through(fox)` is `"quick brown fox"`

#### Scenario: Same slice
- **WHEN** a view calls `Through` with itself
- **THEN** the result is the same view

### Requirement: Range from one slice until another
`Stringlet` SHALL provide `Until(Stringlet other)`, returning the view of the shared source string from this view's
start to `other`'s start. It SHALL require `other` to start at or after this view's start.

#### Scenario: Up to the next token
- **WHEN** `quick` and `fox` are the slices `"quick"` and `"fox"` of `"The quick brown fox jumps"`
- **THEN** `quick.Until(fox)` is `"quick brown "`

#### Scenario: Same start
- **WHEN** `other` starts where this view starts
- **THEN** the result is the empty view at that position

### Requirement: Range between two slices
`Stringlet` SHALL provide `Between(Stringlet other)`, returning the view of the shared source string from this view's
end to `other`'s start. It SHALL require `other` to start at or after this view's end.

#### Scenario: Text between two tokens
- **WHEN** `quick` and `fox` are the slices `"quick"` and `"fox"` of `"The quick brown fox jumps"`
- **THEN** `quick.Between(fox)` is `" brown "`

#### Scenario: Adjacent slices
- **WHEN** `other` starts exactly where this view ends
- **THEN** the result is the empty view at that position, not the null state

#### Scenario: Composing for the remaining case
- **WHEN** `quick.Following.Through(fox)` is evaluated on the same slices
- **THEN** it is `" brown fox"`

### Requirement: Range argument errors
`Through`, `Until` and `Between` SHALL throw `ArgumentNullException` when `other` is the null state, otherwise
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
- **WHEN** `a.Between(b)` is called where `b` starts inside `a`
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `other`

#### Scenario: Null-state argument
- **WHEN** any of the three is called with `default(Stringlet)`
- **THEN** it throws `ArgumentNullException` with parameter name `other`

### Requirement: Non-throwing range forms
`Stringlet` SHALL provide `TryThrough`, `TryUntil` and `TryBetween`, each taking `Stringlet other` and
`out Stringlet result`. Where the throwing form would succeed they SHALL return `true` with its result; otherwise they
SHALL return `false` with `result` the null state, and never throw.

#### Scenario: Lines from different blocks
- **WHEN** two slices of different string objects are passed to `TryThrough`
- **THEN** it returns false and `result` is the null state

#### Scenario: Success
- **WHEN** `quick.TryBetween(fox, out var middle)` is called on slices of one source
- **THEN** it returns true and `middle` is `" brown "`

#### Scenario: Null state on either side
- **WHEN** this view or `other` is the null state
- **THEN** each `Try` form returns false

### Requirement: Same-source check
`Stringlet` SHALL provide `SharesSourceWith(Stringlet other)`, returning true when both views are over the same string
object, compared by reference, and false otherwise, including when either view is the null state.

#### Scenario: Slices of one string
- **WHEN** two slices of the same string object are compared
- **THEN** it returns true

#### Scenario: Equal text in different strings
- **WHEN** two views have the same text but different string objects
- **THEN** it returns false

#### Scenario: Null state
- **WHEN** both views are `default(Stringlet)`
- **THEN** it returns false

### Requirement: Navigation doesn't allocate
`Preceding`, `Following`, `SharesSourceWith`, the range methods and their `Try` forms SHALL allocate nothing when they
succeed, on every target.

#### Scenario: Allocation
- **WHEN** they run on slices of one source on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Navigation documentation
`docs/migrating.md` SHALL list the new members in its additions table and SHALL explain that they depend on where a Stringlet
came from, not only on its text: equal Stringlets can give different results, and copies made by `Detach()`,
`StringletPool` or `StringletDictionary` have no surrounding text.

#### Scenario: Documentation examples compile
- **WHEN** the examples for these members in `docs/migrating.md` are compiled and run by the documentation snippet tests
- **THEN** they compile and print the values their comments state
