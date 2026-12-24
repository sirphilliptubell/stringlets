# Move the casing family to its own folder

## Why

Casing is the noisiest family left. Its code is in three places: the case conversion region of
`Stringlet.Transform.cs`, that file's Normalization region (the .NET Framework fast paths and the Latin-1 tables), and
the ordinal region of `Stringlet.Net11.cs`. Each has paths by length, by runtime and by unsafe code. Working on one
casing member means loading both files.

## What Changes

- `ToUpper`, `ToLower`, their invariant and ordinal forms, `ToString(Casing)`, `CopyTo(Span<char>, Casing)` and
  `TryCopyTo(Span<char>, Casing)` move to `src/Stringlet/View/Casing/`, with their runtime-specific helpers in suffixed
  files.
- `attempted-improvements/casing.md` becomes the family's `ATTEMPTS.md` and `ATTEMPTS.Framework.md`, and the index points
  there.
- `CLAUDE.md` names the new place of the casing tables it uses as an example.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `src/Stringlet/Stringlet.Transform.cs` and `src/Stringlet/Stringlet.Net11.cs` lose the moved code.
- `src/Stringlet/Internal/CasingCore.cs` and `OrdinalCasing*.cs` stay: the builders use the first, and the layout keeps
  shared helpers in `Internal/`.
- Archive after `restructure-by-member-family`.
