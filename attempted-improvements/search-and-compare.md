# Search, delimiters and comparison

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## EnumerateBetween with string delimiters (items 8 and 15)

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

## Equals and Compare with OrdinalIgnoreCase (items 22, 34)

**Tried, not kept:** an explicit `OrdinalIgnoreCase` case in `EqualsCore`, checking the lengths first and passing a
constant comparison to the span `Equals`. No gain: `Equals` at 8 read 1.28x against 0.88x for the committed code in
the same session (a ~3 ns difference either way, at the edge of noise). The same session read the committed `Equals`
as level at 8, 32 and 256, so item 22 may not be a real gap. `Compare` reads 1.24-1.28x at 8 in both runs: one
`switch` in `MemoryExtensions.CompareTo` more than `string.Compare`, about 3 ns. Not changed.

## Replace(string, string, OrdinalIgnoreCase) with a one-character old value (item 25)

**Kept:** on .NET 8+, an ASCII old character in ASCII-only text matches exactly its two ASCII cases. Both are
collected in one vectorized pass (`SplitArray.CollectEitherChar`) and replaced as in item 21. Text with any non-ASCII
character keeps the general ignore-case search, since characters such as U+017F may meet an ASCII letter under
ordinal casing. Quick run against the committed code in the same session: 0.82/0.98/0.83x (was 1.06/1.20/1.29x).
Adds a differential test with ASCII text and with U+017F, U+0131 and U+212A.

## LastIndexOf(string, Ordinal) (item 35)

**Kept:** `LastIndexOf(value, StringComparison.Ordinal)` over a non-empty view for a non-empty value is
`span.LastIndexOf` directly, instead of going through `CompareInfo.LastIndexOf` with `CompareOptions.Ordinal`. The
empty cases keep string's fix-ups. Quick run against the committed code in the same session: 0.84/0.83/0.91x (was
1.19/1.22/1.11x).

## CompareOrdinal (.NET 8: 1.91x at 8, 1.83x at 32)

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

## IndexOf / Contains with a StringComparison (.NET 8: 1.45x at 32 ignore-case, 1.28x ordinal)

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

## EnumerateBetween (.NET 8: 1.54x / 1.82x at 8 with a string delimiter / ignoring case; .NET 10: 1.81x / 1.60x)

**Tried, not kept:** the same in-place construction as `SplitEnumerator` (`AggressiveInlining` on the constructor
and `GetEnumerator`). Two rounds were within noise of the committed code on both runtimes, every case (.NET 8 at 8
ignoring case: 53.4-55.9 against 57.3-63.2 ns; with a string delimiter: 50.3-51.5 against 49.7-53.0 ns). Unlike
split, the gap at 8 is not the enumerator copy.

## EnumerateBetween with string delimiters, from the perf-ideas agent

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

## Equals with OrdinalIgnoreCase, non-ASCII text, on .NET Framework (2.9x string at 8, +96 B)

**Kept:** text that the ASCII check can't decide compares the two ranges in place with
`string.Compare(strA, indexA, strB, indexB, length, OrdinalIgnoreCase) == 0` (equal lengths) instead of copying both
views to strings for `string.Equals`. No unsafe code; it applies to every netstandard2.0 run. Two rounds on net48
against the committed code: 8 108.9-109.2 ns against 142.8-143.4 (string 48-49); 32 164.9-166.2 against 238.1-240.3
(string 89-90); 256 805.3-808.9 against 1120.0-1150.0 (string 572-582). The two copies (96 B at 8) are gone.

**Still open:** the ASCII check itself (`AsciiIgnoreCase.TryEquals` over portable spans) costs most of the rest: ASCII
text at 8 is 43 ns against string's 15.

**Kept (`STRINGLET_UNSAFE`):** on .NET Framework the ASCII check reads the pinned strings four characters at a time,
lower-casing both sides by lanes only where they differ (`TryEqualsAsciiIgnoreCaseFramework`). Two rounds on net48
against the committed code: ASCII 8 41.2-41.8 ns against 43.3-43.7 (string 15-16), 32 53.6-53.7 against 59.1-59.6,
256 175.2-178.4 against 210.3-211.7 (string 222-227); non-ASCII 8 90.8-91.6 against 107.6-108.4, 256 749-766
against 805-824. Test: `EqualityTests.IgnoreCaseEqualityOfMixedTextMatchesString`.

**Tried, not kept:** skipping the ASCII check on .NET Framework and calling the range `string.Compare` directly:
non-ASCII 8 68.4-68.9 against 109.6-109.8, but ASCII much slower (8 66.9-67.4 against 43.6-43.9; 256 594-605 against
214-215). The range comparison has no ASCII fast path; `string.Equals` uses the string's cached ASCII flag.

**Kept (netstandard2.0 build only):** `EqualsCore` and the .NET Framework ASCII check take the views `in` (by
reference) instead of copying them. Two rounds on net48 against the committed code: ASCII 8 29.9 ns against
40.9-41.3, 32 42.5 against 53.5-53.6, 256 162.5-163.4 against 172.3-174.4; non-ASCII 8 80.6-80.8 against 91.2-91.4.
**Not kept on .NET 8 and .NET 10:** .NET 10 was slightly slower (ASCII at 8 8.0-9.1 against 7.9; non-ASCII at 8
37.1-41.5 against 35.3-35.9), .NET 8 within about 1 ns either way.
