# Attempted performance improvements

Performance improvements tried on .NET 10 for members where Stringlet is slower than its BCL counterpart, worst
first. Each was changed, measured with `run --quick --targets net10.0` on its own benchmark pairs, and kept only if the
quick run showed it better. Attempts that did not help are described below with their numbers, so they are not tried
again blindly.

Ratios are Stringlet time / BCL time at the 8 / 32 / 256 character lengths; `+N B` is extra allocation.

## Work list

| # | Member | Before (net10.0) | Outcome |
|---|---|---|---|
| 1 | GetLineIndex | 8: 23.81x | kept: 8: 1.3 ns (was 7.1), level (scalar loop for views starting before char 32) |
| 2 | GetLinePosition | 8: 22.97x | kept: 8: 1.5 ns (was 7.4), level (same change) |
| 3 | Split (AnyOf) | 8: 3.92x +8B | partly: 8: 1.58x (was 3.92x) from the no-separator fix; four more attempts did not help (see attempts) |
| 4 | Split | 8: 3.38x +8B | kept: 8: 0.97x (was 3.38x), no-separator case returns the single piece directly |
| 5 | ReadLines | 8: 2.88x +80B | kept earlier tonight: StringReader read without copying (3.20x at 8, 0.80x at 256) |
| 6 | ReplaceLineEndings | 8: 2.67x, 32: 1.36x, 256: 1.29x | kept: 8: 1.05x (was 2.67x), 256: 0.97x (was 1.29x); 32 still 1.34x (see attempts) |
| 7 | Split (String) | 8: 2.44x +8B | kept: 8: 1.05x (was 2.44x), same change |
| 8 | EnumerateBetween (String) | 8: 1.81x | not improved: fixed ~20 ns in MoveNext not found yet (see attempts) |
| 9 | ReadLinesAsync | 8: 1.81x +24B | kept earlier tonight: hand-written async enumerator + StringReader path (1.81x at 8, 0.68x at 256) |
| 10 | Split (Regex) | 8: 1.77x | kept: 8: 0.82x (was 1.84x in the same quick run), 32 and 256 unchanged |
| 11 | ToUpper | 8: 1.75x, 32: 1.58x, 256: 1.48x | kept: ASCII path; 8/32/256 about 1.2x (committed code in the same session: 1.56/1.66/1.53x) |
| 12 | ToUpperInvariant | 8: 1.72x, 32: 1.56x, 256: 1.44x | kept: same change; about 1.2-1.5x at 8, 1.2-1.4x at 32 and 256 |
| 13 | ToLowerInvariant | 8: 1.71x, 32: 1.63x, 256: 1.39x | kept: same change; 1.33/1.17/1.16x (same-session baseline 1.73/1.54/1.40x) |
| 14 | ToLower | 8: 1.69x, 32: 1.50x, 256: 1.35x | kept: same change; about 1.15-1.2x |
| 15 | EnumerateBetween (IgnoreCase) | 8: 1.60x | not improved: same cause as item 8 (see attempts) |
| 16 | ToLower (NonAscii) | 256: 1.50x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 17 | ToLowerOrdinal | 8: 1.50x, 32: 1.35x | not improved: ASCII path was slower (see attempts) |
| 18 | EnumerateSplit | 8: 1.49x | not changed: fixed enumerator cost, needs an API decision (see attempts) |
| 19 | ToUpperOrdinal | 8: 1.49x, 32: 1.25x, 256: 1.21x | not improved: ASCII path was slower (see attempts) |
| 20 | Join | 8: 1.45x, 32: 1.48x | not improved (see attempts; one idea needs a decision) |
| 21 | Replace (String) | 8: 1.43x, 32: 1.41x, 256: 1.24x | kept: 0.73/0.87/0.72x (same-session baseline 1.41/1.37/1.24x) |
| 22 | Equals (IgnoreCase) | 8: 1.41x | not improved; level in the same-session baseline (see attempts) |
| 23 | ToUpper (NonAscii) | 8: 1.16x, 32: 1.37x, 256: 1.40x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 24 | Format | 8: 1.23x +40B, 32: 1.32x +88B, 256: 1.40x +536B | not changed: needs a span composite-format parser (see attempts) |
| 25 | Replace (IgnoreCase) | 256: 1.34x | kept: 0.82/0.98/0.83x (same-session baseline 1.06/1.20/1.29x) |
| 26 | EnumerateRunes | 8: 1.34x, 32: 1.15x | not improved: fixed ~3.5 ns at 8, level from 32 (see attempts) |
| 27 | EncodeToUtf8 | 8: 1.32x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 28 | ToString (Casing) | 8: 1.31x | not improved (see attempts) |
| 29 | ToLowerInvariant (NonAscii) | 8: 1.31x, 32: 1.27x, 256: 1.22x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 30 | Replace | 32: 1.29x, 256: 1.19x | not improved; the same-session baseline was 1.11/1.17/1.19x (see attempts) |
| 31 | Normalize | 256: 1.29x | not changed: ASCII view check, 1.07-1.09x at 256 in the same session |
| 32 | EncodeToUtf8 (NonAscii) | 32: 1.25x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 33 | IsNormalized (NonAscii) | 8: 1.10x +40B, 32: 1.25x +88B, 256: 1.20x +536B | kept: no longer allocates (+40/+88/+536 B gone), time level (1.07/1.04/1.14x) |
| 34 | Compare (IgnoreCase) | 8: 1.24x | not changed: ~3 ns of dispatch (see attempts) |
| 35 | LastIndexOf (String) | 32: 1.24x, 256: 1.14x | kept: 0.84/0.83/0.91x (same-session baseline 1.19/1.22/1.11x) |
| 36 | PadRight | 8: 1.24x | not improved: the same change measured no better (see attempts) |
| 37 | ToUpperInvariant (NonAscii) | 8: 1.17x, 256: 1.23x | tried with items 11-14; buffer path kept, no gain found (see the casing attempts) |
| 38 | EnumerateSplit (String) | 8: 1.23x | not changed: fixed enumerator cost, needs an API decision (see attempts) |
| 39 | PadLeft | 8: 1.21x | kept: about 1.0x at 8 and 32 (same-session baseline 1.14-1.33x / 1.18-1.52x) |
| 40 | Concat | 8: 1.20x | not changed: already the BCL call; AsSpan checks (see Join) |
| 41 | ToUtf8Bytes | 32: 1.16x | not changed: ~2 ns wrapper cost; TryGetBytes conflicts with the spec (see attempts) |
| 42 | EnumerateLines | 32: 1.15x | not changed: same per-line search as the BCL; view slicing (see attempts) |
| 43 | ToLowerOrdinal (NonAscii) | 8: 1.14x | not improved: ASCII path was slower (see attempts) |
| 44 | Normalize (NonAscii) | 8: 1.12x +40B, 32: 1.07x +88B, 256: 1.13x +536B | not improved: span normalization is 3-4x slower (see attempts) |

## Attempts

### Split(char[]) at 8 characters (item 3)

**Goal:** `Split(params char[])` with two separators on an 8-character view, 1.58x string (30 ns against 19 ns) after the
no-separator fix. `Split(char)` on the same lengths is level, so the gap is specific to the several-separator path.

**Tried, each measured with a quick run of `Split_AnyOf_*` on net10.0 (8 / 32 / 256 characters):**

1. *Call `SplitArray.TryBuild` directly from `Split(params char[])`*, as `Split(char)` does, instead of building a
   `SplitEnumerable` and calling its `ToArray`: 29.8 ns at 8 (was 30.2). Within noise.
2. *A scalar loop in `CollectAnyChar` when fewer than 16 characters remain* (compare each character with the two or
   three separators instead of one `IndexOfAny` call per piece): 34.2 ns at 8, slower.
3. *A `Vector128` pass in `CollectAnyChar` for 8 to 15 characters*, matching the one `CollectChar` has: 30.0 ns at 8,
   no change. So the per-piece `IndexOfAny` calls are not the cost.
4. *1 and 3 together:* 28.6 ns at 8, 0.91x at 32, 0.63x at 256. About 1.5 ns, within the run-to-run spread, for ~25
   lines of code: not kept.

**Correction (later):** the 8-character text is `"ddnegsni"`, with no separator, so the case is one search and one
piece; the three-pieces idea below is wrong. See "Split(char[]): no-separator check" further down.

**Not yet found:** where the remaining ~10 ns goes. The text has two adjacent separators (", ") and so three pieces,
one of them empty, against two pieces in the `Split(char)` benchmark; per-piece cost (a 16-byte `Stringlet` per
element) may be the difference rather than the search. A next step would be a BenchmarkDotNet micro-benchmark of
`TryBuild` alone with the same input, rather than a `Func`-based probe, whose delegate overhead hid the differences.

### ReplaceLineEndings (item 6)

**Goal:** 2.67x at 8, 1.36x at 32, 1.29x at 256 on net10.0. The 8-character input holds no line ending, so that case
is only the "nothing to replace" check.

**Kept:**
- The body that writes the result moved to its own method. The front method searches once and returns this view;
  the writer's `stackalloc` and `finally` block no longer set up a costly frame for text with nothing to replace.
  8 characters: 6.4 ns, level with string (was 15.6 ns).
- One vectorized pass collects the line endings from comparison bitmasks (`\n \f \r`, NEL, and LS/PS through one
  masked compare), instead of a `SearchValues` search call per line ending. 256 characters: 0.97x (was 1.29x).
- What the replacement makes skippable (the replacement as a single character, whether it is CRLF) is worked out once
  per call, not on every line ending.

**Tried, not kept:**
- A smaller stack buffer (8 ints instead of 32), to test whether zeroing it costs much: 14.9 ns against 15.6 at 8, no
  real difference. The library cannot use `[SkipLocalsInit]`, which needs `AllowUnsafeBlocks` (off because
  Stringlets.Embedded compiles this source into its users' projects). That is a decision for the maintainer, and would
  affect every `stackalloc` (58 of them).
- An inlined `ContainsAny(NewLineSearch)` check at the top, before the method split: 13.0 ns at 8 (was 15.6). The
  split above did better, so this was replaced.

**Still open:** 32 characters at 1.34x (94 ns against 70). The text is exactly one 256-bit vector with four line
endings, two of them `\r\n` that are skipped. Not yet measured piece by piece.

### EnumerateBetween with string delimiters (items 8 and 15)

**Goal:** `EnumerateBetween("{{", "}}")` 1.81x and the OrdinalIgnoreCase form 1.60x at 8 characters; the `char` form
is level. The 8-character input (`"{{ddnegs"`) has a left delimiter and no right one, so both sides do two searches.

**Measured with a probe** (net10.0, 50 M calls of a `NoInlining` method each, Stopwatch; absolute numbers include
~2 ns of loop and delegate overhead):

| Case | Time |
|---|---|
| `foreach` over `EnumerateBetween('[', ']')` on `"[ddnegsn"` | 21 ns |
| `foreach` over `EnumerateBetween("{{", "}}")` on `"{{ddnegs"` | 44 ns |
| one `MoveNext` on that enumerator | 44 ns |
| constructing the enumerable and calling `GetEnumerator` | 3 ns |
| `TryBetween("{{", "}}")`, the same two searches | 20 ns |
| the two span `IndexOf` calls alone (literal or field needles) | 20 ns |
| no left delimiter: `MoveNext` / `TryBetween` / one `IndexOf` | 33 / 14 / 11 ns |

So `MoveNext` with string delimiters has a fixed ~20 ns that `TryBetween` doesn't, and it is not in the searches. The
JIT output for the string path (`TryBetweenFrom` inlined into its caller) is tight: two `SpanHelpers.IndexOf` calls
and one checked write barrier for the result.

**Tried, not kept:**
1. Searching through spans directly (`AsSpan().Slice(start).IndexOf(...)`) instead of `SliceUnchecked(start)
   .FindOrdinal(...)`: quick run 31.9 ns against 33.8 at 8, within noise.
2. Moving each delimiter kind's search into its own method (`NextChars`, `NextStrings`), so `MoveNext` does not
   inline both: no change with only the string path out of line. With both out of line, the string path went from 43
   to 40 ns, but the `char` path went from 21 to 24 ns.

3. `AggressiveInlining` on `EnumerateBetween(Stringlet, Stringlet[, StringComparison])` and `GetEnumerator`, to
   test whether copying the 80-byte structs (three object references each, so checked write barriers) is the cost:
   41 ns against 43, no real change. The JIT output already showed the construction inlined into the caller.

**Still open:** where the fixed 20 ns goes. Unexamined so far: the code of `MoveNext` itself (480 bytes at Tier1), and
whether the 80-byte `BetweenEnumerator`, which carries three object references (source, left, right) and so takes
checked write barriers when copied, costs more than it looks. A next step would be a smaller enumerator for string
delimiters, holding only the source, the two delimiters and the position.

### Split(Regex) (item 10)

**Goal:** 1.77x at 8 characters. The input has no match, so the cost was renting a 16-element pooled array (and
clearing it on return) to hold one piece.

**Kept:** `ToArray` takes the first match before renting anything, and returns the whole view as a one-element array
when there is none, or when `count` is 1. Quick run: 8 characters 0.82x (the committed code read 1.84x in the same
session), 32 and 256 unchanged.

**Tried, not kept:** the pieces' bounds on the stack (`IntBuffer`, 16 pieces before it rents) and an exact-size array
for every input, removing the pooled `Stringlet[]`: 1.35x at 8, 0.89x at 32, 0.91x at 256, against 1.84x / 0.90x /
0.86x for the committed code. The early return does better at 8 and is simpler.

**Measuring note:** on this pair, quick runs read 32 and 256 characters at about 0.9x where the stored full run says
0.71x and 0.62x, for the same code. Comparing a quick run with the stored ratio made both attempts look like
regressions at first; compare against a quick run of the committed code instead (`git stash`, run, `git stash pop`).

### Culture and invariant ToUpper/ToLower (items 11 to 14; the NonAscii variants, items 16, 23, 29, 37)

**Goal:** about 1.5-1.75x at every length for ASCII text. The conversion went through a scratch buffer: convert,
compare with the source, then copy into a new string. Three passes, plus zeroing a 256-character stack buffer
(the library has no `SkipLocalsInit`).

**Kept:** on .NET 8+, ASCII text (`Ascii.IsValid`) changes exactly when it holds a letter of the other case, in every
culture. The Turkish mappings of `I` and `i` are within those ranges, so the check stays exact. So test that
(`ContainsAnyInRange`), and convert straight into the result string when it holds one. Quick runs against the
committed code in the same session: `ToLowerInvariant` 1.73/1.54/1.40x → 1.33/1.17/1.16x, `ToUpper` 1.56/1.66/1.53x →
1.21/1.18/1.17x (8/32/256). Non-ASCII text keeps the buffer path, within a few ns of before (the extra `IsValid`
scan). A test generator of ASCII text with `I`/`i` now runs against Invariant, en-US, tr-TR and el-GR.

**Tried, not kept** (all quick runs, compared with the committed code in the same session):
1. *A stack buffer sized to the view* (`stackalloc char[_length]` instead of 256): faster at 8 and 32 (1.73x → 1.37x),
   but together with the ASCII path the non-ASCII cases at 256 lost 30-50 ns. A variable-size `stackalloc` seems to be
   zeroed more slowly than a constant one.
2. *Two constant sizes* (32, else 256): did not remove the non-ASCII loss at 256.
3. *Non-ASCII text whose ASCII start holds a letter of the other case converted directly too* (it certainly changes,
   so the buffer's comparison isn't needed): better at 8, worse at 32 and 256 in two alternating runs (e.g.
   `ToUpperInvariant` NonAscii at 256: 1.40-1.74x against 1.16-1.20x). The two extra scans cost more than the copy saves.
4. *The buffer path moved into its own method*, so the ASCII path's frame carries no stack buffer or `finally`:
   unexpectedly made the ASCII path slower (34 ns against 24 at 8 characters, reproduced). Not understood; the
   version kept has both paths in one method.

### ToUpperOrdinal / ToLowerOrdinal (items 17, 19, 43)

**Goal:** 1.5x at 8 characters, 1.25-1.35x at 32 (against `ToUpperInvariant`/`ToLowerInvariant`).

**Tried, not kept:** the ASCII path from the culture casing above, with `Ascii.ToUpper`/`Ascii.ToLower` writing
straight into the result (`Ascii.IsValid`, then `ContainsAnyInRange`). Worse in almost every case against the
committed code in the same session: `ToLowerOrdinal` 1.48/1.50/1.33x against 1.33/1.30/0.98x, `ToUpperOrdinal` NonAscii
at 8: 1.19x against 0.88x. The current scan to the first change followed by `OrdinalCasing.Change` is already cheaper
than two vectorized passes plus `Ascii`'s conversion. In the same-session baseline the ordinal members are closer to
string than the stored run says (1.33-1.39x at 8, 0.98-1.16x at 256): the remaining gap is a few ns of fixed cost.

### Join (item 20)

**Goal:** 1.45x at 8, 1.48x at 32: four parts joined with `", "`, about 13 ns more than `string.Join`.

**Tried, not kept:** `StringFactory.AllocateForFill` allocating with `new string('\0', n)` (the runtime skips the fill
for `'\0'`) instead of `string.Create` with an empty delegate: 1.52/1.59/1.35x against 1.47/1.49/1.28x for the committed
code in the same session, no gain. That helper is used by six members, so the result applies to them too.

**Not tried, needs a decision:** each part's `AsSpan()` checks `_start` and `_length` against its string. An unchecked
span (`MemoryMarshal.CreateReadOnlySpan` over `Unsafe.Add`) would remove that from every member, but a torn `Stringlet`
(a 16-byte struct read while another thread writes it) would then read outside its string instead of throwing.
`Memory<T>.Span` keeps its check for the same reason.

### Replace(string, string) with a one-character old value (item 21)

**Kept:** when the old value is one character, all its positions are collected in one vectorized pass
(`SplitArray.CollectChar`, as `Split` does) instead of one `IndexOf` call per match, after a plain `IndexOf` check so
text without a match returns at once. Quick run against the committed code in the same session: 0.73/0.87/0.72x
(was 1.41/1.37/1.24x) at 8/32/256. Without that first check, text with no match went from 8.8 to 21 ns, paying for
the collector's stack buffer and `finally` block. Adds a differential test over long, match-dense text.

### Replace(char, char) (item 30)

**Tried, not kept:** copying with `new string(span)` and then replacing in place in the new string (no `string.Create`
delegate): 1.27/1.67/1.54x against 1.11/1.17/1.19x for the committed code in the same session. The current code
(search, then copy the prefix and `Replace` the rest straight into the result) is already close to string, and in
this session's baseline it was level at 8 and 256 and within 1.2x at 32.

### Equals and Compare with OrdinalIgnoreCase (items 22, 34)

**Tried, not kept:** an explicit `OrdinalIgnoreCase` case in `EqualsCore`, checking the lengths first and passing a
constant comparison to the span `Equals`. No gain: `Equals` at 8 read 1.28x against 0.88x for the committed code in
the same session (a ~3 ns difference either way, at the edge of noise). The same session read the committed `Equals`
as level at 8, 32 and 256, so item 22 may not be a real gap. `Compare` reads 1.24-1.28x at 8 in both runs: one
`switch` in `MemoryExtensions.CompareTo` more than `string.Compare`, about 3 ns. Not changed.

### IsNormalized and Normalize (items 31, 33, 44)

**Kept:** on .NET 10+, `IsNormalized` on non-ASCII text checks the span (`MemoryExtensions.IsNormalized`, new in
.NET 10) instead of copying the view to a string first. The extra allocation (+40/+88/+536 B) is gone. Time is level:
1.07/1.04/1.14x against 1.11/1.10/1.10x for the committed code in the same session.

**Tried, not kept:** `Normalize` on .NET 10+ through the span APIs (`IsNormalized`, then `GetNormalizedLength` and
`TryNormalize` into the result). This removes the copy, but the span normalization is much slower than
`string.Normalize`: 405/692/1303 ns against 154/185/467 ns at 8/32/256. `Normalize` keeps copying to a string. Item
31 (ASCII text at 256, 1.29x stored) read 1.07-1.09x in this session and was not changed.

### Format (item 24)

**Not changed:** `Format` copies a view that is not its whole string, because `string.Format` takes only a `string`
(or a `CompositeFormat`, parsed beforehand). Hence the extra allocation and time. Removing it needs a composite-format
parser over a span, feeding `DefaultInterpolatedStringHandler`, that matches `string.Format` exactly (escapes,
alignment, format strings, `ICustomFormatter`, error cases). Too large and too risky for an unattended change.

### Replace(string, string, OrdinalIgnoreCase) with a one-character old value (item 25)

**Kept:** on .NET 8+, an ASCII old character in ASCII-only text matches exactly its two ASCII cases. Both are
collected in one vectorized pass (`SplitArray.CollectEitherChar`) and replaced as in item 21. Text with any non-ASCII
character keeps the general ignore-case search, since characters such as U+017F may meet an ASCII letter under
ordinal casing. Quick run against the committed code in the same session: 0.82/0.98/0.83x (was 1.06/1.20/1.29x).
Adds a differential test with ASCII text and with U+017F, U+0131 and U+212A.

### EnumerateRunes (item 26)

**Tried, not kept:** creating each BMP `Rune` without the constructor's second surrogate check (reinterpreting the
`uint`): 1.36/1.12/0.98x against 1.36/1.08/0.97x for the committed code, no change. The gap is a fixed ~3.5 ns at 8
characters; from 32 on the per-rune cost matches string's.

### EncodeToUtf8 and ToUtf8Bytes (items 27, 32, 41)

**Not changed:** both call `Encoding.UTF8.GetBytes` like the string side; the ~2 ns more at 8 characters is the
"always fits" check and the wrapper. `Encoding.TryGetBytes` (.NET 8+) would fold the check into the call, but it can
write part of the destination before failing, and spec `utf8-output` requires the destination unchanged when it is
too short.

### ToString(Casing) (item 28)

**Tried, not kept:** the ASCII path of items 11-14 for the culture-based casings: 1.19/1.02/0.53x against
1.24/0.95/0.51x for the committed code in the same session, within noise. The string side here is `Substring` plus
`ToUpperInvariant`, two allocations, and in this session's baseline the gap was a few ns at 8 only.

### PadLeft and PadRight (items 36, 39)

**Kept for PadLeft:** writing the result through `StringFactory.AllocateForFill` (no state struct) instead of
`string.Create` with a 24-byte state. Two alternating rounds of quick runs: 1.01-1.04x at 8 and 0.85-1.03x at 32,
against 1.14-1.33x and 1.18-1.52x for the committed code; 256 unchanged.

**Not kept for PadRight:** the same change measured no better in two alternating rounds (1.16-1.22x against
0.98-1.05x at 8). In those rounds the committed `PadRight` was level anyway.

### Concat (item 40)

**Not changed:** `Concat` of two views already calls `string.Concat(ReadOnlySpan<char>, ReadOnlySpan<char>)`. The
~2.5 ns over string at 8 characters is the two bounds-checked `AsSpan()` calls: the unchecked-span decision noted
under Join.

### LastIndexOf(string, Ordinal) (item 35)

**Kept:** `LastIndexOf(value, StringComparison.Ordinal)` over a non-empty view for a non-empty value is
`span.LastIndexOf` directly, instead of going through `CompareInfo.LastIndexOf` with `CompareOptions.Ordinal`. The
empty cases keep string's fix-ups. Quick run against the committed code in the same session: 0.84/0.83/0.91x (was
1.19/1.22/1.11x).

### EnumerateSplit and EnumerateLines (items 18, 38, 42)

**Not changed.** Quick run of the committed code in this session:
- EnumerateSplit: 1.25/0.64/0.36x.
- EnumerateSplit(string): 1.12/0.91/0.57x.
- EnumerateLines: 1.16/1.16/1.06x.

At 8 characters each input is one piece without a separator. What remains is the fixed cost of building and copying
the enumerator. `SplitEnumerator` serves every separator kind, so its fields total about 100 bytes. Shrinking it
would mean a separate public enumerator type per mode, which changes the return type of `EnumerateSplit`: an API
decision, the same as noted for EnumerateBetween.

`LineEnumerator` makes the same `IndexOfAny(SearchValues)` call per line as `MemoryExtensions.EnumerateLines`. The
remaining ~15% is slicing a three-field view instead of a two-field span, which has no cheaper form.


## Second loop: .NET 8, and size thresholds (ADR 0005)

Work list from the net8.0 results recorded at 4fec528, plus the members slow only at short lengths on net8.0 and
net10.0. Each entry gives the quick-run numbers against the committed code in the same session.

### GetLineIndex and GetLinePosition at 32 on .NET 8 (regression from item 1)

**Kept.** Three changes:
- `GetLineIndex` has its own count-only path instead of `GetLinePosition().LineIndex`. On .NET 8 a returned
  `(int, int)` is written as two 4-byte stores and read back as one 8-byte load, which stalls store forwarding. That
  cost ~8 ns even when the view starts at 0. A probe measured 10.5 ns against 1.1 ns.
- The scalar loops read a span, so the bounds check runs once instead of per character.
- Each member has its own threshold for each runtime, from single-step sweeps of scalar against vectorized at a given
  start (scalar below):

  | | .NET 8 | .NET 10 |
  |---|---|---|
  | GetLineIndex (Contains + Count) | 25 | 8 |
  | GetLinePosition (Contains + Count + LastIndexOf) | 41 | 15 |

  Example of the .NET 8 GetLineIndex sweep: at 24, scalar 13.0-13.6 ns against vector 14.6-15.5 ns; at 25, scalar
  13.5-13.9 ns against vector 12.3 ns. On .NET 10, GetLinePosition's vector time jumps from 8 to 12.8 ns at 16;
  from 16 to 19 the two are within 0.5 ns.

Quick run against the committed code:

| | Committed code | Now |
|---|---|---|
| GetLineIndex at 8, .NET 8 | 8.3 ns | 1.2 ns |
| GetLineIndex at 32, .NET 8 | 1.65x | 0.73x |
| GetLineIndex at 32, .NET 10 | 0.89x | 0.53x |
| GetLinePosition at 32, .NET 8 | 1.64x | 1.14x |
| GetLinePosition at 32, .NET 10 | 0.78x | 0.74x |

The 256 cases are unchanged or faster. The property test now also checks `GetLineIndex`.

### Culture casing of non-ASCII text on .NET 8 (regression from items 11-14)

**Kept:** check for an ASCII letter of the other case first. If there is one, the text changes in every culture,
whatever else it holds, so convert straight into the result. Only text without one goes on: ASCII-only text is
returned unchanged, and anything else takes the scratch-buffer path. The previous order scanned the whole text with
`Ascii.IsValid` first, which non-ASCII text failed at its end. Two alternating rounds, against the committed code:

| (absolute times; string's own times varied too much between runs for ratios) | Committed code | Now |
|---|---|---|
| ToUpperInvariant (NonAscii) at 256, .NET 8 | 137-151 ns | 105-122 ns |
| ToLowerInvariant (NonAscii) at 256, .NET 10 | 120-150 ns | 87-90 ns |
| ToUpperInvariant at 8, .NET 8 | 1.66x | 1.30x |
| ToLower at 256, .NET 10 | 1.19x | 1.02x |

**Tried, not kept:** moving the scratch-buffer path into a method of its own, so the ASCII path doesn't set up the
stack buffer. Within noise on .NET 8 and worse on .NET 10.

### CompareOrdinal (.NET 8: 1.91x at 8, 1.83x at 32)

**Kept on .NET 10:** up to 32 common characters, compare four characters at a time as one 64-bit value (as
`string.CompareOrdinal`'s own helper does) instead of `SequenceCompareTo`.
- Single-step sweep, 4-at-a-time against span: it wins at every length up to 32 on .NET 10 (at 32: 6.6 against
  10.0 ns), and the span compare wins from 33.
- Quick run against the committed code: 0.72/0.82/0.76x (was 1.02/0.93/0.77x).

**Not kept on .NET 8:**
- In the probe it matched string's helper up to 32 (at 8: 5.8 ns against span's 8.6). In BenchmarkDotNet, 8 went
  from 1.67-1.81x to 1.15x.
- But 256, which never takes the new path, went from 20-21 ns to 24.5-25.8 ns in four runs out of four.
- Marking the short path `NoInlining` lost the gain at 8 (1.42x) and left 256 at 25 ns.
- A probe of the public method showed no 256 difference (23.0 against 22.2 ns), so the cause wasn't found.
- What remains on .NET 8 is a fixed ~4 ns: passing two 16-byte views and building two checked spans, against
  string's two references.

### ToUtf8Bytes (.NET 8: 1.59x at 8, 1.52x at 32)

**Kept (.NET 8+):** ASCII text is checked with `Ascii.IsValid` and narrowed with `Ascii.FromUtf16` into an
exact-size array, skipping `Encoding`'s virtual calls and fallback setup. Other text keeps
`Encoding.UTF8.GetByteCount` plus `GetBytes`. Two rounds against the committed code:

| | Committed code | Now |
|---|---|---|
| .NET 8 | 1.45-1.51 / 1.54-1.56 / 0.95-1.01x | 0.93-0.95 / 0.90-0.93 / 0.58-0.62x |
| .NET 10 | 1.34-1.37 / 1.34-1.40 / 0.82-0.94x | 0.78-0.82 / 0.74-0.89 / 0.58-0.62x |

**Tried, not kept:** allocating arrays under 2 KB with `new byte[]` instead of `GC.AllocateUninitializedArray`, which
falls back to that size anyway. Slightly worse in two rounds on both runtimes.

### EncodeToUtf8 / TryEncodeToUtf8 (.NET 10: 1.32x at 8)

**Tried, not kept:** the ToUtf8Bytes ASCII path, run only when the text is all ASCII and fits (so a too-short
destination is never written). Worse in two rounds on both runtimes, for ASCII and non-ASCII text alike. On .NET 8,
for example, 1.15-1.22x against 1.04x at 8; non-ASCII 1.63-1.73x against 1.02-1.03x. Unlike ToUtf8Bytes, which
counts first and then encodes, this path is already one `Encoding.UTF8.GetBytes` call, so the extra `IsValid` scan
only adds work.

### IndexOf / Contains with a StringComparison (.NET 8: 1.45x at 32 ignore-case, 1.28x ordinal)

**Kept:** `IndexOf(Stringlet, StringComparison)` is an inlined front that calls the span search directly for
`Ordinal` and `OrdinalIgnoreCase` over the whole view, and passes other comparisons to the general overload. Inlined,
the 16-byte views are not copied to pass them (Windows x64 passes larger structs through a copy), and the general
overload's range checks are skipped.

Two rounds against the committed code on .NET 8:

| | Committed code | Now |
|---|---|---|
| IndexOf (IgnoreCase) | 1.20-1.22 / 1.39-1.77 / 1.16-1.17x | 1.01-1.03 / 1.01-1.04 / 1.01-1.04x |
| IndexOf (String) | 1.21-1.27 / 1.24-1.28 / 1.09-1.16x | 1.02-1.03 / 0.84-1.05 / 0.92-1.07x |
| Contains (IgnoreCase) | 1.03-1.30 / 1.43-1.46 / 1.12-1.13x | 1.01-1.04 / 1.07-1.19 / 1.03-1.07x |

.NET 10 is level.

**Tried, not kept:** `AggressiveInlining` on `Contains(Stringlet)`, which is already one span call. Unchanged on .NET 8
(1.17-1.22x).

### Replace(char, char) (.NET 8: 1.70x at 8; .NET 10: 1.37x at 8)

At 8 characters the text holds no space, so both sides search and return the original. **Kept on .NET 10:**
`Replace` only searches; building the result is a method of its own, written in place with `AllocateForFill`
instead of `string.Create` and its state. Two rounds against the committed code: 0.99-1.05 / 1.12-1.19 /
1.12-1.18x (was 1.33-1.39 / 1.13-1.53 / 1.17-1.41x).

**Not kept on .NET 8:**
- The same split brought 8 to 1.06-1.15x (from 1.51-1.61x).
- But it made replacing slower in three alternating rounds: 1.30-1.31x against 1.09-1.14x at 32, and 1.24-1.79x
  against 0.94-1.10x at 256.
- With `AllocateForFill` as well, 32 was 1.46-1.55x.

### Concat (.NET 8: 1.40x at 8, 1.36x at 32)

**Tried, not kept:** `AggressiveInlining` on `Concat(Stringlet, Stringlet)`, so the views aren't copied to pass
them. Two rounds were within noise on both runtimes: on .NET 8, 1.31-1.47x against 1.32-1.64x at 8, and
1.33x against 1.15-1.17x at 32.

### The char enumerator (.NET 8: 1.72x at 32)

**Not tried:** `foreach` over a `string` compiles to an indexed loop whose bounds checks the JIT removes. Ours reads
`_value[_index]` with a check on each `Current`. Removing the check means an unchecked read, which a torn enumerator
(or `Current` before `MoveNext`) would turn into a read outside the string. ADR 0004 rules that out, as it does for
`AsSpan`. .NET 10 is level.

### EnumerateSplit(char) (.NET 8: 1.88x at 8; .NET 10: 1.49x at 8)

**Kept:** when fewer than `ShortSeparatorScan` characters are left to search, the direct path scans for the
separator with a scalar loop instead of `IndexOf`. Swept one length at a time, scalar against `IndexOf(char)` on text
without the separator: the scalar loop wins below 10 characters on .NET 8 and below 8 on .NET 10. Two rounds against
the committed code: .NET 8 at 32 went to 66.4 ns from 70.8-72.0 ns; 8 and 256, and all of .NET 10, are level. A first
guess of 16 measured about the same, within noise.

**Still open:** .NET 8 at 8 is 45 ns against string's 24 ns for a single piece. The search is ~2 ns of that; the rest
is building and copying the ~100-byte enumerator (see items 18/38).

**Kept, the rest of .NET 8's gap at 8:** the .NET 8 JIT didn't inline `SplitEnumerator`'s nine-argument constructor.
`foreach` built the enumerator in a temporary, copied it (112 bytes) into its own local, and zeroed a 288-byte frame.
`AggressiveInlining` on the constructor and `GetEnumerator` builds it in place. Two rounds: .NET 8 at 8, 30.6-31.7 ns
against 43.8-45.0 ns (1.24-1.26x, was 1.71-1.88x); at 32, 50.7-50.9 ns against 65.8-66.3 ns. .NET 10 is level.

### EnumerateBetween (.NET 8: 1.54x / 1.82x at 8 with a string delimiter / ignoring case; .NET 10: 1.81x / 1.60x)

**Tried, not kept:** the same in-place construction as `SplitEnumerator` (`AggressiveInlining` on the constructor
and `GetEnumerator`). Two rounds were within noise of the committed code on both runtimes, every case (.NET 8 at 8
ignoring case: 53.4-55.9 against 57.3-63.2 ns; with a string delimiter: 50.3-51.5 against 49.7-53.0 ns). Unlike
split, the gap at 8 is not the enumerator copy.

### Invariant casing (.NET 8: ToLowerInvariant 1.52x at 32, 1.24-1.39x at 256)

**Kept on .NET 8:** when the text changes and the culture is the invariant one, `System.Text.Ascii.ToUpper/ToLower`
converts the ASCII run in one pass, and the culture converts the rest from the first non-ASCII character. Two rounds
against the committed code: ToLowerInvariant 36.1-39.4 ns at 32 against 44.9-45.6 ns, 81.7-87.5 ns at 256 against
99.9-104.5 ns. ToUpperInvariant is level. At 8 both are level; the remaining ~9 ns there is the search for a letter to
change plus `string.Create`'s state.

**Not used on .NET 10:** its own conversion is as fast, and the extra check cost about 1 ns at 8.

### Insert (.NET 8: 1.33x at 8, 1.25x at 32)

**Tried, not kept:** allocating the result with `AllocateForFill` and copying the three parts, instead of
`string.Concat` over three spans. Two rounds: .NET 8 level with the committed code (23.7-24.9 against 23.8-23.9 ns
at 8); .NET 10 about 1 ns slower at 8 and 32.

### PadLeft / PadRight

**Not tried:** measured level on both runtimes (within 2-5 ns of string at every length).

### EnumerateRunes (.NET 8: 1.27x at 8; .NET 10: 1.34x at 8)

**Tried, not kept:** `AggressiveInlining` on `EnumerateRunes` and the enumerator's constructor, so the view isn't
copied to pass it. Two rounds were within noise of the committed code on both runtimes (.NET 8 at 8: 13.2-13.3 against
13.7-14.1 ns; .NET 10: 13.6-14.0 against 13.4-13.5 ns). 32 and 256 are level or faster already.

### `[SkipLocalsInit]` (ADR 0004)

**Kept:** `STRINGLET_UNSAFE` in the package, opt-in for Embedded (`StringletAllowUnsafe`, STRINGLET105 without
`AllowUnsafeBlocks`), and `[SkipLocalsInit]` on the five types with `stackalloc` buffers. Two rounds on members with
large buffers: Replace(string) at 256 was faster in all four comparisons (.NET 8: 508-523 against 536-544 ns;
.NET 10: 500-513 against 530-536 ns). Split and non-ASCII casing were within noise; casing at 256 on .NET 8 looked
slower in two rounds, and three more rounds showed that as noise (baseline 101-146 ns, change 107-129 ns). The gain
is small: the 512-byte buffers cost less to zero than the work done in them.

Not affected: the 288-byte zeroing in a `foreach` over `EnumerateSplit` on .NET 8. That is in the caller's frame, and
it zeroes the enumerator's object references, which the runtime always clears.

### EnumerateBetween with string delimiters, from the perf-ideas agent

A fresh agent read the code and past attempts and ranked seven ideas. Its leading diagnosis of the fixed cost: the
delimiter views are copied by value several times per call, and each copy reads 16 bytes back that were written as
three narrow stores (a store-forwarding stall); and with no match, `MoveNext` writes a result through `out _current`
and then clears it.

**Kept on .NET 10 (ideas 1 and 2):** the delimiters travel by reference (`in`) into `FindBetween`, a core that returns
positions, and `MoveNext` writes `_current` once. Two rounds against the committed code:
- string delimiter: 29.2-29.3 ns at 8 against 33.2-33.3 (1.63x, was 1.83x); 68.2-68.3 at 32 against 77.1-78.3;
  413.9-414.3 at 256 against 443.3-455.3.
- ignoring case: 28.7-34.1 ns at 8 against 33.3-35.7; 70.1-73.3 at 32 against 75.6-85.7; 478.7-526.2 at 256 against
  557.3-576.6.
- Between (String / IgnoreCase), which shares the core: level.

**Not kept on .NET 8:** ignoring case got faster at 8 (50.5-50.7 against 56.8-60.1 ns) but slower at 32 (128.8-131.3
against 119.1-119.3) and 256 (719.8-749.2 against 631.3-650.5). With the old `MoveNext` and only the by-reference
core, 32 and 256 were still slower (134.1-142.0 and 713.3-740.6), and 8 lost its gain. So the .NET 8 slowdown is in
the by-reference searches; why was not found.

**Still open:** the remaining gap at 8 (.NET 10 string delimiter 1.63x, .NET 8 about 1.55-1.8x). Next from the list:
a scalar search for short remainders (idea 3, with a threshold), then a smaller enumerator of scalars (idea 4), and,
for .NET Framework, not re-checking the whole remaining text for ASCII on each ignore-case search (idea 7).

**Kept, idea 3 (short-text search, ADR 0005):** below `ShortDelimiterSearch` characters left (16 on .NET 8, 12 on
.NET 10; swept one length at a time with a two-character delimiter that isn't there), an ordinal delimiter is found
with a plain loop instead of `IndexOf`. Not used before .NET 8 (not measured there). The delimiter reaches the search
as a span: passed as a view (by value, then inlined, then with the loop out of line), .NET 8 was slower at 32 and 256
(101.7-112.4 against 91.7-96.7 ns; 628.6-1801 against 510-535 ns), and out of line .NET 10 lost part of its gain at 8.
Final two rounds against the committed code:
- string delimiter: .NET 8 28.0-29.9 ns at 8 against 49.4-50.3 (0.88x, was 1.53x), 82.6-89.3 at 32 against
  91.1-94.4, 256 level; .NET 10 15.4-16.1 at 8 against 29.0-29.1 (0.86x, was 1.61x), 32 faster, 256 level.
- ignoring case, which now also searches the span directly: .NET 8 54.2-55.1 at 8 against 56.8-63.0, 110.8-111.6 at
  32 against 118.9-127.8, 256 level; .NET 10 level.
- Between with a string delimiter: .NET 8 17.7-18.2 ns at 8 against 43.8-44.1; .NET 10 6.3-7.0 against 20.0-20.1.

**Still open:** ignoring case at 8 (.NET 8 about 1.6-1.75x, .NET 10 about 1.4x). A short-text loop for it needs the
ASCII handling the agent described (idea 3's ignore-case form). Ideas 4 (smaller enumerator) and 7 (.NET Framework
ASCII rescans) not tried yet.

**Not built, idea 3's ignore-case form:** a plain loop folding ASCII letters, falling back to `IndexOf` when the text
or delimiter holds a non-ASCII character (needed for exact OrdinalIgnoreCase results). Swept against
`IndexOf(..., OrdinalIgnoreCase)` with `</B>` in lower-case text, not present: .NET 10 slower at every length (13.1
against 10.6 ns at 8); .NET 8 at most 1.5 ns faster below 12 characters (15.0 against 15.3 at 8), within noise. The
two ASCII checks alone cost about as much as the search they would replace.

**Tried, not kept, idea 7 (.NET Framework):** `AsciiIgnoreCase.TryIndexOf` checked the delimiter for ASCII first and the
source only up to the end of the match (all of it with no match), instead of the whole source on every search. Two
rounds on net48 against the committed code: EnumerateBetween ignoring case at 256 5,131-5,133 ns against 5,396-5,427
(5% faster), but slower everywhere else: Between at 8 and 32 by about 30 ns (254.6-257.1 against 225.2-225.8;
265.4-270.6 against 235.2-235.7), EnumerateBetween at 8 by about 20 ns and at 32 by 85-110 ns, IndexOf and Contains
ignoring case by 6-10 ns. Splitting the search out of `TryIndexOf` cost more on the .NET Framework JIT than the
rescans did. The test it added (non-ASCII text before and after a match) is kept.

### Split(char[]): no-separator check (.NET 8: 2.38x at 8; .NET 10: 1.61x)

From a perf-ideas agent, which found that the 8-character input (`"ddnegsni"`) holds no separator: the case is "one
search, one piece", and almost all the time went to the splitting machinery around that one search.

**Tried, not kept:** `AggressiveInlining` on the `SplitEnumerable` constructor and `ToArray`, so `Split(char[])`
doesn't build and copy the 72-byte enumerable. Two rounds: .NET 8 at 8 48.6-52.6 ns against 50.2-53.1, .NET 10 within
noise.

**Kept:** below 16 characters (where the array builder's own vectorized pass starts), `Split(char[])` with two or
three separators searches once; when none occurs it returns the view as the only piece, skipping the enumerable and
the array builder. .NET 8 and later. Two rounds against the committed code: .NET 8 at 8 18.1-20.8 ns against 51.9-56.6
(0.85-1.03x string, was 2.4-2.5x); .NET 10 14.1-14.2 against 33.7-34.0 (0.78-0.80x). 32 and 256 level on .NET 8; on
.NET 10, 256 read 399 against 380-384 ns in both rounds.

**Also tried:** checking the length in `Split` itself, so long text goes straight to the old path: .NET 10 at 8 got
worse (17.2-18.1 ns) and 256 was no better (385-400 against 377-387), so the 256 difference reads as noise and the
first version stays.

**Next from the agent's list:** text that does contain separators. Calling the array builder directly from the `char[]`
overloads (measured before only on .NET 10), a 2-3 separator collector without `IndexOfAny` calls, passing scalars
instead of views into `Whole`/`Build` on .NET 8, a short path without `PositionBuffer` and `try/finally`, and a scalar
pass on .NET Framework.

### Split(string): no-separator check (.NET 8: 1.5-1.6x at 8)

The 8-character input is the same `"ddnegsni"`, without ", ", so the same idea as Split(char[]) applies.

**Kept:** below 16 characters, with the default options, `Split(Stringlet)` (which a string argument binds to)
searches once for the separator and returns the view as the only piece when it does not occur. .NET 8 and later. Two
rounds against the committed code at 8: .NET 8 23.8-24.4 ns against 41.1-44.3 (0.87-0.93x string, was 1.5-1.6x);
.NET 10 19.7-19.8 against 33.0-35.2. 32 and 256 level.

### Split(char): no-separator check (.NET 8: 1.2-1.3x at 8)

Same input, `"ddnegsni"` without a space.

**Kept:** below 16 characters, with the default options, `Split(char)` searches once and returns the view as the only
piece when the separator does not occur (.NET 8 and later). Two rounds at 8: .NET 8 11.3-12.2 ns against 25.7-25.9
(0.53-0.58x string, was 1.2x); .NET 10 9.7-10.4 against 19.5 (0.51-0.53x). 32 and 256 level on .NET 8. **.NET 10 at 256
read 226-229 ns against 208-210 in both rounds**, though that path never enters the check; over all four baseline runs
of this session the same case spread 208-223 ns, so this may be layout or noise, but it is unconfirmed. Re-check it in
the full recording.

**Tried, not kept:** the check in a `NoInlining` helper, so the long path's code stays as before: .NET 10 at 256 level
(216-224 against 220-223), but 8 lost part of the gain (.NET 8 14.5-15.6 ns, .NET 10 12.2-14.5) and .NET 8 at 32 read
54.6-55.7 against 46.0-46.8 in both rounds.

### ReadLines(TextReader) with a StringReader (about 3x string at 8 on .NET 8 and .NET 10)

The 8-character input is one line without a terminator, so the case is fixed cost: the sequence object, interface
calls, and the block logic around a `StringReader` that is taken whole anyway.

**Kept:** `ReadLines(TextReader, int)` returns a smaller class for a reader of exactly type `StringReader`: it takes the
text with `ReadToEnd` on the first `MoveNext` (as before, so nothing is read until enumeration) and yields views over it
with the same line logic (`LineBlockBuffer.TakeLine`, now shared), with no block buffer. 56 B allocated instead of 80.
Two rounds against the committed code:
- 8: .NET 8 26.8-31.1 ns against 40.1-42.3; .NET 10 22.0-24.2 against 34.9-37.5; net48 92.9-118.1 against 128.2-129.9.
- 32: .NET 8 82.9-88.2 against 94.4-99.4; .NET 10 71.3-74.2 against 91.0-94.7; net48 201.8-212.7 against 239.9-240.1.
- 256: level on all three.

**Still open:** 8 stays about 2x string (one allocation and the `IEnumerable` interface calls against a plain
`ReadLine` loop over a `StringReader` that returns its own string); .NET Framework 1.5-2.2x at every length.

### ReplaceLineEndings at 32 (.NET 10: 1.19-1.31x)

The 32-character text has four line endings, two of them already `\r\n`; with `Environment.NewLine` ("\r\n") only the
two lone `\n` are replaced.

**Kept:** a replacement of one or two characters (`Environment.NewLine`, "\n", "|"...) is written with direct stores
instead of a `CopyTo` call per line ending. A noisy session (string's own time at 32 on .NET 10 spread 70-80 ns), but
both rounds moved the same way: .NET 10 at 32 82.8 and 93.6 ns against 92.1 and 96.8 (1.13-1.17x string, was
1.25-1.31x), at 256 379 and 415 against 467 and 494; .NET 8 at 32 114.8 and 116.9 against 124.5 and 132.5. 8 unchanged
(no line ending there).

**Still open:** .NET 10 at 32 about 1.15x; .NET 8 at 8 1.3-1.4x (no line ending, so only the first search: 21 ns against
16).

**Kept:** the 128-bit step now also runs after the 256-bit loop, for a tail of 8 to 15 characters (before, it ran only
on hardware without 256-bit vectors, and such a tail went character by character). .NET 8 at 32 105.9 and 106.1 ns
against 117.5 and 129.3. .NET 10 at 32 79.6 and 86.8 against 77.6 and 97.8: level within this session's noise (string's
own time moved 15 ns between rounds). 256 level on both.

**Kept (before .NET 10 only):** both overloads reach the work through a private method that takes the replacement as a
span, so the parameterless one no longer passes `Environment.NewLine` as a view by value. Two rounds: .NET 8 at 8 18.5
and 19.3 ns against 21.3 and 21.2 (1.25-1.29x string, was 1.43x); net48 at 8 60.8 and 60.3 against 69.7 and 70.0, at 32
474.9 and 471.8 against 513.0 and 502.0. 32 and 256 level on .NET 8.

**Tried, not kept on .NET 10:** the same change there doubled 8 (12.3-13.1 ns against 5.9) and slowed 32 (93-109 against
78-83), with or without `AggressiveInlining` on the private method, so .NET 10 keeps the old code.

**Still open:** .NET 8 at 8 about 1.25x (no line ending: one search); .NET Framework 1.6-1.7x at 32 and 256.

### Invariant casing of non-ASCII text (.NET 8: 1.5-1.7x at every length)

The benchmark's non-ASCII text is ASCII ending in one `é`. A probe on .NET 8 (Stopwatch, 5 M calls) at 256: string
`ToLowerInvariant` 93 ns; `Ascii.ToLower` over the whole text, stopping at the `é`, 45 ns; the culture's span
conversion of the whole text 66 ns; the culture's conversion of the one leftover character 27 ns. So the kept
"ASCII run first, then the rest by the culture" pays more than the culture's own pass when the text is not all ASCII.

**Tried, not kept:** `Ascii.IsValid` first, the ASCII pass only for all-ASCII text and the culture for the whole of any
other. All-ASCII text got slower (8: 34.7-35.5 ns against 28.2-28.8; ToLowerInvariant at 256 88.9-113.6 against
76.1-77.8), and non-ASCII improved only partly and unevenly (ToLowerInvariant at 256 114.0 and 126.8 against 120.7 and
132.7).

**Next:** skip the ASCII pass when it stopped early only after a short run, or find what makes `Ascii.ToLower` slow on
text it can't finish.

**perf-ideas round (agent's diagnosis, from reading the code):** the ASCII gap at 8 and 32 is fixed cost: the
`ContainsAnyInRange` call, `string.Create` with a 32-byte tuple state passed through a delegate, and the `Ascii.ToLower`
entry. The non-ASCII gap is `Ascii.ToLower`'s slow exit on text it can't finish, plus a second public culture call
for the one leftover character.

**Tried, not kept:** `CaseConverted` writing into `StringFactory.AllocateForFill`'s string instead of `string.Create`
with a tuple state (all culture and invariant casing, .NET 8 and .NET 10). Mixed, in two rounds against the committed
code:
- Better on .NET 8: ToLowerInvariant non-ASCII at 32 74.2 and 69.6 ns against 92.3 and 79.6; ToUpperInvariant non-ASCII
  at 32 69.9 and 69.6 against 82.2 and 80.2; ASCII ToLowerInvariant at 8 and 32 about 2 ns faster.
- Worse: .NET 8 ToLowerInvariant at 256 81.3 and 80.8 against 76.7 and 72.9; .NET 8 ToLower (culture) at 32 46.9 and
  47.4 against 42.6 and 39.6; .NET 8 ToUpper (culture) non-ASCII at 8 65.4 and 64.3 against 46.1 and 53.8; .NET 10
  ToLowerInvariant non-ASCII at 256 90.5 and 84.6 against 77.9 and 75.7.

**Kept:** test the first character before the `ContainsAnyInRange` call (culture and invariant casing, .NET 8 and .NET
10): text that starts with a letter to change, the usual shape, skips the search call. Two rounds against the
committed code, 48 cases: 37 faster on average, 30 of them beyond the spread in both rounds. Examples: .NET 8
ToLowerInvariant 22.5-25.7 ns at 8 against 28.1-30.5, 31.3-32.2 at 32 against 36.9-39.8; ToUpperInvariant at 32
27.2-27.3 against 38.2-38.6; ToLowerInvariant non-ASCII at 256 101.5-103.8 against 125.9-134.1; .NET 10 ToUpper at 8
19.9-20.3 against 22.7-23.5. **Slower in both rounds:** .NET 8 ToUpper (culture) non-ASCII at 8, 52.0-57.5 against
45.2-48.0; .NET 10 ToLowerInvariant non-ASCII at 8, 40.8-42.1 against 37.9-39.2. That text takes the same path as
before (its first character is a letter to change too), so these may be layout; unconfirmed.
