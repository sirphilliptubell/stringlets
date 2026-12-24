# Move Trim, Pad and Normalize to their own folders

## Why

`Stringlet.Transform.cs` (17 KB) holds five unrelated regions. `Trim` and `Normalize` have .NET Framework paths of their
own and account for 11 of its 12 runtime branches. The `Rune` overloads of `Trim` are in `Stringlet.Net11.cs`, and the
attempts on padding and normalization share a log.

## What Changes

- `Trim`, `TrimStart` and `TrimEnd` move to `src/Stringlet/View/Trim/`, `PadLeft` and `PadRight` to
  `src/Stringlet/View/Pad/`, and `Normalize` and `IsNormalized` to `src/Stringlet/View/Normalize/`.
- `attempted-improvements/building-strings.md` is split between the logs of the last two and removed. The index points
  to the new logs.
- `Stringlet.Transform.cs` keeps `Substring` and the copying members.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `src/Stringlet/Stringlet.Net11.cs` keeps the overloads of `StartsWith` and `EndsWith`.
- Archive after `restructure-by-member-family`.
