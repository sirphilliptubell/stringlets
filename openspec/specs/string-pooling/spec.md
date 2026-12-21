# string-pooling Specification

## Purpose

Lets callers turn Stringlets, strings and character spans into strings while keeping one shared string per distinct
character sequence, so that text which is kept, such as repeated tokens from a parser, does not hold many copies of
the same characters.

## Requirements

### Requirement: Get or add a pooled string
The library SHALL provide a `StringletPool` class with `GetOrAdd` overloads taking a `Stringlet`, a `string` and a
`ReadOnlySpan<char>`. Each SHALL return a string equal to the given characters under the pool's comparison. If the pool
already holds a string equal to them, it SHALL return that same instance; otherwise it SHALL add one and return it.

#### Scenario: Repeated slices share one string
- **WHEN** `GetOrAdd` is called with two Stringlets over `"cat"` sliced from different source strings
- **THEN** both calls return the same string instance, equal to `"cat"`

#### Scenario: Different text gets different strings
- **WHEN** `GetOrAdd` is called with Stringlets over `"cat"` and then `"cab"`
- **THEN** the results are `"cat"` and `"cab"`, and `Count` is 2

#### Scenario: Span and string overloads share the pool
- **WHEN** `GetOrAdd` is called with a `ReadOnlySpan<char>` over `"cat"`, after `GetOrAdd(Stringlet)` added `"cat"`
- **THEN** it returns the instance the first call returned

#### Scenario: Calls with a string literal compile
- **WHEN** `pool.GetOrAdd("cat")` is compiled
- **THEN** it compiles without ambiguity and binds to the `string` overload

### Requirement: Whole strings are stored without copying
When `GetOrAdd` adds a value given as a `string`, or as a Stringlet that covers its whole string, the pool SHALL store
and return that string instance. When the value is a slice or a span, the pool SHALL store a new string holding only
those characters and SHALL NOT keep a reference to the slice's source string.

#### Scenario: Whole string added as-is
- **WHEN** `GetOrAdd(s)` is called on an empty pool with a string `s`
- **THEN** it returns `s` itself

#### Scenario: Slice does not retain its source
- **WHEN** `GetOrAdd` adds a Stringlet over 3 characters of a 1 MB string
- **THEN** the returned string has length 3 and is not the 1 MB string

### Requirement: Lookup without adding
`StringletPool` SHALL provide `TryGetValue(Stringlet value, out string actualValue)`. It SHALL return true and the
pooled instance when the pool holds an equal string, and otherwise return false without adding anything.

#### Scenario: Missing value
- **WHEN** `TryGetValue` is called with a Stringlet over `"dog"` on a pool holding only `"cat"`
- **THEN** it returns false and `Count` stays 1

#### Scenario: Present value
- **WHEN** `TryGetValue` is called with a Stringlet over `"cat"` on a pool where `GetOrAdd` added `"cat"`
- **THEN** it returns true and the instance `GetOrAdd` returned

### Requirement: Comparison
`StringletPool` SHALL compare ordinally by default, and SHALL accept `StringComparison.Ordinal` or
`StringComparison.OrdinalIgnoreCase` in its constructor. The constructor SHALL throw `ArgumentException` for any other
value. Under `OrdinalIgnoreCase`, values that are equal ignoring case SHALL get the first spelling added. Equality
SHALL match `string.Equals` with the same comparison on every runtime.

#### Scenario: Ignore case keeps the first spelling
- **WHEN** a pool created with `OrdinalIgnoreCase` gets `"Content-Type"` and then `"content-type"`
- **THEN** both calls return the `"Content-Type"` instance

#### Scenario: Ordinal distinguishes case
- **WHEN** a default pool gets `"Cat"` and then `"cat"`
- **THEN** it returns two different strings, and `Count` is 2

#### Scenario: Culture comparison rejected
- **WHEN** a pool is created with `StringComparison.CurrentCulture`
- **THEN** the constructor throws `ArgumentException`

### Requirement: Empty and null-state values
`GetOrAdd` SHALL return `string.Empty` for an empty value, for the null-state Stringlet and for a null string, without
adding anything to the pool. `TryGetValue` SHALL return true with `string.Empty` for those values.

#### Scenario: Null state
- **WHEN** `GetOrAdd(default(Stringlet))` is called
- **THEN** it returns `string.Empty` and `Count` stays 0

### Requirement: Count and Clear
`StringletPool` SHALL provide `Count`, the number of distinct strings it holds, and `Clear()`, which removes them all.
After `Clear()`, `GetOrAdd` SHALL add values again.

#### Scenario: Clear empties the pool
- **WHEN** a pool holds 3 strings and `Clear()` is called
- **THEN** `Count` is 0, and `TryGetValue` finds none of them

### Requirement: Results match a set of strings
For any sequence of `GetOrAdd` calls, the returned strings SHALL be the same instances that a `HashSet<string>` with
the matching comparer would hold if each value were looked up and added when missing. This SHALL hold for any
characters, including surrogates and non-ASCII letters under `OrdinalIgnoreCase`, and as the pool grows past its
initial capacity.

#### Scenario: Random tokens
- **WHEN** a pool and a `HashSet<string>` are fed the same random sequence of slices
- **THEN** every result is the same instance the set holds for that text, and `Count` equals the set's count

### Requirement: Pool lookups without allocation
On every target, `GetOrAdd` and `TryGetValue` SHALL NOT allocate when the pool already holds the value.

#### Scenario: Hit on a slice
- **WHEN** `GetOrAdd` is called with a slice whose text the pool already holds
- **THEN** no managed memory is allocated

### Requirement: Threading and growth are documented
`StringletPool` SHALL have no size limit and makes no thread-safety guarantee. Its documentation SHALL say that it is not thread-safe, and that it grows with every distinct value, so a pool fed
untrusted input should be bounded or cleared by the caller.

#### Scenario: Documentation states the limits
- **WHEN** a reader views `StringletPool`'s XML documentation
- **THEN** it states that the pool is not thread-safe and has no size limit

### Requirement: Pool benchmarks and documentation
The repository SHALL include benchmarks of `GetOrAdd` against `ToString()` and against a `HashSet<string>` alternate
lookup. `docs/collections.md` SHALL explain the pool, show an example, and say when to use it: pooling is slower than
allocating, and pays off when the strings are kept. It SHALL point to a thread-safe, bounded pool for cases this one
does not cover. `docs/benchmarks.md` SHALL publish the benchmark results.

#### Scenario: Results published
- **WHEN** a reader opens the pooling section of `docs/collections.md`
- **THEN** they find an example, the trade-off against `ToString()`, and a link to the table of benchmark results in
  `docs/benchmarks.md`
