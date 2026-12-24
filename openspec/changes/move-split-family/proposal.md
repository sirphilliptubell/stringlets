# Move the split family to its own folder

## Why

`Stringlet.Split.cs` (33 KB) holds `Split`, `EnumerateSplit` and the unrelated `EnumerateLines`, with 17 runtime
branches, mostly for .NET 8 and later. The `Rune` overloads are in `Stringlet.Net11.cs`, and the family's past attempts
share a log with the line members.

## What Changes

- Every `Split` and `EnumerateSplit` overload that takes characters, text or a `Rune` moves to
  `src/Stringlet/View/Split/`, with `SplitEnumerable` and `SplitEnumerator`.
- What is left of `src/Stringlet/Stringlet.Split.cs`, `EnumerateLines` and its types, becomes
  `src/Stringlet/Stringlet.EnumerateLines.cs`, until the line members get a family of their own.
- The family's sections of `attempted-improvements/splitting-and-lines.md` move to its `ATTEMPTS.md`, and the index
  points there.
- The `perf-ideas` skill names the file its example is in now.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `src/Stringlet/Stringlet.Net11.cs` keeps the overloads of `StartsWith`, `EndsWith` and `Trim`.
- `Internal/SplitArray.cs` stays: `Replace` uses it too.
- Archive after `restructure-by-member-family`.
