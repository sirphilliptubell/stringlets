# Move the comparison family to its own folder

## Why

`Stringlet.Equality.cs` has 25 runtime branches, more than any other file not moved yet except `Stringlet.Parsing.cs`
(35). It mixes .NET Framework paths, with and without unsafe code, a .NET 10 path for short text, and the shared code. The family's past attempts
share a log with the delimiter members.

## What Changes

- Equality (`Equals`, `==`, `!=`, `GetHashCode`) and ordering (`Compare`, `CompareTo`, `CompareOrdinal`) move to
  `src/Stringlet/View/Comparison/`, with their runtime-specific members in suffixed files. `Stringlet.Equality.cs`
  leaves `src/Stringlet/`.
- Their sections of `attempted-improvements/search-and-compare.md` move to the family's logs, and the index points
  there.
- The `perf-ideas` skill names the file its example is in now.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `Internal/` stays as it is: `StringletHashing`, `AsciiIgnoreCase` and `DictionaryHashing` serve the collections too.
- `InRange` and `CheckStringComparison`, which other families also use, move with this family.
- Archive after `restructure-by-member-family`.
