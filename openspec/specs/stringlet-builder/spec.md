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
