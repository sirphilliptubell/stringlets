# stringlet-builder Specification

## Purpose

Defines StringletBuilder and ValueStringletBuilder: builders that mirror `System.Text.StringBuilder`, take Stringlets
without copying them, produce exactly the text `StringBuilder` would, and are at least as fast as `StringBuilder`.

## Requirements

### Requirement: Mirrored StringBuilder surface
`StringletBuilder` SHALL be a sealed class in namespace `Stringlets` providing every public constructor and instance
member of `System.Text.StringBuilder` as of .NET 11, with the same names, parameter lists and overloads, on every
target including netstandard2.0, except members whose parameter types don't exist on that target. Members returning
`StringBuilder` SHALL return the same `StringletBuilder` instance.

#### Scenario: Swapping the type
- **WHEN** code that builds text with `StringBuilder` (constructors, `Append` of strings, chars, numbers, objects and
  spans, `AppendLine`, `AppendFormat`, `AppendJoin`, `Insert`, `Remove`, `Replace`, indexer, `Length`, `Clear`,
  `ToString`) is changed to declare `StringletBuilder` instead
- **THEN** it compiles against every target and produces the same text

#### Scenario: Newer members on older targets
- **WHEN** code calls `b.AppendJoin(", ", items)`, `b.Append(span)` or `b.GetChunks()` against the netstandard2.0
  build
- **THEN** it compiles and behaves as `StringBuilder` does on .NET 11

### Requirement: Stringlet-specific members
Wherever `StringBuilder` takes a `string`, `StringletBuilder` SHALL also accept a `Stringlet`. It SHALL also provide
`Append(StringletBuilder)`, `ToStringlet()` and `ToStringlet(int startIndex, int length)`, and implement
`IDisposable`.

#### Scenario: Stringlet arguments
- **WHEN** code calls `b.Append(s)`, `b.AppendLine(s)`, `b.Insert(3, s)`, `b.Replace(s1, s2)` and
  `b.AppendJoin(s, values)` with Stringlet arguments
- **THEN** it compiles without converting the Stringlets to strings and chains

### Requirement: Interpolated appends
`StringletBuilder.Append` and `AppendLine`, with and without an `IFormatProvider`, SHALL accept interpolated strings
through a handler, as `StringBuilder` does on .NET 6 and later, on every target where the consumer's compiler supports
interpolated string handlers (C# 10+), including netstandard2.0. On targets with `ISpanFormattable`, formatting a hole
SHALL NOT allocate an intermediate string. A Stringlet hole SHALL be appended like `Append(Stringlet)`.

#### Scenario: Interpolation without intermediate strings
- **WHEN** `b.Append($"{name}: {count,5} at {when:O}")` runs on net8.0 with `name` a Stringlet, `count` an int and
  `when` a DateTime, on a reused builder
- **THEN** the builder's text equals `StringBuilder`'s for the same call and no string is allocated by the append

### Requirement: Exact behavioural fidelity with StringBuilder
For any sequence of operations, `StringletBuilder` SHALL produce the same text, `Length`, indexer results, `Equals`
results and exceptions (type and argument name) as `StringBuilder` on .NET 11 given the same sequence with Stringlet
arguments replaced by their string values.

#### Scenario: Random operation sequences
- **WHEN** a property-based test applies the same random sequences of appends, inserts, removes, replaces, indexer
  writes, `Length` changes and clears to a `StringletBuilder` and a `StringBuilder`, on every target
- **THEN** after every step their text, `Length` and thrown exceptions are identical

#### Scenario: Replace across appended pieces
- **WHEN** `"ab"` and `"cd"` are appended separately and `Replace("bc", "X")` is called
- **THEN** the text is `"aXd"`, as with `StringBuilder`

### Requirement: Capacity contracts
`Capacity`, `MaxCapacity` and `EnsureCapacity` SHALL keep `StringBuilder`'s contracts: `Capacity` is never less than
`Length`, setting it below `Length` throws `ArgumentOutOfRangeException`, and growing past `MaxCapacity` throws
`ArgumentOutOfRangeException`. The value of `Capacity` MAY differ from `StringBuilder`'s.

#### Scenario: Exceeding MaxCapacity
- **WHEN** a builder created with `maxCapacity: 10` is appended 11 characters
- **THEN** it throws `ArgumentOutOfRangeException` as `StringBuilder` does, and its content is unchanged

### Requirement: Zero-copy appends
Appending a `Stringlet`, `string`, or a `ReadOnlyMemory<char>` over a string, whose length is above a documented
threshold SHALL NOT copy its characters or allocate; the builder references the source string until the builder is
cleared, disposed or the text is overwritten. Shorter text, characters and formatted values SHALL be copied. Editing
the builder SHALL never modify a source string.

#### Scenario: Appending a long slice
- **WHEN** a 10,000-character slice of a 1 MB string is appended to a reused builder
- **THEN** no memory is allocated and no characters are copied until `ToString` is called

#### Scenario: Editing referenced text
- **WHEN** a long string `s` is appended and `b[5] = 'X'` and `b.Replace('a', 'b')` are called
- **THEN** the builder's text reflects both edits and `s` is unchanged

### Requirement: ToString performance
`ToString()` SHALL allocate exactly one string, of the exact result length, and nothing else, and `ToStringlet()` only
that string. For the same content, `ToString()` SHALL take no more time than `StringBuilder.ToString()` on the same
target beyond ADR 0002's tolerance.

#### Scenario: Many small appends
- **WHEN** 10,000 short pieces (1–20 characters) are appended and `ToString()` is benchmarked against
  `StringBuilder.ToString()` for the same content on net10.0
- **THEN** the mean time is within ADR 0002's tolerance of `StringBuilder`'s and one string is allocated

#### Scenario: Large slices
- **WHEN** 100 slices of 1,000 characters each are appended and the builder is converted to a string
- **THEN** append plus `ToString()` is faster than the same with `StringBuilder`, and `ToString()` alone is within
  tolerance

### Requirement: Single-source results without allocation
When the builder's whole content is one referenced string in full, `ToString()` SHALL return that string without
allocating. When it is one referenced piece of a string, `ToStringlet()` SHALL return a Stringlet over that source
without allocating.

#### Scenario: Single string
- **WHEN** a builder holds only `Append(s)` of a long string `s` and `ToString()` is called
- **THEN** the result is the same reference as `s`

#### Scenario: Single slice
- **WHEN** a builder holds only `Append(slice)` of a long slice and `ToStringlet()` is called
- **THEN** the result's `OriginalString` is the slice's source and nothing is allocated

### Requirement: Pooled reuse
`StringletBuilder` SHALL take its internal buffers from shared array pools, return them on `Clear()` and `Dispose()`,
and remain usable after either. Buffers returned to a pool SHALL NOT keep references to source strings. After warm-up,
a builder that is cleared and refilled with the same shape of content SHALL NOT allocate except for the strings its
`ToString` calls return. Like `StringBuilder`, an instance is not thread-safe.

#### Scenario: Reuse in a loop
- **WHEN** one builder is filled with mixed appends, converted with `ToString()` and cleared, 1,000 times
- **THEN** after warm-up each iteration allocates only the returned string

#### Scenario: Use after Dispose
- **WHEN** a builder is disposed and then appended to
- **THEN** the append works as on a new builder

### Requirement: Chunk enumeration
`GetChunks()` SHALL enumerate the builder's content in order as `ReadOnlyMemory<char>` pieces whose concatenation is
the builder's text, without allocating, as `StringBuilder.GetChunks()` does. The pieces MAY differ from
`StringBuilder`'s. Memory from a chunk is valid only until the builder is next modified, cleared or disposed.

#### Scenario: Writing chunks to a TextWriter
- **WHEN** each chunk from `GetChunks()` is written to a `StringWriter`
- **THEN** the writer holds the builder's text and the enumeration allocates nothing

### Requirement: ValueStringletBuilder
`ValueStringletBuilder` SHALL be a `ref struct` in namespace `Stringlets` that builds text in a caller-provided
`Span<char>`, grows into pooled arrays returned by `Dispose()`, and copies everything it's given. A builder that fits
in its initial buffer SHALL NOT allocate except for the string its `ToString` returns.

#### Scenario: Stack-only formatting
- **WHEN** `var b = new ValueStringletBuilder(stackalloc char[256]); b.Append(s); b.Append(':'); b.Append(42);` runs
  and `b.ToString()` is called, then `b.Dispose()`
- **THEN** the result equals `StringBuilder`'s for the same appends and only the result string is allocated

#### Scenario: Growing past the initial buffer
- **WHEN** more text is appended than the initial buffer holds
- **THEN** the builder continues in a pooled array, the text is complete, and `Dispose()` returns the array

### Requirement: ValueStringletBuilder surface
`ValueStringletBuilder` SHALL provide the append, insert, remove, replace, indexer, `Length`, `Clear` and `ToString`
members of `StringletBuilder` with the same behaviour, except chunk enumeration and `MaxCapacity`, plus `AsSpan()` and
`TryCopyTo(Span<char>, out int)`.

#### Scenario: Same text as StringBuilder
- **WHEN** the model-based fidelity test runs its operation sequences against `ValueStringletBuilder`
- **THEN** its text, `Length` and exceptions match `StringBuilder`'s after every step

### Requirement: Builder benchmarks and documentation
The benchmark project SHALL compare `StringletBuilder`, `ValueStringletBuilder` and `StringBuilder` on append-then-
`ToString` workloads (many short pieces, large slices, mixed text and numbers, interpolation) and on `ToString` alone,
reporting time and allocations. `docs/builders.md` SHALL document both builders, when each is the better choice, the
zero-copy threshold, and the memory-retention trade-off (referenced sources stay alive until the builder is cleared).
`docs/benchmarks.md` SHALL publish the benchmark results.

#### Scenario: Results published
- **WHEN** a reader opens the builder section of `docs/builders.md`
- **THEN** they find the retention caveat and a link to `docs/benchmarks.md`, which has a table of times and
  allocations for the three builders on the documented workloads

### Requirement: Casing-converting appends and inserts
`StringletBuilder` and `ValueStringletBuilder` SHALL provide `Append(Stringlet, Casing)`, `Append(string?, Casing)`,
`Insert(int, Stringlet, Casing)` and `Insert(int, string?, Casing)`. They SHALL add the value's text converted as
`casing` specifies (see the casing-conversion capability). A null string or null Stringlet appends nothing.
`StringletBuilder`'s overloads SHALL return the same instance.

#### Scenario: Append converts
- **WHEN** `Append(Stringlet over "Hello", Casing.UpperInvariant)` is called on an empty builder
- **THEN** `ToString()` returns "HELLO"

#### Scenario: Insert converts
- **WHEN** a builder holds "ad", and `Insert(1, "BC", Casing.LowerInvariant)` is called
- **THEN** `ToString()` returns "abcd"

#### Scenario: Matches StringBuilder with a pre-converted value
- **WHEN** any sequence of operations includes casing appends and inserts
- **THEN** the builder's text equals a `StringBuilder` given the same sequence with each value converted first by the matching BCL method

### Requirement: Casing is applied at the call
A casing append or insert SHALL convert the text once, at the time of the call. Culture-sensitive values SHALL use
`CultureInfo.CurrentCulture` as it is then. Later changes to `CurrentCulture` SHALL NOT affect the builder's text, and
every builder member (indexer, `Equals`, `CopyTo`, `GetChunks`, `Replace`, `ToString`, `ToStringlet`) SHALL see the
converted text.

#### Scenario: Culture change after append
- **WHEN** `Append("i", Casing.Upper)` is called under tr-TR, then `CurrentCulture` is set to en-US
- **THEN** `ToString()` returns "İ"

#### Scenario: Chunks expose converted text
- **WHEN** a long Stringlet is appended with `Casing.UpperInvariant`, then `GetChunks()` is enumerated
- **THEN** the concatenated chunks equal the uppercased text

### Requirement: Casing append allocation and referencing
`Append(x, Casing.Unchanged)` SHALL behave exactly like `Append(x)`, including zero-copy referencing above the
threshold. With any other casing value, the converted text SHALL be copied into builder-owned storage, and the source
string SHALL NOT be referenced. Once the builder's pooled storage has grown, casing appends SHALL NOT allocate.

#### Scenario: Unchanged keeps zero-copy
- **WHEN** a 1000-char Stringlet is appended with `Casing.Unchanged`
- **THEN** no characters are copied and nothing is allocated, as with `Append(Stringlet)`

#### Scenario: Reused builder does not allocate
- **WHEN** a builder that was cleared after an earlier run repeats the same sequence of casing appends
- **THEN** the appends allocate nothing

### Requirement: Casing overload resolution
The casing overloads SHALL NOT change which overload existing calls bind to. A call with an `int` argument, including
the literal `0`, SHALL keep binding to the existing `(…, int)` overloads where one exists.

#### Scenario: Insert with an int count
- **WHEN** `Insert(0, "ab", 0)` is compiled
- **THEN** it binds to `Insert(int, string?, int count)`, not to the casing overload

### Requirement: Searching a builder
`StringletBuilder` and `ValueStringletBuilder` SHALL provide `Contains`, `IndexOf`, `LastIndexOf`, `StartsWith` and
`EndsWith`, each taking a `Stringlet` or a `char` value and optionally a `StringComparison`; `IndexOf` and
`LastIndexOf` SHALL also take an optional `startIndex`. Each SHALL return what the same `string` member returns, on
.NET 11, for the builder's current text with the same arguments and comparison.

#### Scenario: Checking what was built
- **WHEN** a builder holds `"Content-Type: text/html"` and calls `Contains("text/")` and `IndexOf(':')`
- **THEN** they return true and 12

#### Scenario: Match across appended pieces
- **WHEN** a `StringletBuilder` appends `"ab"` and then `"cd"` as separate references and calls `IndexOf("bc")`
- **THEN** it returns 1

#### Scenario: Searching backward from an index
- **WHEN** a builder holding `"a.b.c"` calls `LastIndexOf('.', 2)`
- **THEN** it returns 1

### Requirement: Builder search defaults to ordinal
When no `StringComparison` is given, the builder search members SHALL compare ordinally, unlike `string.IndexOf(string)`
and `string.StartsWith(string)`, which are culture-sensitive.

#### Scenario: No culture matching
- **WHEN** a builder holding `"strasse"` calls `StartsWith("straße")` with no comparison
- **THEN** it returns false, on every target and culture

### Requirement: Ignore-case builder search
With `StringComparison.OrdinalIgnoreCase`, the builder search members SHALL match where the same `string` member with
that comparison matches.

#### Scenario: Header check in any case
- **WHEN** a builder holding `"Content-Type: TEXT/HTML; Charset=utf-8"` calls `Contains("charset=",
  StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns true

### Requirement: Comparing a builder ignoring case
Both builders SHALL provide `Equals(Stringlet value, StringComparison comparisonType)`, returning whether the
builder's text equals `value` under the comparison. `Equals(ReadOnlySpan<char>)` SHALL stay ordinal, as on
`StringBuilder`.

#### Scenario: Equal ignoring case
- **WHEN** a builder holding `"GET"` calls `Equals("get", StringComparison.OrdinalIgnoreCase)`
- **THEN** it returns true, and `Equals("get", StringComparison.Ordinal)` returns false

### Requirement: Replacing ignoring case
Both builders SHALL provide `Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType)` and
`Replace(Stringlet oldValue, Stringlet newValue, int startIndex, int count, StringComparison comparisonType)`,
replacing every non-overlapping match left to right. The resulting text SHALL equal `string.Replace(oldValue,
newValue, comparisonType)` on the text in range, on .NET 11. A null-state or empty `newValue` SHALL remove the matches.

#### Scenario: Removing a token in any case
- **WHEN** a builder holding `"a X-Debug b x-debug c"` calls `Replace("x-debug ", "", StringComparison.OrdinalIgnoreCase)`
- **THEN** its text is `"a b c"`

#### Scenario: Within a range
- **WHEN** a builder holding `"AaAa"` calls `Replace("a", "-", 2, 2, StringComparison.OrdinalIgnoreCase)`
- **THEN** its text is `"Aa--"`

#### Scenario: Unmatched text keeps its references
- **WHEN** a `StringletBuilder` built from references to two long strings replaces a short match in the first
- **THEN** the second string's text is still referenced, not copied, as for the ordinal `Replace`

### Requirement: Builder search arguments
The new members SHALL throw `ArgumentNullException` for a null-state search value or `oldValue`, `ArgumentException`
with parameter name `comparisonType` for a comparison other than `Ordinal` or `OrdinalIgnoreCase` or an undefined
value, `ArgumentException` for an empty `oldValue` as `StringBuilder.Replace` does, and `ArgumentOutOfRangeException`
for a `startIndex` or range outside the text.

#### Scenario: Culture comparison rejected
- **WHEN** a builder calls `IndexOf("x", StringComparison.CurrentCulture)`
- **THEN** it throws `ArgumentException` with parameter name `comparisonType`

#### Scenario: Empty old value
- **WHEN** a builder calls `Replace("", "x", StringComparison.OrdinalIgnoreCase)`
- **THEN** it throws `ArgumentException`

### Requirement: Comparing with the null state
`Equals(Stringlet value, StringComparison comparisonType)` SHALL return false for a null-state `value`, as
`string.Equals` does for null, rather than throw.

#### Scenario: Null-state value
- **WHEN** a builder holding `""` calls `Equals(default(Stringlet), StringComparison.Ordinal)`
- **THEN** it returns false

### Requirement: Empty search value
An empty search value SHALL give the result the same `string` member gives for an empty value on .NET 11, on every
target, including .NET Framework, whose `LastIndexOf("")` differs.

#### Scenario: Empty search value
- **WHEN** a builder holding `"abc"` calls `IndexOf("")` and `Contains("")`
- **THEN** they return 0 and true

### Requirement: Builder search doesn't build the text
The builder search and comparison members SHALL not allocate the builder's text as a string; on .NET 8 or later they
SHALL allocate nothing on the managed heap, for both comparisons. On netstandard2.0, `OrdinalIgnoreCase` SHALL allocate
nothing on ASCII text. Ignore-case `Replace` SHALL allocate only what the ordinal `Replace` allocates for the same edit.

#### Scenario: Allocation
- **WHEN** each search member runs on a `StringletBuilder` of several referenced pieces on .NET 8 or later
- **THEN** no bytes are allocated

### Requirement: Builder search fidelity
For random sequences of appends and edits, every new member SHALL return what the same call on `ToString()` returns
(for `Replace`, leave the same text), with matches placed across segment boundaries, and the model-based fidelity test
SHALL include the new operations.

#### Scenario: Differential test
- **WHEN** random builders, values (including matches spanning pieces and non-ASCII letters) and both comparisons are
  checked against the `string` members of `ToString()`
- **THEN** every result matches, on every test target and the netstandard2.0 build

### Requirement: Builder search documentation
`docs/builders.md` SHALL document the search, comparison and ignore-case `Replace` members, state that they default to
ordinal, and show removing text with `Replace(value, "")`. `docs/migrating.md` SHALL list them in its additions table.

#### Scenario: Documentation examples compile
- **WHEN** the documentation snippet tests compile and run the examples
- **THEN** they compile and print the values their comments state
