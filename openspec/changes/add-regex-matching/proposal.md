# Proposal

## Why

Regex is the usual next step after slicing. Today, getting matches out of a Stringlet means one of these:
- `regex.Matches(s.ToString())`, which copies the text and allocates a `Match` per match.
- On .NET 7+, `regex.EnumerateMatches(s)`, which gives index/length pairs the caller must turn back into slices. Its
  enumerator is a `ref struct`, so it can't be stored, used in LINQ, or used across an `await`.

Splitting by a regex has the same problem, and on netstandard2.0 and net6.0, `regex.IsMatch(s)` does not compile at
all, since Stringlet converts to `string` only explicitly.

## What Changes

- **`s.EnumerateMatches(Regex regex)`**: each match as a Stringlet over the same source string.
  - The result is a plain struct implementing `IEnumerable<Stringlet>`, like `EnumerateSplit`, so it works in
    `foreach`, fields, LINQ and async code.
  - It allocates nothing per match on net8.0 and later. On netstandard2.0 and net6.0 the runtime has no span regex
    API, so each match allocates a `Match`, but the text is never copied.
- **`s.EnumerateSplit(Regex regex)`**, **`s.EnumerateSplit(Regex regex, int count)`** and **`s.Split(Regex regex)`**
  / **`s.Split(Regex regex, int count)`**: the text between matches as Stringlets, the same pieces as
  `Regex.EnumerateSplits` (.NET 9+). Unlike `Regex.Split`, captured groups are not inserted.
- **`regex.IsMatch(s)`** and **`regex.Count(s)`** extension methods. They make these calls compile on netstandard2.0
  and net6.0. On net8.0 and later, the runtime's span overloads are chosen instead, with the same result.
- **Matching rules.** Matches are found as if the Stringlet were the whole input: `^`, `\A` and lookbehinds do not see
  characters outside the view. A null-state Stringlet behaves as empty, as for every other instance member. Every
  `RegexOptions` value is supported, including `RightToLeft`.

Out of scope: capture groups as Stringlets (they need a `Match` object on every target), `Replace`, overloads taking
a pattern string instead of a `Regex` (see design D6), and analyzers.

## Capabilities

### New Capabilities
- `regex-matching`: finding regex matches in a Stringlet, splitting a Stringlet by a regex, and testing or counting
  matches, with results as Stringlets over the same source string.

### Modified Capabilities

## Impact

- New code in `src/Stringlet`:
  - A `Stringlet.Regex.cs` partial.
  - `RegexMatchEnumerable` and `RegexSplitEnumerable` structs.
  - A `StringletRegexExtensions` class.
- `PublicAPI.Unshipped.txt` for every target.
- `GeneratorTests` expected public types, because the extension class is new. Stringlets.Embedded consumers get the
  new source too. `System.Text.RegularExpressions` is part of every target framework, so no new package dependency is
  needed.
- Tests (CsCheck against `Regex.Matches` and `Regex.Split` on `ToString()`), benchmarks, README.
- No breaking changes; the struct stays 16 bytes.
