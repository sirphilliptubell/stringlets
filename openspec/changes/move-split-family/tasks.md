# Tasks

## 1. Move the code

- [x] 1.1 Move the split members to `src/Stringlet/View/Split/` in the files D1 names, and rename what is left to
  `Stringlet.EnumerateLines.cs`; verify the solution builds without warnings, the layout test passes, the only split
  members of the view left elsewhere in `src/Stringlet` are those the non-goals name, and `compare-builds` reports no
  difference on all eight assemblies

## 2. Move the logs

- [x] 2.1 Move the family's sections to its log (D2) and update the index and the `perf-ideas` skill; verify that every
  paragraph is in exactly one place, word for word

## 3. Integration

- [x] 3.1 Run the full suite and `openspec validate move-split-family --strict`; verify nothing fails that passed before
  the move
  - Result: all pass except `CheckedInResultsAreExplained`, which failed before the move too (task 7.3 of
    `add-benchmarks-reference`).
- [x] 3.2 Run `affected --base` with the commit before the move; verify it lists no member on any target

## Workflow follow-up

- Archive only when the user says so, after `restructure-by-member-family`.
