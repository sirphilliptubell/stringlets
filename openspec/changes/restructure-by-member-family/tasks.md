# Tasks

Commits happen only when the user says so. Tasks marked "after commit" wait for that.

## 1. `affected` compares code, per target

- [x] 1.1 Add tests to `AffectedTests` that show today's gaps: a member moved unchanged between files, and an edit in a
  `STRINGLET_UNSAFE` .NET Framework method (`RemoveFramework`); verify both fail against the current tool, and correct
  design.md if the second one passes
- [x] 1.2 Add `STRINGLET_UNSAFE` to every symbol set in `Targets` and keep one call graph per target; verify a test
  finds `RemoveFramework` in the net48 graph with `Remove` reaching it, and not in the net8.0 graph
- [x] 1.3 Add member and type fingerprints and compare two source trees (D1), replacing `ParseDiff` and `MembersAt`;
  verify with tests for each scenario of "Moved code affects nothing" and "Unsafe code counts as measured code", and
  that comment-only and docs-only changes still select nothing
- [x] 1.4 Read the base tree from git, cached per commit, for `affected` and `check`; verify both run on the repository,
  and note `check`'s time before and after in the pull request or commit message
- [x] 1.5 Make `Selection`, `affected`, `run --affected`, the estimate and staleness per target (D2); verify with tests
  for each scenario of "Affected benchmarks are listed per target", and a `run --affected --dry` that skips a target
  with nothing affected
- [x] 1.6 Update `.claude/skills/benchmarks/SKILL.md` and `docs/benchmarks.md` where they describe `affected`; verify
  every command they name runs

## 2. Prove a move changes nothing

- [x] 2.1 Write `tools/compare-builds.cs` (D3) with its usage in the header comment; verify that two builds of the same
  commit report no difference on all five targets
- [x] 2.2 Verify it catches changes, using temporary edits that are then undone: a changed statement, a removed
  `[SkipLocalsInit]`, a removed `AggressiveInlining`, two swapped static fields (reported as reordered); and that moving
  a method with a lambda to another partial file reports nothing
- [x] 2.3 Build the unchanged source in Release and keep the package assemblies (five targets) and the
  `Stringlet.Embedded.Tests` assemblies (net48, net8.0, net10.0) outside the repository as the baseline; verify all
  eight files are there and note the commit they came from

## 3. Layout rules

- [x] 3.1 Add the layout test to `Stringlet.Analyzers.Tests` (D4: known suffixes, matching whole-file condition, no
  public members in suffixed files, no condition that splits a member); verify with small sources that each rule fails
  when broken, naming the file
- [x] 3.2 Add the "Source layout" section (D8) to `CLAUDE.md`, and fix its reference to the casing tables if their file
  moves; verify each path and suffix it names matches the layout test

## 4. Pilot: Replace

- [x] 4.1 Move `Replace` and `ReplaceLineEndings` to `src/Stringlet/View/Replace/` in the files D6 names, closing the
  two split methods (D5); verify the solution builds without warnings, the layout test passes and `compare-builds`
  reports no difference against the baseline on all eight assemblies
- [x] 4.2 Move the family's sections from `building-strings.md`, `search-and-compare.md` and `splitting-and-lines.md`
  to its logs (D7), move the misfiled `Join` paragraph, and update the index; verify that every moved paragraph is
  in exactly one place, word for word

## 5. Pilot: Insert and Remove

- [x] 5.1 Move them to `src/Stringlet/View/InsertRemove/` (D6); verify as in 4.1
- [x] 5.2 Move their sections to `ATTEMPTS.md` and `ATTEMPTS.Framework.md` and update the index; verify as in 4.2

## 6. Skills and integration

- [x] 6.1 Update `perf-ideas` to build its brief from the family folder and the log or logs for the runtime being tuned,
  with the topic logs for families not moved yet, and update ADR 0005's pointers to the logs; verify by gathering, not
  sending, the brief for `Replace` on .NET 10 and for `Remove` on .NET Framework
- [x] 6.2 Run the full suite (`dotnet test --solution Stringlet.slnx -c Release`) and
  `openspec validate restructure-by-member-family --strict`; verify everything passes, including the Embedded
  integration tests
  - Result: all pass except `CheckedInResultsAreExplained`, which failed before this change too: 46 slower members have no
    explanation in `coverage.json` yet (task 7.3 of `add-benchmarks-reference`).
- [x] 6.3 Run `affected --base` with the commit before the moves; verify it lists no member on any target. If it lists
  one, find out why before going on. After commit, run `affected` without a base and report what earlier changes still
  need re-measuring; re-run and render only if the user agrees to the estimate
- [x] 6.4 Report the pilot's result to the user: the size of what an agent loads for each family before and after, and
  anything in the layout rules that did not work, so they can decide on moving the other families

## Workflow follow-up

- Archive with spec sync, only when the user says so, and after `add-benchmarks-reference`, which creates the
  `benchmarks-reference` spec this change adds to.
- Next changes: casing (from `Stringlet.Transform.cs`, `Stringlet.Net11.cs` and the misplaced helpers in the
  Normalization region), then the other families.
