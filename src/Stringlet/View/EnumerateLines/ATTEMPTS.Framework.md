# EnumerateLines: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## EnumerateLines (1.5x string at 32, 1.6x at 256)

**Kept (`STRINGLET_UNSAFE`):** `NewLineSearch` finds the next line ending in the pinned string, skipping four characters at a time
when none of them can end a line, instead of `string.IndexOfAny` with six characters. `TakeLine` cuts the line off in the same
method. The netstandard2.0 build uses it on .NET Core too, so `MoveNext` has no spans. Two rounds on net48, ns, after against before (string, a `StringReader` loop):
8 37-38 against 49 (49-51); 32 108-114 against 188-189 (129-139); 256 808-819 against 1283-1292 (802-833).

A probe gained on every kind of text from 8 characters on: 2000 characters of words 7736 against 10860, lines of 120 characters 1044
against 2662, no line ending 669 against 1978, Chinese 2618 against 3696. Empty text: 34 against 33.

**Tried, not kept:** checking groups with a non-ASCII character one by one: Chinese and accented text 6-15% faster than before
instead of 28%. ASCII text without a line ending was faster then (256 characters 101 against 125), because the test was smaller.
