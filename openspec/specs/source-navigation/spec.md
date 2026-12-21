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

### Requirement: Line index of a view
`Stringlet` SHALL provide `GetLineIndex()`, returning the number of line breaks in the source string before this view's
start. A line break SHALL be `\r\n`, a `\r` not followed by `\n`, or a `\n` not preceded by `\r`; `\r\n` SHALL count
once. The result SHALL depend only on the source string and this view's start.

#### Scenario: One line per slice
- **WHEN** `a`, `b` and `c` are the slices `"a"`, `"b"` and `"c"` of `"a\nb\nc"`
- **THEN** their `GetLineIndex()` results are 0, 1 and 2

#### Scenario: Windows line endings count once
- **WHEN** `c` is the slice `"c"` of `"a\r\nb\r\nc"`
- **THEN** `c.GetLineIndex()` is 2

#### Scenario: Carriage returns alone
- **WHEN** `c` is the slice `"c"` of `"a\rb\rc"`
- **THEN** `c.GetLineIndex()` is 2

#### Scenario: Blank lines
- **WHEN** `x` is the slice `"x"` of `"\n\n\nx"`
- **THEN** `x.GetLineIndex()` is 3

#### Scenario: Start between \r and \n
- **WHEN** a view of `"a\r\nb"` starts at index 2, between the `\r` and the `\n`
- **THEN** `GetLineIndex()` is 0, because the `\r\n` break ends after the `\n`

### Requirement: Line and column of a view
`Stringlet` SHALL provide `GetLinePosition()`, returning `(int LineIndex, int ColumnIndex)`. `LineIndex` SHALL equal
`GetLineIndex()`, and `ColumnIndex` SHALL be the number of UTF-16 characters from the end of the last line break
before this view's start (or from the start of the source string) to this view's start.

#### Scenario: Line and column of a token
- **WHEN** `token` is the slice `"bad"` of `"ok\nthis is bad"`
- **THEN** `token.GetLinePosition()` is `(1, 8)`

#### Scenario: Start of a line
- **WHEN** a view starts right after a line break, or at index 0
- **THEN** its `ColumnIndex` is 0

#### Scenario: Start between \r and \n
- **WHEN** a view of `"a\r\nb"` starts at index 2
- **THEN** `GetLinePosition()` is `(0, 2)`

### Requirement: Line position of views without surrounding text
For the null state, `GetLineIndex()` SHALL return 0 and `GetLinePosition()` SHALL return `(0, 0)`. A view whose source
string is its own text, such as a copy made by `Detach()`, `StringletPool` or `StringletDictionary`, SHALL report line
0 and column 0, because it has no text before it.

#### Scenario: Null state
- **WHEN** `default(Stringlet)` calls `GetLinePosition()`
- **THEN** it returns `(0, 0)` and doesn't throw

#### Scenario: Detached copy
- **WHEN** a slice on line 3 of a longer string is copied with `Detach()`
- **THEN** the copy's `GetLineIndex()` is 0

### Requirement: Line position doesn't allocate
`GetLineIndex()` and `GetLinePosition()` SHALL allocate nothing on every target, and SHALL read only the source text
before the view's start.

#### Scenario: Allocation
- **WHEN** both methods run on a slice of a multi-line string on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Line position documentation
`docs/migrating.md` SHALL list `GetLineIndex()` and `GetLinePosition()` in its additions table and show them in a
compiled example that adds 1 for one-based display, and SHALL state that each call scans the text before the view,
and that lines from `Stringlet.ReadLines` are numbered within their block, not the file.

#### Scenario: Documentation examples compile
- **WHEN** the documentation snippet tests compile and run the examples
- **THEN** they compile and print the values their comments state
