# Tasks

## 1. Matching

- [x] 1.1 Add `RegexMatchEnumerable` (a `readonly struct` implementing `IEnumerable<Stringlet>`) with a struct
  enumerator, and `Stringlet.EnumerateMatches(Regex)` in a `Stringlet.Regex.cs` partial. Use D2 (restart the span
  search with the empty-match bump) on net8.0+ and D3 (`Match(string, beginning, length)` and `NextMatch`) below.
  Throw on a null regex when called (D5). Verify: builds for every target.
- [x] 1.2 Add `RegexSplitEnumerable`, `EnumerateSplit(Regex)`, `EnumerateSplit(Regex, int)`, `Split(Regex)` and
  `Split(Regex, int)` on top of the match enumerator (D4), including `RightToLeft` order and the `count` rules.
  Verify: builds for every target.
- [x] 1.3 Add `StringletRegexExtensions` with `IsMatch(this Regex, Stringlet)` and `Count(this Regex, Stringlet)`
  (D1): span calls on net8.0+, `Match(string, beginning, length)` below. Verify: builds for every target.

## 2. Public API and embedding

- [x] 2.1 Append the new API to `PublicAPI.Unshipped.txt` for every target. Verify: no RS0016 or RS0017 warnings in a
  Release build.
- [x] 2.2 Add `StringletRegexExtensions`, `RegexMatchEnumerable` and `RegexSplitEnumerable` to the generator tests'
  expected public types, and update the polyfill lists if anything new is needed. Verify: Stringlet.Analyzers.Tests
  and Stringlet.Embedded.IntegrationTests pass.

## 3. Tests

- [x] 3.1 Add `RegexTests` with an example for every spec scenario. Verify: pass on net48, net8.0, net10.0 and net11.0.
- [x] 3.2 Add CsCheck properties comparing `EnumerateMatches` (texts and positions relative to the view) with
  `Regex.Matches(s.ToString())`. Use random slices and a pattern set covering `\G`, `^`/`$` with and without
  `Multiline`, `\b`, lookbehind and lookahead, `x*`, `""` and alternations, under `None`, `RightToLeft`, `IgnoreCase`
  and `ExplicitCapture`. Also check `IsMatch` and `Count`, and that each match's `OriginalString` is the source.
  Verify: pass on every test target and in Stringlet.Tests.NetStandard.
- [x] 3.3 Add CsCheck properties for the split: against `Regex.EnumerateSplits` on net10.0 and later with every option
  and count, and against `Regex.Split` for capture-free left-to-right patterns on every target. Verify: pass.
- [x] 3.4 Add tests for null arguments, the null-state view, a negative count, enumerating twice, and LINQ over the
  enumerable. Verify: pass.
- [x] 3.5 Add an allocation test: a warmed-up `foreach` over `EnumerateMatches` and over `EnumerateSplit(regex)` on
  net8.0 and later allocates nothing. Verify: passes in Release.

## 4. Benchmarks and docs

- [x] 4.1 Add `RegexBenchmarks`: `regex.Matches(s.ToString())` collecting texts, `foreach` over the runtime
  `regex.EnumerateMatches(s.AsSpan())`, and `foreach` over `s.EnumerateMatches(regex)`. Add the split equivalents
  (`Regex.Split(s.ToString())`, `Regex.EnumerateSplits`, `s.EnumerateSplit(regex)`). Use a word pattern over a slice of
  about 1,000 chars. Verify: runs on .NET 10; record the restart cost against the runtime enumerator in design.md.
- [x] 4.2 Add a README section "Regular expressions" (with a TOC entry) covering the members, the whole-input rule,
  the netstandard2.0/net6.0 allocation note, why there are no pattern-string overloads, and a benchmark table.
  Verify: the snippets compile in the README snippet test.
- [x] 4.3 Run the full solution test suite in Release and `openspec validate add-regex-matching --strict`. Verify:
  everything passes.
