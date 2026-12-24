# Tasks

## 1. Move the code

- [ ] 1.1 Move the members to `src/Stringlet/View/StartsEndsWith/Stringlet.StartsEndsWith.cs` and remove the two files
  they leave empty; verify the solution builds without warnings, the layout test passes, none of the view's overloads is
  left elsewhere, and `compare-builds` reports no difference on all eight assemblies

## 2. Integration

- [ ] 2.1 Run the full suite and `openspec validate move-starts-ends-with --strict`; verify nothing fails that passed
  before the move
- [ ] 2.2 Run `affected --base` with the commit before the move; verify it lists no member on any target

## Workflow follow-up

- Archive only when the user says so, after `restructure-by-member-family`.
