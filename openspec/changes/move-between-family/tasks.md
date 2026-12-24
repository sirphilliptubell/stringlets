# Tasks

## 1. Move the code

- [x] 1.1 Move the members to `src/Stringlet/View/Between/` in the files D1 names; verify the solution builds without
  warnings, the layout test passes, none of them is left elsewhere in the view's files, and `compare-builds` reports no
  difference on all eight assemblies

## 2. Move the logs

- [x] 2.1 Move the sections to the family's logs (D2), remove `search-and-compare.md` and update the index and the search
  family's log; verify that every paragraph is in exactly one place, word for word, and every link works

## 3. Integration

- [x] 3.1 Run the full suite and `openspec validate move-between-family --strict`; verify nothing fails that passed
  before the move
  - Result: all pass except `CheckedInResultsAreExplained`, which failed before the move too (task 7.3 of
    `add-benchmarks-reference`).
- [x] 3.2 Run `affected --base` with the commit before the move; verify it lists no member on any target

## Workflow follow-up

- Archive only when the user says so, after `restructure-by-member-family`.
