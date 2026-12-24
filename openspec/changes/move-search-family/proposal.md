# Move the search family to its own folder

## Why

`IndexOf`, `LastIndexOf` and `Contains` are in two files: `Stringlet.Search.cs`, which also holds `StartsWith` and
`EndsWith`, and `Stringlet.Net11.cs`, which holds their overloads for `char` with a comparison and for `Rune`. Their
past attempts share a log with delimiters and comparison. Working on one search member means loading all three.

## What Changes

- `IndexOf`, `IndexOfAny`, `LastIndexOf`, `LastIndexOfAny` and `Contains`, with every overload, move to
  `src/Stringlet/View/Search/`; members only the .NET Framework build compiles go in suffixed files.
- Their sections of `attempted-improvements/search-and-compare.md` move to the family's `ATTEMPTS.md`, and the index
  points there.
- No behavior, public API or compiled code changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

None. The move follows the `source-layout` requirements that `restructure-by-member-family` adds.

## Impact

- `src/Stringlet/Stringlet.Search.cs` keeps only `StartsWith` and `EndsWith`; `src/Stringlet/Stringlet.Net11.cs` keeps
  their overloads and those of `Split` and `Trim`.
- `Internal/` stays as it is, including the length cutoffs in `DictionaryHashing`, which the collections use too.
- Archive after `restructure-by-member-family`.
