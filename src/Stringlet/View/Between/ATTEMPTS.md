# Between, TryBetween and EnumerateBetween: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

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

## Between and EnumerateBetween ignoring case at 8 (.NET 8 1.7x, .NET 10 1.4x)

**Kept (.NET 8 and later):** idea 3's ignore-case form after all. The version above checked the text and the delimiter for ASCII first. That
isn't needed: ignoring case, an ASCII character equals only its own two forms, so `TextSearch.ShortIndexOfIgnoreCase` asks the runtime
only when the delimiter has another character before the first difference. Used for fewer than 20 characters on .NET 8 and 12 on .NET 10.
Two rounds, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| Between, .NET 8 | 24 / 44-45 (46-48) | 34 / 44-46 (44-45) | 54-60 / 62 (62-68) |
| Between, .NET 10 | 12-15 / 28 (32-35) | 26 / 29-30 (38-42) | 44-46 / 52-55 (55-72) |
| EnumerateBetween, .NET 8 | 33 / 52-58 (31-32) | 97-98 / 109-110 (109-113) | 571-584 / 588-621 (768-799) |
| EnumerateBetween, .NET 10 | 20-21 / 29 (20-22) | 66-79 / 71-72 (76-78) | 478 / 487-490 (579-632) |

The limits come from a probe with a right delimiter that is there, or not, or starts with a letter that the text is full of. On .NET 8 the
loop still gained at 20 characters (35 against 41 with no match) and lost at 24 (45 against 41); on .NET 10 it was level at 12.

## EnumerateBetween: no view stored for each text (.NET 8: 1.3x string at 8, ignoring case)

`EnumerateSplit`, `EnumerateLines` and `ReadLines` gained from keeping the current piece as numbers over a string stored once.

**Tried, not kept:** the same here. Every form gained at 8 and paid elsewhere. Two rounds, ns, after against before:

- The numbers taken from the view that the search returns: .NET 8 8 19 against 26 (characters), 23 against 31 (strings), 29 against 39 (ignoring
  case), but 256 562-576 against 479-493 with characters and 633-746 against 615-630 ignoring case; .NET Framework 256 886-894 against
  733-735.
- Searches that return positions (`FindBetween`, as .NET 10 has for strings), with a wrapper for the callers that want a view: .NET 8 8 the
  same, 256 638-648 against 611-624 ignoring case; .NET 10 256 level to 10% slower; .NET Framework 256 843-871 against 731-734.
- Only the search for characters returning positions: `Between(char, char)` on .NET 8 11 against 17 at 8, 12 against 18 at 32 (string 35), but
  `EnumerateBetween` at 32 90 against 74 there, and on .NET Framework, whose own search is another one, 965 against 730 at 256. With the
  enumerator on .NET 8 writing the view from the positions, characters gained (256 433-442 against 476) and ignoring case paid (256 749-758
  against 611).

The cases share one `MoveNext`, so a change for one moves the machine code of the others. A `Between(char, char)` for .NET 8 with a search of
its own would keep that gain; it is twice as fast as string already.

## Between ignoring case: the limit of the loop

**Kept on .NET 10:** `FindDelimiter` asks `TextSearch.IndexOfIgnoreCase`, whose limit depends on the length of the delimiter too, instead of a limit of
12 characters of text. ns, after against before, a delimiter of 2 that isn't there: 8 11.9 against 12.1, 9 4.7 against 12.6, 11 5.7 against 13.9; one of 5
level or up to 2 less.

**Tried, not kept on .NET 8:** the same rule. A delimiter of 5 at 14 characters 20.8 against 16.8, one of 2 at 8 and 9 17-18 against 15, and at 18 and 20
18 against 22-23. `ShortIgnoreCaseSearch` stays 20 there.

**Nearby thresholds:** `ShortDelimiterSearch` separates other methods, for ordinal delimiters; not swept.
