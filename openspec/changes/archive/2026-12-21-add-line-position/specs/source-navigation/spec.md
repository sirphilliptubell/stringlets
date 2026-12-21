## ADDED Requirements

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
