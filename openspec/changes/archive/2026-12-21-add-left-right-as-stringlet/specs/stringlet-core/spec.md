## ADDED Requirements

### Requirement: Leftmost and rightmost characters
`Stringlet` SHALL provide `Left(int count)` and `Right(int count)`, returning the view of the first, or last,
`Math.Min(count, Length)` characters of this view over the same source string. A negative `count` SHALL throw
`ArgumentOutOfRangeException` with parameter name `count`. For the null state both SHALL return the null state.

#### Scenario: Shorter than the view
- **WHEN** `"abde"` calls `Left(2)` and `Right(2)`
- **THEN** they return `"ab"` and `"de"`, over the same source string

#### Scenario: Longer than the view
- **WHEN** `"abc"` calls `Left(100)` and `Right(100)`
- **THEN** both return the same view as the input

#### Scenario: Zero
- **WHEN** `"abc"` calls `Left(0)` and `Right(0)`
- **THEN** they return the empty views at the start and at the end of the input, which are not the null state

#### Scenario: Slice of a longer string
- **WHEN** `s` is the slice `"brown"` of `"quick brown fox"` and calls `Left(3)`
- **THEN** the result is `"bro"` with `Start` 6

#### Scenario: Negative count
- **WHEN** `"abc"` calls `Left(-1)`
- **THEN** it throws `ArgumentOutOfRangeException` with parameter name `count`

#### Scenario: Null state
- **WHEN** `default(Stringlet)` calls `Left(5)`
- **THEN** it returns the null state

### Requirement: Stringlet from a string by extension method
There SHALL be extension methods `AsStringlet()`, `AsStringlet(int start)` and `AsStringlet(int start, int length)`
on `string`, returning the same view as `new Stringlet(value)`, `new Stringlet(value, start)` and `new Stringlet(value,
start, length)`, with the same exceptions. They SHALL be in the `Stringlets` namespace and copy nothing.

#### Scenario: Starting a chain from a string
- **WHEN** `"abcd".AsStringlet().Left(2)` is evaluated
- **THEN** it returns `"ab"` over the same string object

#### Scenario: With a range
- **WHEN** `"hello world".AsStringlet(6, 5)` is evaluated
- **THEN** it returns `"world"` with `Start` 6

#### Scenario: Null string
- **WHEN** `((string?)null).AsStringlet()` is evaluated
- **THEN** it returns the null state, and `((string?)null).AsStringlet(0)` throws `ArgumentNullException`

#### Scenario: Out of range
- **WHEN** `"abc".AsStringlet(2, 5)` is evaluated
- **THEN** it throws `ArgumentOutOfRangeException`

### Requirement: Clamped slicing and the extension don't allocate
`Left`, `Right` and `AsStringlet` SHALL allocate nothing on every target.

#### Scenario: Allocation
- **WHEN** they run on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Clamped slicing documentation
`docs/migrating.md` SHALL list `Left`, `Right` and `AsStringlet` in its additions table, and SHALL state that `Left`
and `Right` clamp to the view while `Slice`, `Substring` and ranges throw past the end.

#### Scenario: Documentation examples compile
- **WHEN** the documentation snippet tests compile and run the examples
- **THEN** they compile and print the values their comments state
