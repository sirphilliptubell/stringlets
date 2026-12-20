# Design

## Context

See proposal.md for why. Relevant current state:

- `EnumerateSplit` returns `SplitEnumerable`, a `readonly struct` implementing `IEnumerable<Stringlet>` with a struct
  enumerator, so `foreach` allocates nothing while LINQ still works. Regex enumeration follows the same shape.
- Instance members treat a null-state Stringlet as empty (README, "Null semantics").
- Runtime regex APIs by target:
  - **.NET 7 and later** (this package's net8.0, net10.0 and net11.0 builds) have `Regex.IsMatch`, `Count` and
    `EnumerateMatches(ReadOnlySpan<char> input, int startat)`. `EnumerateMatches` returns a `ref struct` enumerator of
    `ValueMatch` (index and length) and allocates nothing per match.
  - **.NET 9 and later** add `EnumerateSplits`, which yields `Range`s.
  - **netstandard2.0 and net6.0** have only string inputs, and `Regex.Match(string input, int beginning, int length)`
    treats that substring as the whole input: `^`, `\A` and lookbehinds stop at `beginning`.

## Goals / Non-Goals

**Goals:**
- The same matches and pieces as the runtime gives for `s.ToString()`, on every target and with every
  `RegexOptions`.
- No allocation per match on net8.0 and later, and no copy of the text on any target.

**Non-Goals:**
- Capture groups, `Replace`, and a cache of `Regex` objects built from pattern strings.

## Decisions

### D1. Matches live on Stringlet; IsMatch and Count are Regex extensions
`s.EnumerateMatches(regex)`, `s.EnumerateSplit(regex)` and `s.Split(regex)` are Stringlet instance members, next to
the existing `EnumerateSplit`. The user chose this placement.
- `regex.EnumerateMatches(s)` cannot be ours. On .NET 7+ the instance `EnumerateMatches(ReadOnlySpan<char>)`
  applies through the implicit span conversion, and an instance method always beats an extension.
- For `regex.IsMatch(s)` and `regex.Count(s)`, the same shadowing helps. `StringletRegexExtensions` declares both on
  every target. Below .NET 7 they are the only applicable methods, so the calls compile. On net8.0+ the runtime span
  overloads win with the same result, and ours are reached only when called as static methods.

### D2. net8.0+: a plain-struct enumerator that restarts the span search per match
`RegexMatchEnumerable` holds the `Regex` and the Stringlet. Its struct enumerator keeps the next start position and
whether the last match was empty. Each `MoveNext` calls `regex.EnumerateMatches(view.AsSpan(), startat)` and takes the
first match.
- After an empty match, the next search starts one char further on (one char back for `RightToLeft`). It stops if
  that passes the end. This mirrors the runtime's own bump for empty matches, so `x*` yields the same matches as
  `Regex.Matches`.
- The span passed is always the whole view, with `startat` inside it. So `^` and lookbehinds see the view's text
  before `startat` but nothing outside the view, exactly as `Regex.Matches(s.ToString())` does.
- Cost: the runtime's own enumerator also runs one single-match search, renting the regex runner, per `MoveNext`.
  Restarting should therefore cost about the same; the benchmarks check this.
- Alternative: wrap `ValueMatchEnumerator`. Rejected: it is a `ref struct`, which the user ruled out (no fields, LINQ
  or async).

### D3. netstandard2.0 and net6.0: `Regex.Match(string, beginning, length)` and `NextMatch()`
The enumerator calls `regex.Match(source, view.Start, view.Length)` on the source string, then `match.NextMatch()`.
It maps each `Match` (absolute `Index`, `Length`) to a Stringlet over the source. A null-state view uses `""`. This
allocates a `Match` per match but never copies the text. `NextMatch` keeps the substring bounds and handles empty
matches itself.

### D4. Regex split is built on the match enumeration
`RegexSplitEnumerable` walks the same match enumerator and yields the text between matches, so all targets share one
implementation, matching `Regex.EnumerateSplits`:
- Left to right, the pieces are `[previous end, match start)`, then the rest of the view.
- With `RightToLeft`, matches arrive from the end, so the pieces are produced from the end too.
- `count` limits the number of pieces (0 means no limit, negative throws `ArgumentOutOfRangeException`); the last
  piece holds the rest of the view.
- `Split(regex)` collects the pieces into an array, like the existing `Split` overloads.

Tests compare with `Regex.EnumerateSplits` on .NET 10+ (every option), and with `Regex.Split` on capture-free patterns
on earlier targets.

### D5. Null handling
A null `Regex` throws `ArgumentNullException` when the method is called, not when it is enumerated. A null-state view
is an empty input. A negative `count` throws when the method is called.

### D6. No pattern-string overloads
`Regex`'s pattern cache is internal. The static span methods that use it take no `startat`, so a stored enumerator
cannot resume a search with them. A pattern overload would have to build a `Regex` per call, which costs microseconds
of parsing, or keep a cache of its own. Callers pass a `Regex` instead, ideally a `static readonly` field or a
`[GeneratedRegex]`.

### D7. A new `regex-matching` capability
Matching, splitting, `IsMatch` and `Count` share the "view is the whole input" rule, so one capability states it once.

## Risks / Trade-offs

- [Restarting the search differs from the runtime enumerator for some construct (`\G`, `RightToLeft`, empty matches at
  the end)] → CsCheck compares every match with `Regex.Matches(s.ToString())` over random slices and a pattern set
  built around these cases. The set includes `\G`, `^`/`$` with `Multiline`, `\b`, lookarounds, `x*`, `""`, and
  `RightToLeft`, `IgnoreCase` and `ExplicitCapture`. It runs on every test target.
- [Restarting costs more than the runtime enumerator] → The benchmarks compare `foreach` over `EnumerateMatches` with
  the runtime `EnumerateMatches` on the span. If the gap matters, this decision is revisited before release.
- [Matches on netstandard2.0 and net6.0 allocate] → Documented in the README. These targets have no span regex API.

## Measured performance

`RegexBenchmarks`, .NET 10, Ryzen 7 2700X, a 1,000-char slice. The match benchmark uses `\w+`, compiled (about 200
matches). The split benchmark uses `\s*,\s*`, compiled (about 140 pieces).

| | Time | Allocated |
|---|---:|---:|
| `Word.Matches(s.ToString())` | 22.7 μs | 54,376 B |
| runtime `Word.EnumerateMatches(s.AsSpan())` (`ref struct`, index/length) | 10.1 μs | 0 B |
| `s.EnumerateMatches(Word)` | 10.8 μs | 0 B |
| `Separator.Split(s.ToString())` | 7.0 μs | 9,760 B |
| runtime `Separator.EnumerateSplits(s.AsSpan())` | 5.2 μs | 0 B |
| `s.EnumerateSplit(Separator)` | 5.5 μs | 0 B |

Restarting the search per match (D2) costs about 7% over the runtime's own enumerator for matches, and 5% for splits,
roughly 3 ns per match. D2 stands: that is the price of an enumerator usable in fields, LINQ and async code.

Found while testing: on .NET 10 and 11, the runtime's `Regex.EnumerateSplits(input, count: 1)` throws
`ArgumentOutOfRangeException` for a left-to-right regex. `Regex.Split` and the right-to-left case both give the whole
input, which is what `EnumerateSplit(regex, 1)` returns; the split property test uses that as its expected result. The
runtime's right-to-left `EnumerateSplits` yields pieces from the end, while `Regex.Split` returns them left to right;
`EnumerateSplit` follows `EnumerateSplits`.
