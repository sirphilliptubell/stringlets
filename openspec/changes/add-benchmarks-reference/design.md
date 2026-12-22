# Design

## Context

- `benchmarks/Stringlet.Benchmarks` (BenchmarkDotNet 0.15.8, `BenchmarkSwitcher`) targets net48, net10.0 and net11.0.
  On net48 it compiles only a listed set of classes. Its classes are workload stories (`MicroBenchmarks`,
  `CasingBenchmarks`, ...) plus `IgnoreCaseBenchmarks` and `NetFrameworkHashingBenchmarks`, which already use the
  `<Member>_string` / `<Member>_Stringlet` shape and `[Params(8, 32, 256)] Length`.
- Results today are BenchmarkDotNet's markdown/CSV/HTML in `artifacts/` (ignored by git), copied by hand into
  `docs/benchmarks.md`. No JSON exporter is enabled.
- `Stringlet` has 106 public member names (375 overloads). The SDK is 11.0.100 with `LangVersion` latest; the analyzer
  tests already use Roslyn 5.0.0 through `VersionOverride`.
- All runs happen on one machine (decided 2026-12-21), so results from different runs can sit in one table.

## Goals / Non-Goals

**Goals:**
- A full run of the `Stringlet` reference fits in about 3–4 hours on one machine; a typical change re-runs minutes.
- Nothing on the page is typed by hand, and every structural rule (coverage, explanations, page in sync) is a test.

**Non-Goals:**
- Benchmarks for the builders, `StringletDictionary`, `StringletPool` and extension methods (later changes; the page
  lists them as not yet measured).
- Timing gates in CI, net11.0 and net6.0 in the reference, `Stringlets.Embedded`.
- Replacing the workload benchmarks or the hand-written tables in `docs/benchmarks.md`.

## Decisions

### D1. Reference classes and naming

Reference benchmarks live in `benchmarks/Stringlet.Benchmarks/Reference/`, one class per area of `Stringlet`
(`StringletSearchReference`, `StringletSliceReference`, `StringletSplitReference`, `StringletTransformReference`,
`StringletCasingReference`, `StringletEqualityReference`, `StringletParseReference`, `StringletUtf8Reference`,
`StringletLinesReference`, ...), each `[BenchmarkCategory("Reference", "Stringlet")]`. Grouping by area keeps a class's
inputs shared and a filtered run small. Method names are `<Member>[_<Variant>]_string` and
`<Member>[_<Variant>]_Stringlet`, where `<Variant>` is `String` (string search value), `IgnoreCase` or `NonAscii`;
no method is a BenchmarkDotNet `Baseline` (a class allows one per category group); the tools pair the methods by
name and compute ratios themselves. The member a method covers is parsed from its name, so no separate list maps
benchmarks to members. Alternative: one manifest entry per member (to-do item 24's first idea), rejected as hundreds of
lines duplicating the names.

### D2. Inputs

`Reference/ReferenceInput.cs` builds every input from a fixed seed: ASCII letters, spaces and `-/:=,`, at the
benchmark's `Length`. The Stringlet operand is a view at offset 2 of `"<<" + text + ">>"`; the string operand is a
separate string with the same characters. Search targets sit near the end; split inputs have a separator about every
8 characters; non-ASCII variants put `é` in the last position. Parse members use a value of their natural width and
no `Length` parameter. Each pair's two methods return the same value type and a test (D7) checks the results are equal.

### D3. Counterparts for additions

For a member `string` lacks, the `_string` method is the shortest correct `string` code a user would write (`Before`
→ `IndexOf` + `Substring`, `ParseInt32` → `int.Parse(s.Substring(...))` on net48 and span parsing where the BCL has it,
`GetLineIndex` → counting breaks in the prefix, `ToUtf8Bytes` → `Encoding.UTF8.GetBytes`). Each such baseline gets a
one-line XML comment saying what it stands for; the page labels the row "vs idiomatic string".

### D4. Job

A `ReferenceConfig` applied to every reference class: launch count 1, warmup 3, iteration count 12, `MemoryDiagnoser`,
the full JSON exporter. Roughly 5 s per case was the guess; the first full run measured about 15 s per case, 8 h 20 min in all, and each run now records its time per class (`benchmarks/results/run-times.json`) for the next estimate. Alternatives:
BenchmarkDotNet's default job (about 4× longer, so overnight and slow re-runs) and `ShortRun` (too noisy to record; still
fine for a by-hand look, but `merge` rejects results whose job is not `ReferenceConfig`'s).

### D5. Targets and the benchmark project

`Stringlet.Benchmarks.csproj` targets `net48;net8.0;net10.0;net11.0`. Reference classes compile on all four;
members missing on older targets are under `#if`. Workload classes that need APIs net8.0 lacks are removed from the
net8.0 build the way net48 lists its classes. `run` invokes `dotnet run -c Release -f <tfm>` once per target in
sequence, each with `--filter` from the selection, `--anyCategories Reference` and the artifacts path
`artifacts/benchmarks-reference/<tfm>`; one target never runs while another is measuring.

### D6. Result files

`benchmarks/results/<tfm>.json`:
`{ "machine": {...}, "cases": { "<Class>.<Method>|Length=32": { "meanNs", "errorNs", "allocatedBytes", "runtime",
"date", "commit", "dirty" } } }`, keys sorted so diffs stay small. `merge` reads BenchmarkDotNet's
`*-report-full.json`, keeps the machine block (CPU, OS, cores; not clock speed, which varies), warns and stops when it
differs from the file's unless `--accept-machine` is given, and replaces only the cases in the run. Commit and dirty
flag come from `git rev-parse HEAD` and `git status --porcelain -- src/Stringlet` at run start. Alternative: check in
BenchmarkDotNet's full JSON (rejected: megabytes per class, unstable format).

### D7. Tools project

`benchmarks/Stringlet.BenchmarkTools` (net10.0, `IsPackable` false, in the solution) with commands:
- `affected [--base <ref>]`: D8; prints the members, methods and the `--filter` globs.
- `run (--affected [--base <ref>] | --all | --filter <glob>...) [--targets net48,net8.0,net10.0] [--allow-dirty]`:
  checks the tree, runs each target, then `merge`, `render` and `check`. Prints an estimate (cases × 5 s) first.
- `merge <bdn-results-dir> --target <tfm>`, `render`, `check` (D9, D10).

Its tests go in a new `tests/Stringlet.BenchmarkTools.Tests` (TUnit, net10.0), referencing the tools project and the
benchmarks project's net10.0 build. It holds the coverage test, merge tests (partial replace, machine mismatch, dirty
flag), flag-rule tests, the page-in-sync test against the checked-in files, an affected-selection test on a small
fixture, and a pair-equality test that calls both methods of every pair once with `GlobalSetup` run and asserts equal
results. A separate project keeps BenchmarkDotNet and Roslyn 5 out of the analyzer tests.

### D8. Choosing what to re-run

The tools build a `CSharpCompilation` of `src/Stringlet/**/*.cs` (Roslyn 5.0.0 via `VersionOverride`, as the analyzer
tests do) against the net10.0 reference assemblies, once per preprocessor-symbol set (net10 and netstandard2.0), and
take the union of their call graphs: method → methods it invokes, including property accessors, constructors and
operators. Reversing it from each changed method reaches the public `Stringlet` members, whose names select the
benchmarks (all variants). Changed line ranges come from `git diff --unified=0 <base>`; `<base>` defaults to the
oldest commit among the stored results. Unbindable calls (interface dispatch, delegates) and changes outside any
method (fields, `#if` lines) select every reference benchmark of the type. Alternative: graft's call graph (rejected:
an external tool whose index can lag) or a hand-kept member→file map (drifts).

### D9. Flag rule

A case is flagged when `mean_S − error_S > 1.10 × (mean_B + error_B)` and `mean_S − mean_B > 2 ns`, or when
`allocated_S > allocated_B`. A member is flagged when any of its cases on any target is. `coverage.json` has
`notBenchmarked` (member → reason), `notYetMeasured` (type names) and `explanations` (member → text, shown as the
page footnote). `check` fails on a flagged member without an explanation and on an explanation for a member no longer
flagged, and warns on stale results (a case's commit older than the last commit touching a method its member reaches,
reusing D8's graph).

### D10. Page

`render` writes `docs/benchmarks-reference.md`: a header naming the machine and the range of result dates, then per
type a table `| Member | net48 | net8.0 | net10.0 |`, each cell `0.97 · 1.02 · 0.91` for lengths 8/32/256 (Stringlet
mean ÷ baseline mean), `⚠` with a footnote link when flagged, otherwise `🚀` when some length takes at most half the
baseline's time beyond both errors (`FlagRule.MuchFasterShare`) or `✅` when some length is faster by the flag rule
turned around (10% and 2 ns), and in the detailed times the same marks on each Stringlet time and bytes, `+N B` when it allocates more, `n/a` when the member does
not exist there and `—` when not yet measured. Variants are rows under their member (`IndexOf (ignore case)`).
Each type then has a `<details>` block with the means, errors and allocations, and a list of members not benchmarked
with reasons. Output is deterministic (sorted, invariant culture, fixed number formats) so the in-sync test can
compare text.

### D11. Skill and OpenSpec rule

`.claude/skills/benchmarks/SKILL.md` describes the flow in proposal.md: `affected` against the stored results; nothing
listed → say so and stop; otherwise show the list and the estimate, ask before a run over about 15 minutes, run in
the background, then report flags and regressions against the previous results, and propose fixes without making
them. It also states the D1–D3 conventions for adding benchmarks for a new member. `openspec/config.yaml` gains a
tasks rule: a change that touches `src/Stringlet` ends with a task to run `affected`, re-run what it lists and render.

## Risks / Trade-offs

- [12 iterations is less precise than the default job] → the error column is stored and the flag rule subtracts it;
  a borderline flag can be re-run by filter with more iterations by hand before writing an explanation.
- [The machine is not idle during a background run] → the skill asks before starting and says the run needs the
  machine to itself; `merge` stores the date so a suspect run can be found and redone.
- [Roslyn binding misses a call path, so `affected` under-selects] → anything it cannot bind selects the whole type;
  the staleness warning in `check` uses the same graph, and a full run is one command.
- [A Stringlet pair and its baseline drift apart in what they compute] → the pair-equality test runs every pair once.
- [Results on another machine] → `merge` refuses a different machine unless told to accept it, and the page names
  the machine.

## Migration Plan

Nothing to migrate: new files, plus a net8.0 target and a link in `docs/benchmarks.md`. The first full run is part of
apply; until its results are merged the page shows every cell as not yet measured.
