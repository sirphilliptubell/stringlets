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
