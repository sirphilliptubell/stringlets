# Tasks

## 1. Projects and targets

- [x] 1.1 Add net8.0 to `Stringlet.Benchmarks.csproj` (`net48;net8.0;net10.0;net11.0`), excluding from net8.0 the
  workload classes that use APIs it lacks; verify `dotnet build -c Release` builds every target with no warnings
- [x] 1.2 Create `benchmarks/Stringlet.BenchmarkTools` (net10.0 console, not packable, Roslyn 5.0.0 via
  `VersionOverride`) and `tests/Stringlet.BenchmarkTools.Tests` (TUnit, net10.0, referencing the tools and benchmark
  projects), add both to `Stringlet.slnx`; verify the solution builds and the empty test project runs
- [x] 1.3 Add `ReferenceConfig` (launch 1, warmup 3, 12 iterations, `MemoryDiagnoser`, full JSON exporter) and
  `ReferenceInput` (D2); verify with a unit test that inputs are identical across two builds and that the view does not
  start at 0

## 2. Coverage list and naming

- [x] 2.1 Implement benchmark-name parsing (`<Member>[_<Variant>]_string|_Stringlet`) and pairing in the tools, with
  unit tests for valid names, unpaired methods and unknown variants
- [x] 2.2 Add `benchmarks/coverage.json` (`notBenchmarked`, `notYetMeasured`, `explanations`) listing the field-reading
  `Stringlet` members with reasons and the builders, dictionary, pool and extension types as not yet measured
- [x] 2.3 Add the coverage test (every public `Stringlet` member name has a pair or an entry; no entry names a missing
  member); verify it fails, naming the members, before task 3 and passes after

## 3. Stringlet reference benchmarks

- [x] 3.1 Search and comparison: `IndexOf`, `LastIndexOf`, `IndexOfAny`, `LastIndexOfAny`, `Contains`, `StartsWith`,
  `EndsWith`, `Equals`, `Compare`, `CompareOrdinal`, `CompareTo`, `GetHashCode`, with `String` and `IgnoreCase`
  (and `NonAscii` for ignore-case) variants
- [x] 3.2 Slicing and relative slices: `Substring`, `Left`, `Right`, `Before`/`After`/`BeforeLast`/`AfterLast`,
  `Until`/`Through`/`Following`/`Preceding`, `GapTo`, `Between`, `EnumerateBetween`, `TrySplitFirst`/`TrySplitLast`,
  `RemovePrefix`/`RemoveSuffix` and their `Try` forms as covered, with `String` and `IgnoreCase` variants
- [x] 3.3 Splitting and lines: `Split`, `EnumerateSplit`, `EnumerateLines`, `ReadLines`, `ReadLinesAsync`,
  `GetLineIndex`, `GetLinePosition`, `ReplaceLineEndings`
- [x] 3.4 Transforms and casing: `Trim`/`TrimStart`/`TrimEnd`, `PadLeft`/`PadRight`, `Insert`, `Remove`, `Replace`,
  `Normalize`/`IsNormalized`, `ToUpper`/`ToLower` (invariant and culture forms), `ToCharArray`, `ToString`, `Concat`,
  `Join`, `Format`, `Detach`, with `NonAscii` variants for casing
- [x] 3.5 Parsing, UTF-8, runes and interop: every `Parse*` and `TryParse`, `EncodeToUtf8`/`TryEncodeToUtf8`/
  `ToUtf8Bytes`/`GetUtf8ByteCount`, `EnumerateRunes`, `EnumerateMatches`, `CopyTo`/`TryCopyTo`, `Create`/`TryCreate`,
  `IsNullOrEmpty`/`IsNullOrWhiteSpace`, `SharesSourceWith`, the enumerator
- [x] 3.6 Mark every remaining member `notBenchmarked` with a reason or add its pair; verify the coverage test passes
  on all targets' builds and the pair-equality test (every pair returns equal results) passes
- [x] 3.7 Smoke-run every reference benchmark once with the Dry job (`run --all --dry`) on net10.0 and net48; verify none throws

## 4. Results, merge and selection

- [x] 4.1 Implement `merge` (D6): read `*-report-full.json`, write sorted `benchmarks/results/<tfm>.json`, replace
  only measured cases, stamp commit/date/dirty, stop on a machine mismatch unless `--accept-machine`; verify with unit
  tests on recorded BenchmarkDotNet JSON fixtures (partial replace, mismatch, reject non-reference jobs)
- [x] 4.2 Implement the call graph and `affected` (D8); verify with tests on a small fixture source tree and on the
  real source: a change in the ignore-case helper selects `Equals`/`IndexOf` ignore-case benchmarks and not `PadLeft`;
  a docs-only diff selects nothing; an unbindable change selects the whole type
- [x] 4.3 Implement `run` (D5, D7): dirty-tree guard with `--allow-dirty`, estimate, one target after another, then
  merge/render/check; verify the guard by a test and a `--filter` run of one benchmark with `--job Dry` end to end

## 5. Flags, page and checks

- [x] 5.1 Implement the flag rule and `check` (D9) with unit tests: the 8.1 vs 6.1 ns case is not flagged, a 25% and
  40 ns case is, extra allocation is, missing and leftover explanations fail, stale results warn
- [x] 5.2 Implement `render` (D10) and add the page-in-sync test comparing `docs/benchmarks-reference.md` to a fresh
  render; verify with tests for ratio formatting, `n/a`, not-yet-measured and flagged cells
- [x] 5.3 Link the reference from the top of `docs/benchmarks.md`, describe how to run and update it, and note it in
  the README's benchmarks pointer; verify the snippet and link tests still pass

## 6. Skill and OpenSpec rule

- [x] 6.1 Write `.claude/skills/benchmarks/SKILL.md` (D11: when it applies, `affected`, ask before runs over about 15
  minutes, background run, report flags and regressions without fixing them, conventions for new members); verify
  every command it names runs
- [x] 6.2 Add the tasks rule to `openspec/config.yaml`; verify `openspec instructions tasks` shows it

## 7. First full run and integration

- [x] 7.1 Build Release, run the full suite (`dotnet test --solution Stringlet.slnx -c Release`) and
  `openspec validate add-benchmarks-reference --strict`; verify everything passes
- [x] 7.2 Run `run --all` for net48, net8.0 and net10.0 in the background with the tree clean (about 3–4 hours,
  machine otherwise idle), then render and check; verify every `Stringlet` cell has a result
- [x] 7.3 Write an explanation in `coverage.json` for each flagged member (or report it as a regression to the user
  before writing one), re-render, and verify `check` and the page-in-sync test pass
- [x] 7.4 Record each run's time per target and class in `benchmarks/results/run-times.json` (read from BenchmarkDotNet's log by `run` and `merge`),
  estimate from it, and publish the first full run's times in `docs/benchmarks.md`
- [x] 7.5 Mark clearly faster (✅) and much faster (🚀) cells on the page, and better/worse Stringlet times and allocations
  in the detailed tables
- [x] 7.6 Fix the four pairs that compared a culture-sensitive Stringlet search with an ordinal `string` one
  (`IndexOf`/`LastIndexOf` with a string, `StartsWith`, `EndsWith`) and re-run them

## Workflow follow-up

- Archive with spec sync, commit and release only when the user says so.
- Later changes: reference benchmarks for `StringletBuilder`, `ValueStringletBuilder`, `StringletDictionary`,
  `StringletPool` and the extension methods.
