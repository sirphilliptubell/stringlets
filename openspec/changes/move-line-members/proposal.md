# Move the line members to folders of their own

## Why

`GetLineIndex` and `GetLinePosition` have thresholds per runtime and .NET Framework loops, in the middle of
`Stringlet.Navigation.cs` (17 KB). `ReadLines` and `ReadLinesAsync` share one 19 KB file. Their attempts share a log with
`Split(Regex)`.

## What Changes

- `EnumerateLines` moves to `src/Stringlet/View/EnumerateLines/`, `GetLineIndex` and `GetLinePosition` to
  `src/Stringlet/View/LinePosition/`, and `ReadLines` and `ReadLinesAsync` to `src/Stringlet/View/ReadLines/`, with
  their types.
- `Stringlet.Navigation.cs` keeps the members that return views: `Preceding`, `Following`, `Through`, `Until` and
  `GapTo`, and `SharesSourceWith`.
- The sections of `attempted-improvements/splitting-and-lines.md` on these members move to the new logs. What is left is
  about `Split(Regex)`, so the file becomes `regex.md`.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `Internal/LineBlockBuffer.cs` stays, as the other internal helpers do.
- The `perf-ideas` skill names the file its example is in now.
- Archive after `restructure-by-member-family`.
