# Move StartsWith and EndsWith to their own folder

## Why

`StartsWith` and `EndsWith` are split between `Stringlet.Search.cs` and `Stringlet.Net11.cs`, and are all that is left
in both. Neither file name says so, and `Stringlet.Net11.cs` looks like a runtime-suffixed file but isn't one.

## What Changes

- Every `StartsWith` and `EndsWith` overload of `Stringlet` moves to `src/Stringlet/View/StartsEndsWith/`.
- `src/Stringlet/Stringlet.Search.cs` and `src/Stringlet/Stringlet.Net11.cs` are removed.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- The members of the same name on `StringletBuilder` and `ValueStringletBuilder` stay: they are other types.
- Archive after `restructure-by-member-family`.
