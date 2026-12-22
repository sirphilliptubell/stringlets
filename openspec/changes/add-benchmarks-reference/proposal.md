# Proposal

## Why

ADR 0002 promises that every Stringlet member is as fast as its Microsoft counterpart, but nothing shows that member by
member: `docs/benchmarks.md` holds hand-picked tables, typed by hand from one runtime, and nothing says which numbers
went stale after a change. The `AsciiIgnoreCase` episode (to-do item 24) showed the risk: a slower path shipped into a
working copy and only a by-hand .NET Framework run caught it. This change builds a reference that times every public
`Stringlet` member against its counterpart on .NET Framework 4.8, .NET 8 and .NET 10, kept current by re-running only
what a change touches.

## What Changes

- New reference benchmarks for every public `Stringlet` member name, in pairs: the `string` counterpart (or, for
  additions `string` lacks, the code a user would write with `string`) and the Stringlet member on a view sliced from
  the middle of a longer string. Lengths 8, 32 and 256. Separate variants where an overload takes its own path: a
  string search value instead of a char, `OrdinalIgnoreCase`, and non-ASCII text for casing and ignore-case members.
- A coverage list: a naming convention plus `benchmarks/coverage.json`, which holds only members deliberately not
  benchmarked (with a reason), types not yet measured, and explanations for members slower than their counterpart.
  A test fails when a public `Stringlet` member has neither a benchmark nor an entry, or an entry names no member.
- Results stored as data in `benchmarks/results/<tfm>.json`, one entry per benchmark case with the commit and date it
  was measured at, merged per case so a partial run replaces only what it measured.
- A tools project, `benchmarks/Stringlet.BenchmarkTools`, with commands that list the benchmarks a diff affects
  (through a call graph of `src/Stringlet`), run them per target, merge results, render the page and check the
  results against ADR 0002's bar. `run` refuses uncommitted `src/Stringlet` changes unless told otherwise.
- A generated page, `docs/benchmarks-reference.md`: per type, one row per member with the ratio to the counterpart at
  each length for each target, flagged cells linked to their explanation, and the full numbers in a collapsed block.
  `docs/benchmarks.md` keeps its hand-written workload stories and links to it.
- A repo skill, `.claude/skills/benchmarks/SKILL.md`, and an OpenSpec tasks rule, so a change that touches a public
  member's implementation re-runs its benchmarks before it is done.
- The benchmark project gains a net8.0 target. Existing workload benchmark classes are unchanged.
- The first full run (about 3–4 hours, on one machine) fills the results for every `Stringlet` member.

## Capabilities

### New Capabilities

- `benchmarks-reference`: the per-member benchmark reference: what is measured and against what, how results are
  stored and kept current, which results are flagged, and the generated page.

### Modified Capabilities

- `stringlet-benchmarks`: "README publishes results" no longer requires `docs/benchmarks.md` to hold every published
  table; the generated reference holds the per-member tables and `docs/benchmarks.md` links to it.

## Impact

- New: `benchmarks/Stringlet.BenchmarkTools` (net10.0 console project, in the solution, not packed), reference
  benchmark classes in `benchmarks/Stringlet.Benchmarks/Reference/`, `benchmarks/coverage.json`,
  `benchmarks/results/*.json`, `docs/benchmarks-reference.md`, `.claude/skills/benchmarks/SKILL.md`, tests for the
  coverage, flag rule, merge and rendering.
- Changed: `Stringlet.Benchmarks.csproj` (net8.0 target), `docs/benchmarks.md` (link), `openspec/config.yaml`
  (tasks rule), `Directory.Packages.props` if the tools need a package not already listed.
- No change to the `Stringlets` package or its public API. Timings never gate CI; CI checks structure only.
- Not covered yet: `StringletBuilder`, `ValueStringletBuilder`, `StringletDictionary`, `StringletPool` and the
  extension methods are listed as not yet measured, for later changes. `Stringlets.Embedded` is the same code and is
  not measured separately.
