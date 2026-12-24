# Tasks

## 1. Move the code

- [x] 1.1 Move casing to `src/Stringlet/View/Casing/` in the files D1 names; verify the solution builds without
  warnings, the layout test passes, no casing member of the view is left elsewhere in `src/Stringlet`, and
  `compare-builds` reports no difference on all eight assemblies

## 2. Move the logs

- [x] 2.1 Split `casing.md` into the family's two logs (D2), update the index and the casing example in `CLAUDE.md`;
  verify that every paragraph is in exactly one place, word for word

## 3. Integration

- [x] 3.1 Run the full suite and `openspec validate move-casing-family --strict`; verify nothing fails that passed before
  the move
  - Result: all pass except `CheckedInResultsAreExplained`, which failed before the move too (task 7.3 of
    `add-benchmarks-reference`).
- [x] 3.2 Run `affected --base` with the commit before the move; verify it lists no member on any target

## Workflow follow-up

- Archive only when the user says so, after `restructure-by-member-family`.
