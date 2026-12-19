# Tasks

## 1. Storage core

- [x] 1.1 Add internal `Segment` (`object Source, int Start, int Length`) and the `StringletBuilder` skeleton: constructors mirroring `StringBuilder` (capacity, maxCapacity, string/Stringlet value with optional range and capacity), `Length` getter, pooled segment array and char chunks (16–8,000-char chunk sizing, no copying on growth), `CopyThreshold` constant (32), `Clear`, `Dispose`, lazy re-rent after Dispose; verify with unit tests that appends below/above the threshold produce chunk/string segments, consecutive short appends extend one segment, and Clear/Dispose return buffers (segment arrays cleared) and leave the builder usable
- [x] 1.2 Implement `ToString()`, `ToString(start, length)`, `ToStringlet()` and `ToStringlet(start, length)`: `string.Create` on net6+, `new string('\0', n)` filled through `MemoryMarshal.AsMemory` on netstandard2.0, single-segment shortcuts (return the source string / a Stringlet over it); verify with tests including the same-reference shortcut, empty builders, ranges spanning segments, and argument exceptions matching `StringBuilder`
- [x] 1.3 Implement `Capacity` (get/set), `MaxCapacity`, `EnsureCapacity` with `StringBuilder`'s contracts, and `MaxCapacity` enforcement on every growing operation; verify with tests for `Capacity >= Length`, setting below `Length` throws, and exceeding `MaxCapacity` throws `ArgumentOutOfRangeException` with `StringBuilder`'s parameter names

## 2. Appends

- [x] 2.1 Implement text appends: `Append(string)`, `Append(Stringlet)`, `Append(string/Stringlet, start, count)`, `Append(char[])`, `Append(char[], start, count)` (not `Append(char*, int)`: see design §4), `Append(ReadOnlySpan<char>)`, `Append(ReadOnlyMemory<char>)` (zero-copy when it wraps a string, via `MemoryMarshal.TryGetString`), `Append(StringBuilder)`, `Append(StringBuilder, start, count)`, `Append(StringletBuilder)`, `Append(char)`, `Append(char, repeatCount)`, `AppendLine()` and `AppendLine(string/Stringlet)`; verify with tests comparing against `StringBuilder` and an allocation test that appending a long slice to a reused builder allocates nothing
- [x] 2.2 Implement value appends: `bool`, `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `decimal`, `object?` (Stringlet boxed in an object appended as text), `TryFormat` into the chunk on net6+ and `ToString` + copy on netstandard2.0; verify with tests against `StringBuilder` across cultures and an allocation test (net8+) that numeric appends on a reused builder allocate nothing
- [x] 2.3 Implement `AppendFormat` (all `StringBuilder` overloads, including `CompositeFormat` on net8+ and the `ReadOnlySpan<object?>` params overloads on net9+) and `AppendJoin` (string/char/Stringlet separator × `object?[]`, `string?[]`, `IEnumerable<T>`, `ReadOnlySpan<…>` overloads as available); verify with tests against `StringBuilder`, including format errors throwing the same `FormatException`
- [x] 2.4 Add the `InterpolatedStringHandlerAttribute`/`InterpolatedStringHandlerArgumentAttribute` polyfill for targets without them, and `StringletBuilder.AppendInterpolatedStringHandler` with `Append`/`AppendLine` overloads (with and without `IFormatProvider`); Stringlet holes route to `Append(Stringlet)`; verify with tests on every target that interpolated appends match `StringBuilder`'s text, and an allocation test (net8+) that `b.Append($"{name}: {count,5} at {when:O}")` on a reused builder allocates nothing

## 3. Editing and inspection

- [x] 3.1 Implement the indexer (get with last-segment cache; set copying into a chunk, or copying a window of a string segment) and the `Length` setter (truncate, or extend with `'\0'`); verify with tests against `StringBuilder` and a test that the source string of a referenced segment is unchanged after writes
- [x] 3.2 Implement `Insert` (all `StringBuilder` overloads plus Stringlet) and `Remove`; verify with tests against `StringBuilder` for insertion/removal at segment boundaries, inside string and chunk segments, and at both ends
- [x] 3.3 Implement `Replace(char, char)` and `Replace(char, char, start, count)` (in-place in chunks; string segments copy the matched part) and `Replace(string/Stringlet/ReadOnlySpan<char> old, … new)` with ranges, searching a flattened copy of the range and keeping unchanged runs as references; verify with tests including a match spanning two appended pieces (`"ab"` + `"cd"`, `Replace("bc", "X")` → `"aXd"`), empty/null new values and `StringBuilder`'s exceptions for empty old values
- [x] 3.4 Implement `CopyTo(int, Span<char>, int)`, `CopyTo(int, char[], int, int)`, `Equals(StringletBuilder?)`, `Equals(ReadOnlySpan<char>)` and `GetChunks()` (struct enumerator of `ReadOnlyMemory<char>`); verify with tests against `StringBuilder` and an allocation test that enumerating chunks into a `StringWriter` allocates nothing

## 4. ValueStringletBuilder

- [x] 4.1 Implement the `ref struct ValueStringletBuilder`: constructor from `Span<char>` (and from initial capacity), pooled growth by doubling, `Dispose`, `Length`, indexer, `Clear`, `AsSpan`, `TryCopyTo`, `ToString`, and the append/insert/remove/replace members of `StringletBuilder` (text, values, `AppendFormat`, `AppendJoin`, its own interpolated-string handler); verify with tests against `StringBuilder` and an allocation test that a builder fitting its stack buffer allocates only the result string

## 5. Surface, fidelity and compile checks

- [x] 5.1 Add a reflection surface test (net10+/net11, like `SurfaceTests`) that fails when `StringBuilder` has a public constructor or instance member that `StringletBuilder` doesn't mirror (allowing `Stringlet` in place of `string`, `StringletBuilder` in place of `StringBuilder` return types); verify it passes and fails when an overload is temporarily removed
- [x] 5.2 Add a CsCheck model-based test that applies random operation sequences (appends of slices above and below the threshold, values, inserts, removes, replaces, indexer writes, `Length` changes, clears) to `StringBuilder`, `StringletBuilder` and `ValueStringletBuilder`, comparing text, `Length` and exceptions after every step; verify it passes on net48, net8.0, net10.0, net11.0 and in the NetStandard and Embedded suites
- [x] 5.3 Add compile tests calling each `Append`/`Insert`/`Replace`/`AppendJoin` overload with string literals, strings, Stringlets, spans, `char[]` and `null`; fix any ambiguity with `[OverloadResolutionPriority]`; verify `tests/Stringlet.CompileTests` builds and passes on all its targets
- [x] 5.4 Update `src/Stringlet/PublicAPI/<tfm>/PublicAPI.Unshipped.txt` for every target; verify the solution builds with no RS0016/RS0017 warnings

## 6. Embedded package

- [x] 6.1 Update the generator tests for the new source file count and public type list, and check that the new polyfill is skipped when the consumer already sees `InterpolatedStringHandlerAttribute`; verify `tests/Stringlet.Analyzers.Tests` passes and the Embedded suite runs the builder tests against the embedded copy

## 7. Benchmarks and documentation

- [x] 7.1 Add `BuilderBenchmarks` (`[MemoryDiagnoser]`, net10.0 and net11.0) comparing `StringBuilder`, `StringletBuilder` and `ValueStringletBuilder` on: 10,000 short pieces, 100 × 1,000-char slices, 1,000 × 40-char slices (medium pieces), mixed text and numbers, interpolation, and `ToString` alone for each content shape; tune `CopyThreshold`; verify `ToString` is within ADR 0002 tolerance of `StringBuilder.ToString` on every shape and append+`ToString` is faster for large slices, recording the numbers
- [x] 7.2 Add a README section "Building strings: StringletBuilder" (usage, when to pick each builder, zero-copy threshold, memory-retention caveat, `GetChunks`/`AsSpan` validity, benchmark table) plus a table-of-contents entry, with every ```csharp sample compiling under the existing README snippet test; verify that test passes
- [x] 7.3 Run the full solution (`dotnet test --solution Stringlet.slnx -c Release`) and `openspec validate add-stringlet-builder --strict`; verify both succeed
