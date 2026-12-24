# Move the between family to its own folder

## Why

`Stringlet.Between.cs` (27 KB) holds `Between`, `TryBetween` and `EnumerateBetween`, with a separate core for .NET 10
and thresholds that differ between .NET 8 and .NET 10. Its log, `search-and-compare.md`, holds nothing else any more but
doesn't say so in its name.

## What Changes

- `Between`, `TryBetween` and `EnumerateBetween` move to `src/Stringlet/View/Between/`, with the .NET 10 core in a
  suffixed file.
- `attempted-improvements/search-and-compare.md` becomes the family's logs, and the index points there.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `Keep.cs` stays: it is a public type of its own.
- `FindOrdinal` stays in `Stringlet.SplitOnce.cs`, whose members use it too.
- Archive after `restructure-by-member-family`.
