# regex-matching Specification

## Purpose

Lets callers find regex matches in a Stringlet, split it by a regex, and test or count matches, getting each match or
piece as a Stringlet over the same source string instead of a copied string.

## Requirements

### Requirement: Match enumeration
`Stringlet` SHALL provide `EnumerateMatches(Regex regex)`, yielding each match, in the order `Regex.Matches` yields
them on the view's text, as a Stringlet over the view's source string.

#### Scenario: Words in a slice
- **WHEN** `EnumerateMatches(new Regex(@"\w+"))` is called on a Stringlet over `"cat sat"` sliced from `"the cat sat on"`
- **THEN** it yields `"cat"` then `"sat"`, each with `OriginalString` equal to `"the cat sat on"`

#### Scenario: Empty matches
- **WHEN** `EnumerateMatches(new Regex("x*"))` is called on a Stringlet over `"ab"`
- **THEN** it yields the same matches as `Regex.Matches("ab")`: three empty matches, at 0, 1 and 2

#### Scenario: Right-to-left
- **WHEN** the regex uses `RegexOptions.RightToLeft`
- **THEN** the matches come in the same order as `Regex.Matches` gives them, last first

### Requirement: The view is the whole input
Matching SHALL treat the view as the entire input: anchors such as `^`, `\A` and `\b`, and lookarounds, SHALL NOT see
characters outside the view.

#### Scenario: Start anchor at the slice start
- **WHEN** `EnumerateMatches(new Regex("^b"))` is called on a Stringlet over `"bc"` sliced from `"abc"`
- **THEN** it yields `"b"`

#### Scenario: Lookbehind does not see before the slice
- **WHEN** `EnumerateMatches(new Regex("(?<=a)b"))` is called on a Stringlet over `"bc"` sliced from `"abc"`
- **THEN** it yields nothing

### Requirement: Enumerable struct
The match enumeration SHALL be a struct implementing `IEnumerable<Stringlet>` that can be stored in fields, used in
LINQ, used in async methods, and enumerated more than once with the same results each time.

#### Scenario: LINQ over matches
- **WHEN** `s.EnumerateMatches(regex).Select(m => m.ToString()).ToList()` is called
- **THEN** it returns the matched texts in order

#### Scenario: Enumerated twice
- **WHEN** the same enumeration is enumerated twice
- **THEN** both passes yield the same matches

### Requirement: No allocation per match on net8.0 and later
On net8.0 and later, enumerating matches with `foreach` SHALL NOT allocate, apart from what the `Regex` itself
allocates once, such as its runner. On earlier targets, it SHALL NOT copy the view's text.

#### Scenario: Allocation-free loop
- **WHEN** a warmed-up `foreach` over `s.EnumerateMatches(regex)` runs on .NET 10
- **THEN** nothing is allocated

### Requirement: Regex split
`Stringlet` SHALL provide `EnumerateSplit(Regex regex)`, `EnumerateSplit(Regex regex, int count)`, `Split(Regex regex)`
and `Split(Regex regex, int count)`. They SHALL yield the text between matches as Stringlets: the same pieces, in the
same order, as `Regex.EnumerateSplits` on the view's text.

#### Scenario: Split on separators
- **WHEN** `Split(new Regex(@"\s*,\s*"))` is called on a Stringlet over `"a , b,c"`
- **THEN** it returns `"a"`, `"b"`, `"c"`

#### Scenario: Count limits the pieces
- **WHEN** `Split(new Regex(","), 2)` is called on a Stringlet over `"a,b,c"`
- **THEN** it returns `"a"` and `"b,c"`

#### Scenario: Captures are not inserted
- **WHEN** `Split(new Regex("(,)"))` is called on a Stringlet over `"a,b"`
- **THEN** it returns `"a"` and `"b"`, without the captured `","`

#### Scenario: Invalid count
- **WHEN** `Split(regex, -1)` is called
- **THEN** it throws `ArgumentOutOfRangeException`, as `Regex.Split` does

### Requirement: IsMatch and Count on every target
The library SHALL provide `IsMatch(this Regex regex, Stringlet input)` and `Count(this Regex regex, Stringlet input)`
extension methods, so `regex.IsMatch(s)` and `regex.Count(s)` compile on every target, with the result of the same call
on `s.ToString()`.

#### Scenario: IsMatch on a slice
- **WHEN** `new Regex("^cat$").IsMatch(s)` is called with a Stringlet over `"cat"` sliced from `"the cat sat"`
- **THEN** it returns true

#### Scenario: Count on a slice
- **WHEN** `new Regex("a").Count(s)` is called with a Stringlet over `"banana"`
- **THEN** it returns 3

### Requirement: Null arguments and null-state views
Every regex member SHALL throw `ArgumentNullException` for a null `Regex`. A null-state Stringlet SHALL
behave as an empty view.

#### Scenario: Null regex
- **WHEN** `s.EnumerateMatches((Regex)null!)` is called
- **THEN** it throws `ArgumentNullException`

#### Scenario: Null-state view
- **WHEN** `default(Stringlet).EnumerateMatches(new Regex("x*"))` is enumerated
- **THEN** it yields one empty match, as `Regex.Matches("")` does
