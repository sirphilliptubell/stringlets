# Tasks

## 1. Test inputs

- [x] 1.1 Add an ASCII-heavy generator to `tests/Stringlet.Tests/Harness/Inputs.cs` (design D7): characters around
  the fold boundaries (`@`, `A`, `Z`, `[`, `_`, the backtick, `a`, `z`, `{`), digits, space and 0x7F, with a low chance of `é`, `ı` (U+0131),
  `ſ` (U+017F) and the Kelvin sign (U+212A), and an `AsciiSlice` generator built from it like `Slice`. Verify: a
  harness test shows that most generated slices are all-ASCII and some contain each of the four non-ASCII characters.

## 2. Internal helper

- [x] 2.1 Add `src/Stringlet/Internal/AsciiIgnoreCase.cs` under `#if !NET6_0_OR_GREATER` (D6): the word-at-a-time
  ASCII check (D3), the upper-case folding compare that decides or reports "fall back" (D2), and the forward and
  backward ignore-case searches built on `IndexOfAny(lower, upper)` / `LastIndexOfAny` (D3). Verify: the library
  builds on all five targets with no warnings, and `Stringlets.Embedded`'s tests build.

## 3. Equality and ordering (stringlet-equality)

- [x] 3.1 Use the helper in the netstandard2.0 paths of `Equals(Stringlet, StringComparison)` (`EqualsCore`) and
  `Compare(a, b, StringComparison)` in `src/Stringlet/Stringlet.Equality.cs`, keeping the `ToString()` call as the
  fallback; return false early for different lengths (D2). Verify: the existing `EqualityTests` pass on net48 and in
  Stringlet.Tests.NetStandard.
- [x] 3.2 Add the fast path to the substring overload `Compare(a, indexA, b, indexB, length, StringComparison)` for
  in-range arguments with positive lengths only (D2). Verify: existing tests pass on net48 and in
  Stringlet.Tests.NetStandard.
- [x] 3.3 Differential tests on `AsciiSlice` inputs: `Equals` (instance and static), the sign of both `Compare`
  overloads with random and boundary indices and lengths, and `StringletComparer.OrdinalIgnoreCase.Equals` / `Compare`,
  against `string` on mid-string slices, including the spec's `"_"` vs `"a"` scenario. Verify: passes on net48,
  net8.0, net10.0, net11.0 and in Stringlet.Tests.NetStandard.
- [x] 3.4 Allocation guards under `STRINGLET_NETSTANDARD` for `Equals` and both `Compare` overloads with
  `OrdinalIgnoreCase`, and the comparer's `Equals` and `Compare`, on ASCII slices, matching and not. Verify: all
  report 0 bytes in Stringlet.Tests.NetStandard.

## 4. Searches (stringlet-string-api)

- [x] 4.1 Use the helper in the netstandard2.0 `OrdinalIgnoreCase` paths of `StartsWith` and `EndsWith`
  (`Stringlet`, `StringComparison`), `IndexOf(Stringlet, int, int, StringComparison)` and
  `IndexOf(char, StringComparison)` in `src/Stringlet/Stringlet.Search.cs`, deferring an empty value to the existing
  path (D3). Verify: the existing `SearchTests` pass on net48 and in Stringlet.Tests.NetStandard.
- [x] 4.2 Route the six `LastIndexOf(Stringlet, ...)` overloads through one check (D4): compute `(startIndex, count)`
  as `string` delegates them, take the `Ordinal` span search or the ASCII ignore-case search when the arguments are
  plainly valid, and otherwise call the runtime with the original arguments as today. Verify: the existing tests pass
  on net48 and in Stringlet.Tests.NetStandard.
- [x] 4.3 Differential tests on `AsciiSlice` inputs for `StartsWith`, `EndsWith`, `IndexOf` (string and char, all
  overloads with comparison), `Contains`, and every `LastIndexOf(Stringlet, ...)` overload with `Ordinal` and
  `OrdinalIgnoreCase`, with indices swept across `-1`, `0`, `Length - 1`, `Length`, `Length + 1`, counts including 0,
  and empty, absent and present values; compare results and exception types with `string`. Include the spec scenarios
  (`"content-type:"`, `"archive.tar.gz"`). Verify: passes on net48, net8.0, net10.0, net11.0 and in
  Stringlet.Tests.NetStandard.
- [x] 4.4 Allocation guards under `STRINGLET_NETSTANDARD` for each member in 4.1 and 4.2 on ASCII slices, and for
  `TrySplitFirst`, `TrySplitLast`, `Before`, `AfterLast`, `RemovePrefix` and `TryRemoveSuffix` with
  `OrdinalIgnoreCase`. Verify: all report 0 bytes in Stringlet.Tests.NetStandard.

## 5. Replace (stringlet-string-api)

- [x] 5.1 In the netstandard2.0 branch of `ReplaceCore` (`src/Stringlet/Stringlet.Transform.cs`), return the view when
  the comparison is `OrdinalIgnoreCase` and the ASCII search reports no match (D5). Verify: the existing
  `TransformTests` pass on net48 and in Stringlet.Tests.NetStandard.
- [x] 5.2 Differential test of `Replace(old, new, OrdinalIgnoreCase)` on `AsciiSlice` inputs against `string`, and an
  allocation guard under `STRINGLET_NETSTANDARD` that a no-match call returns the same view (same source, start,
  length) with 0 bytes allocated. Verify: passes on all test targets; the guard reports 0 bytes.

## 6. Benchmarks and documentation

- [x] 6.1 Add a `net48` target to `benchmarks/Stringlet.Benchmarks/Stringlet.Benchmarks.csproj` (D8; the first task
  of to-do item 13), with `#if` guards around benchmark classes that use APIs .NET Framework lacks. Verify:
  `dotnet build -c Release -f net48` succeeds and
  `dotnet run -c Release -f net48 -- --list flat` lists the benchmarks.
- [x] 6.2 Add `IgnoreCaseBenchmarks` (D8): `Equals`, `Compare`, `StartsWith`, `IndexOf` with `OrdinalIgnoreCase` and
  `LastIndexOf` with `Ordinal`, on 8-, 32- and 256-char ASCII slices, against the `string` method and against
  `s.ToString()` plus the `string` method, and one row with a non-ASCII character at the end of a 256-char slice.
  Run it on net48 and save the results under `artifacts/`. Verify: every member allocates 0 bytes and is faster than
  the `ToString()` path.
- [x] 6.3 Update `docs/platform-notes.md` (netstandard2.0 section: ASCII ignore-case and ordinal `LastIndexOf` no
  longer allocate; what still does) and add the .NET Framework results to `docs/benchmarks.md`, stating any gap to
  the `string` method and its cause (ADR 0002). Verify: the documentation snippet tests pass and every link resolves.
- [x] 6.4 Update the `Stringlet.Search.cs` file header comment and the netstandard2.0 notes in to-do.md item 9.
  Verify: the header describes the new fallback rule.

## 7. Integration

- [x] 7.1 Run the full suite: `dotnet test --solution Stringlet.slnx -c Release`, plus the 32-bit net48 run CI does
  (`dotnet build tests/Stringlet.Tests -c Release -f net48 -p:PlatformTarget=x86 -o artifacts/net48-x86` and run the
  exe). Verify: everything passes, with no new warnings.

## Workflow follow-up

- Archive the change with spec sync once it is reviewed (`/opsx:archive`).
