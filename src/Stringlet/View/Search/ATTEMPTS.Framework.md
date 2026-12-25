# Search: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## IndexOf and LastIndexOf by culture, and ignoring case outside ASCII (2.2x string at 8, extra bytes)

**Kept (all builds for netstandard2.0, no unsafe code):** string's own search with a start and a count, over the view's string,
instead of copying the view first (`IndexOfInRange`, `LastIndexOfInRange`). A probe, ns, after against before (string), on part of
a string: `IndexOf` by culture 8 128 against 170 (117), 256 822 against 1060 (811); `LastIndexOf` 8 137 against 155 (129), 256 906
against 1140 (904). On whole strings, which weren't copied before either, `IndexOf` is up to 13 ns faster and `LastIndexOf` up to
5 ns slower. A value that is part of a string is still copied.

`LastIndexOf` with `Ordinal` or `OrdinalIgnoreCase` pays about 1 ns for its span search being out of line, which the searches
by culture need: with the spans in the same method they were 13 ns slower.

## IndexOf and Contains ignoring case

**Kept (`STRINGLET_UNSAFE`):** `TryIndexOfAsciiIgnoreCaseFramework` checks for ASCII and searches in one pass over the pinned
string, four characters at a time, and stops at the match. Above 128 positions it tries 16, then uses vectorized searches and
checks what they skipped. Two rounds on net48 with the entry above, ns, after against before (string): 8 35 against 93 (115); 32
44-45 against 108-109 (230-232); 256 94 against 159-160 (1092-1109). With an accent in the text: 8 86 against 126 (55); 32 128-131
against 190 (101-106); 256 554-563 against 633-661 (581-593).

**Tried, not kept:** the pass over 64 positions before the vectorized searches at every length: 256 characters 166 against 144
before the change.

What remains with an accent is that the ASCII search starts in vain and string checks its arguments again. 1000 characters with
an accent every 16: 1462 against 1421 on a whole string, 1471 against 1546 on part of one.

## IndexOf(char), IndexOfAny and their Last forms: ranges, and the number of characters

**Kept (all builds for netstandard2.0):**

- The overloads with a range search the range as a view, through the members without one, which use string's own search for short
  text. They searched a portable span. A probe, ns, after against before (string): `IndexOf(char, int, int)` 0 4 against 16 (3),
  8 10 against 18 (6), 32 17 against 22 (12), then level; `LastIndexOf` 5 against 23, 11 against 24, 19 against 29.
- `IndexOfAny` for more than three characters always uses string's search: the span search has vectorized methods for up to three
  only. Five characters: 8 25 against 47 with a range (22), 32 48-51 against 80 (45), 2000 1943 against 2747 (1940). Twenty, span
  against string: 115/57 at 8, 10961/1981 at 2000.
- `LastIndexOfAny` uses the span search from 9 characters on for one to three characters (16 before), and from 32 on for four or
  five; string's for more.

**Costs:** ranges of 16 and more in `IndexOfAny` and `LastIndexOfAny` for up to three characters 2-4 ns, `IndexOf(char, int, int)`
at 36-39 characters 3-6 ns. `IndexOfAny` at 8 16.9 against 16.1-16.4 (string 13.2).
