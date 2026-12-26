# Between, TryBetween and EnumerateBetween: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## EnumerateBetween with string delimiters, from the perf-ideas agent

**Tried, not kept, idea 7 (.NET Framework):** `AsciiIgnoreCase.TryIndexOf` checked the delimiter for ASCII first and the
source only up to the end of the match (all of it with no match), instead of the whole source on every search. Two
rounds on net48 against the committed code: EnumerateBetween ignoring case at 256 5,131-5,133 ns against 5,396-5,427
(5% faster), but slower everywhere else: Between at 8 and 32 by about 30 ns (254.6-257.1 against 225.2-225.8;
265.4-270.6 against 235.2-235.7), EnumerateBetween at 8 by about 20 ns and at 32 by 85-110 ns, IndexOf and Contains
ignoring case by 6-10 ns. Splitting the search out of `TryIndexOf` cost more on the .NET Framework JIT than the
rescans did. The test it added (non-ASCII text before and after a match) is kept.

## Between and EnumerateBetween from the pinned string (EnumerateBetween with text 1.4x string at 8)

**Kept (`STRINGLET_UNSAFE`):** the delimiters travel by reference, also into the enumerable and the enumerator, and are found with the
pinned searches that `IndexOf` and `EnumerateSplit` use. For characters a loop looks at the next 24 before `IndexOf` goes on. Two
rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| Between, characters | 16 / 31 (118-121) | 35 / 40-41 (128-144) | 45-46 / 45 (221-224) |
| text | 49-51 / 92-93 (120-124) | 55 / 102-103 (126-131) | 110-111 / 161-162 (221-224) |
| ignoring case | 57 / 92-94 (224-225) | 65 / 101-102 (326-332) | 101 / 139 (1144-1187) |
| EnumerateBetween, characters | 63 / 90-91 (111-113) | 132-133 / 211-216 (487-512) | 733 / 1290-1293 (3678-3898) |
| text | 117-118 / 157-158 (112-128) | 225-230 / 397-400 (430-437) | 1147-1148 / 2159-2170 (2951-2975) |
| ignoring case | 118 / 165 (211-214) | 223-225 / 368-371 (715-723) | 1159-1163 / 1874-1880 (4671-4713) |

In a probe with 1000 characters and delimiters 2 to 200 apart, characters took 0.38-1.02 of the time before and text 0.55-0.76, ASCII or
accented.

**Which search for characters:** the loop is only for text under 24 characters and for enumerating after a piece of up to 24. Otherwise
the search is the one before.
- The loop always: Between 65 against 45 at 256, and delimiters 30 to 60 apart 1356 against 872 and 873 against 509.
- `FindPinned`, which reads four characters at a time up to 128: EnumerateBetween 875 against 733 at 256, Between 66 against 45.
- One method with a loop for 8 or 16 characters, then `FindPinned` or `IndexOf` by the length left: EnumerateBetween 1035-1083 at 256,
  though the text rarely gets past the loop.
