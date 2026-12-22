# Tasks

## 1. Baseline benchmark

- [x] 1.1 Add a source-code benchmark input: `benchmarks/Stringlet.Benchmarks/data/source-sample.txt` (`.txt`, because
  the benchmark project compiles every `.cs` file under it), a fixed concatenation of this repository's
  `src/Stringlet/*.cs` and `src/Stringlet/Internal/*.cs` at the time of the change (14,535 lines, 11,485 indented),
  described in `data/README.md`. Verify: the file is in the working tree, to be committed with the change, and its line
  count is recorded in `docs/benchmarks.md` with the table in 6.2.
- [x] 1.2 Add `benchmarks/Stringlet.Benchmarks/NetFrameworkHashingBenchmarks.cs` and add it to the net48 compile list
  in the project file: words of Moby-Dick and lines of `source-sample.txt`, each as slices and as strings, with
  benchmarks for `GetHashCode` (slice vs `string`), ordinal `Equals` with a `string` (slice vs `string.Equals`),
  `Trim()` (slice vs `string`), and lookups (`StringletDictionary<int>` by slice vs `Dictionary<string, int>` by held
  `string`, and `Dictionary<Stringlet, int>`). Verify: `dotnet run -c Release -f net10.0 -- --filter
  "*NetFrameworkHashing*" --runtimes net48 net10.0` completes, and its numbers before any code change are saved under
  the benchmark artifacts as the baseline.
  Baseline (`BenchmarkDotNet.Artifacts/netframework-fast-path-baseline`), Stringlet time over `string` time on net48,
  words / lines: `GetHashCode` 2.18 / 2.72, `Equals` 1.67 / 1.09, `Trim` 1.98 / 0.70, `StringletDictionary` lookup
  1.83 / 1.58 (`Dictionary<Stringlet, int>` 1.92 / 2.02). On net10.0 every row is within 1.1 of `string` or faster.

## 2. Hash equivalence harness

- [x] 2.1 Add tests in `tests/Stringlet.Tests` that hash random slices (lengths 0–64 with emphasis on 0–3 and odd
  lengths, ASCII and non-ASCII, embedded `'\0'`) through the span path and the string path of each converted hash
  (`DictionaryHashing` fast ordinal and ignore-case, `StringletHashing` legacy ports, `StringletPool`'s seeded hash) and
  require identical values (design D2). The string-path entry points exist from section 3 on; until then the tests
  compare the span path with itself. Verify: tests pass on net48 and in `Stringlet.Tests.NetStandard`.

## 3. Hashing (design D1, D2, D4)

- [x] 3.1 In `src/Stringlet/Internal/DictionaryHashing.cs`, under `#if !NET6_0_OR_GREATER`, add string-path versions
  of `FastOrdinal`, `FastIgnoreCase` and `FastUpperInvariant` taking `(string value, int start, int length)`, used when
  `RuntimeHashes` is false. Verify: the equivalence tests in 2.1 pass on net48; the build has no warnings on any target.
- [x] 3.2 In `src/Stringlet/Internal/StringletHashing.cs`, make `GetHashCode(string, int, int)` call string-path
  versions of `Legacy64` and `Legacy32` that keep the `'\0'` stop and the virtual terminator, when the selected
  strategy is a legacy port. Verify: the startup `Verify` probes still select the same strategy on net48, the
  equivalence tests pass, and `EqualityTests` that compare `Stringlet.GetHashCode()` with `string.GetHashCode()` pass on
  net48.

## 4. Equality and lookups (design D3, D5)

- [x] 4.1 Add the length-split ordinal equality to `DictionaryHashing` (indexer loop below the cutoff, `SequenceEqual`
  at or above, for two `(string, start, length)` operands) and use it in the netstandard2.0 path of
  `Stringlet.Equals(string)` and `Equals(Stringlet)` in `src/Stringlet/Stringlet.Equality.cs`. Verify: `EqualityTests`
  pass on net48 and in `Stringlet.Tests.NetStandard`.
- [x] 4.2 Sweep the cutoff (8, 12, 16, 24, 32) with the equality benchmark on net48 over words and lines; set the
  constant to the fastest overall and record the sweep. Verify: the sweep table is saved for `docs/benchmarks.md` (6.2).
  Sweep on net48 (cutoff: lines / words): 0 (always `SequenceEqual`) 269 / 582 µs; 8: 243 / 413; 12: 241 / 403;
  16: 245 / 408; 24: 271 / 406; 32: 277 / 409; never (always the loop) 651 / 403. Set to 12; 8–16 are within noise.
- [x] 4.3 In `src/Stringlet/StringletDictionary.cs`, under `#if !NET6_0_OR_GREATER`, route every Stringlet-keyed member
  (indexer, `Add`, `TryAdd`, `TryGetValue(Stringlet)`, `TryGetKey`, `ContainsKey(Stringlet)`, `Remove`) through a
  `FindEntry(Stringlet)` and a string-aware insert that use 3.1 and 4.1. Span overloads keep the span path. Verify:
  `StringletDictionaryTests` pass on net48 and in `Stringlet.Tests.NetStandard`, and a new test adds keys as slices and
  finds them by span and the reverse, ordinal and ignoring case, including after the switch to the randomized hash.
- [x] 4.4 Do the same in `src/Stringlet/StringletPool.cs` for `GetOrAdd(Stringlet)` and `TryGetValue(Stringlet)`
  (stored values are strings). Verify: `StringletPool` tests pass on net48 and in `Stringlet.Tests.NetStandard`, with a
  new test mixing slice and span calls on one pool.
  Note: no new test was needed. The existing `ResultsMatchAHashSet` property test already mixes slice, span and string
  calls at random on one pool, ordinal and ignoring case, against a `HashSet<string>`; on net48 it now exercises the
  string path for slices and the span path for spans.

## 5. Trim and audit (design D1, D6)

- [x] 5.1 Read the underlying string with the indexer in `TrimWhiteSpace`, `TrimChar` and `TrimAny` in
  `src/Stringlet/Stringlet.Transform.cs` on the netstandard2.0 build when not running on a .NET Core runtime. Verify:
  the trim tests pass on net48 and in `Stringlet.Tests.NetStandard`.
- [x] 5.2 Benchmark the remaining `span[i]` loops on net48 with realistic input: the whitespace check in
  `Stringlet.cs`, `Stringlet.Split.cs` (no-separator split), `Internal/SplitArray.cs`, `Internal/CasingCore.cs`,
  `StringletBuilder.Edit.cs` and `ValueStringletBuilder.cs`. Convert only those that gain at least 10%, each with an
  equivalence test against the span version. Verify: a list of every audited loop, with its measured gain and whether
  it was converted, is added to this task's notes below, and all tests pass on net48 and in
  `Stringlet.Tests.NetStandard`.
  Audit (net48, span read vs string-indexer read of the same loop, over the lines of `source-sample.txt` / Moby-Dick;
  log in the scratch harness `hashprobe/audit`):
  - `IsNullOrWhiteSpace(Stringlet)` (`Stringlet.cs`): 300 → 293 / 108 → 98 µs, 2–9%. Not converted; `char.IsWhiteSpace`
    dominates.
  - Whitespace split (`Stringlet.Split.cs` enumerator, `SplitArray.CollectWhiteSpace`): 2,494 → 2,485 / 4,885 →
    4,734 µs, 0–3%. Not converted, same reason.
  - `FindAnyString` (`Stringlet.Split.cs`): compares each char against each separator's first char; the char read is
    a small share of the work. Not converted.
  - `SplitArray.cs:233`: inside the .NET 8 vectorized path, not in the netstandard2.0 build. Not applicable.
  - Casing change scan (`CasingCore.IndexOfFirstChange`, `IndexOfInRange`): 306 → 236 / 790 → 562 µs, 23–29%.
    Converted: string-path `IndexOfFirstChange` used by `Stringlet.ToString(Casing)`.
  - ASCII case copy (`CasingCore.ConvertAscii`): 2,146 → 1,612 µs on prose, 25%. Converted for `ToString(Casing)`
    with an ASCII casing; culture casing keeps the span loop, where a `TextInfo` call per char dominates.
  - `StringletBuilder.Edit.cs:269`, `ValueStringletBuilder.cs:1162`: writes into the builder's own buffer, nothing to
    read. Not applicable.
  The existing `CasingTests` (every BMP char, slices with supplementary-plane pairs, every `Casing`, several cultures,
  against the BCL) pass on net48, where the string path runs, and in `Stringlet.Tests.NetStandard`.

## 6. Verification and documentation

- [x] 6.1 Re-run the benchmark from 1.2 on net48 and net10.0 and check the spec's bound: slice hashing, equality,
  `Trim()` and `StringletDictionary` lookups each at most 1.5× their `string` counterpart on net48, and no net10.0 row
  slower than the baseline beyond noise. If a bound is not met, revise the factor in
  `specs/stringlet-benchmarks/spec.md` with the measurement before archive (design, Risks). Verify: the comparison
  table exists and every row meets the spec as written.
  Result (net48, Stringlet ÷ `string` time, words / lines; before → after): `GetHashCode` 2.18 / 2.72 → 1.00 / 1.36;
  `Equals` 1.67 / 1.09 → 1.19 / 0.95; `Trim` 1.98 / 0.70 → 1.30 / 0.64; `StringletDictionary` lookup 1.83 / 1.58 →
  1.26 / 1.17; `Dictionary<Stringlet>` lookup 1.92 / 2.02 → 1.30 / 1.22. No allocations. net10.0 unchanged within
  noise (every row within 7% of baseline). Every row meets 1.5×. Two fixes came from this measuring: a first run had
  `Equals` at 2.16 / 1.47, from the call into the shared helper, so short views now compare inline; and `GetHashCode`
  was at 1.64 / 1.57 from per-call dispatch, not the reads (see design, Risks), so `StringletHashing` now uses field
  initializers instead of a static constructor and checks for the 64-bit port before its `switch`. Artifacts:
  `BenchmarkDotNet.Artifacts/netframework-fast-path-after3`.
- [x] 6.2 Publish the .NET Framework table (both runtimes, both inputs, `string` counterparts) and the equality cutoff
  sweep in `docs/benchmarks.md`; update `docs/platform-notes.md` and the README's performance notes if they describe
  .NET Framework speed. Verify: the docs build, and the table numbers match the run in 6.1.
- [x] 6.3 Run the full test suites (`Stringlet.Tests` on net48, net8.0, net10.0, net11.0; `Stringlet.Tests.NetStandard`;
  `Stringlet.Embedded.Tests` and `Stringlet.Embedded.IntegrationTests`) and build the library with
  `TreatWarningsAsErrors`. Verify: all pass, and `AllowUnsafeBlocks` is still false.
  Result: library rebuilt with 0 warnings (`TreatWarningsAsErrors` on); `AllowUnsafeBlocks` false. Passed:
  `Stringlet.Tests` net48 339, net8.0 405, net10.0 424, net11.0 428; `Stringlet.Tests.NetStandard` 366;
  `Stringlet.Embedded.Tests` net48 341, net8.0 407, net10.0 426; `Stringlet.Embedded.IntegrationTests` 14;
  `Stringlet.Analyzers.Tests` 194. No failures.

## Workflow follow-up

- Re-run the DiffPlex prototype benchmarks in `Y:\stringlets-scratch\bench` against the new build to confirm the
  .NET Framework time regressions are gone.
- Archive with `/opsx:archive`, which syncs the delta spec into `openspec/specs/stringlet-benchmarks/spec.md`.
