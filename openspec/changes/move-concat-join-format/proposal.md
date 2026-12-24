# Move Concat, Join and Format to their own folder

## Why

`Stringlet.Statics.cs` (28 KB) holds `Concat`, `Join`, `Format` and `Create`. `Concat` and `Join` have .NET Framework
paths of their own, and are still several times slower than `string` there, so they are likely to be tuned next. Their
past attempts share a log with padding and normalization.

## What Changes

- `Concat`, with the `+` operators, `Join` and `Format` move to `src/Stringlet/View/ConcatJoinFormat/`, with the .NET
  Framework copies in suffixed files. `Stringlet.Statics.cs` keeps `Create`.
- Their sections of `attempted-improvements/building-strings.md` move to the family's logs, and the index points there.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `src/Stringlet/Stringlet.Transform.cs` loses the `+` operators.
- `Internal/StringFactory.cs` stays: several families use it.
- Archive after `restructure-by-member-family`.
