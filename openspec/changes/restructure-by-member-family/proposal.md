# Proposal

## Why

Tuning each member per runtime and per length has made the library's files noisy: 55% of the non-blank lines in
`Stringlet.Transform.cs` sit inside an `#if`, and its ten unrelated regions make a reader (person or agent) load about
70 KB to work on the 12 KB of `Replace`. Past attempts at one member are spread over several logs, too. Moving code is
also expensive today, because the benchmark tool's `affected` command compares line numbers and would call every moved
member's results stale.

## What Changes

- **`affected` compares code, not line numbers.** A member is affected when its own code, or code it reaches, differs
  from the measured commit. Moving a member, or editing comments, affects nothing.
- **`affected` reports per target.** A change only .NET Framework compiles lists, and with `run --affected` measures,
  only net48.
- **`affected` sees `STRINGLET_UNSAFE` code**, as the measured package build compiles it.
- **A new tool compares the compiled code of two builds**, so a pure move can be proven to change nothing without
  running benchmarks.
- **A family-folder layout for `src/Stringlet`**: one folder per member family, a main file with the public members and
  shared code, and separate files for code only one runtime compiles.
- **Attempt logs move next to the code**: `ATTEMPTS.md` per family, and `ATTEMPTS.Framework.md` for
  .NET Framework-only work. `attempted-improvements/` keeps the index and the library-wide entries.
- **Two pilot families move**: `Replace` (with `ReplaceLineEndings`), and `Insert`/`Remove`. `Replace` has almost no
  .NET Framework code of its own; `Insert`/`Remove` is small and does, so the two together exercise the whole layout.
- **`CLAUDE.md` gains a terse section** on the layout, the reason for it and which runtimes are tuned. The
  `perf-ideas` and `benchmarks` skills follow the new layout.

Not in this change: the other families (casing next), which move the same way once the pilot is accepted; and any
change to an algorithm, threshold or public API.

## Capabilities

### New Capabilities

- `source-layout`: how the library's source and attempt logs are organized by member family and runtime, and what a
  code move must preserve.

### Modified Capabilities

- `benchmarks-reference`: adds that moved code affects nothing, that affected benchmarks are listed per target, and
  that opt-in unsafe code counts. This capability comes from the in-progress change `add-benchmarks-reference`; these
  are new requirements and rewrite none of its own.

## Impact

- `benchmarks/Stringlet.BenchmarkTools` (`Affected`, `CallGraph`, `Targets`, `Runner`, `Program`) and its tests.
- New `tools/compare-builds.cs`.
- `src/Stringlet/Stringlet.Transform.cs` loses the `Replace`, `ReplaceLineEndings` and `Remove / Insert` regions to
  `src/Stringlet/View/`.
- `Stringlets.Embedded` picks the new files up by itself. The names of the generated files in consumers' builds change;
  their content and the API don't.
- `CLAUDE.md`, `.claude/skills/perf-ideas`, `.claude/skills/benchmarks`, `attempted-improvements/`.
- No change to the packages' public API or behavior.
