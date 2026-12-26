# Normalize and IsNormalized: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## IsNormalized and Normalize (items 31, 33, 44)

**Kept:** on .NET 10+, `IsNormalized` on non-ASCII text checks the span (`MemoryExtensions.IsNormalized`, new in
.NET 10) instead of copying the view to a string first. The extra allocation (+40/+88/+536 B) is gone. Time is level:
1.07/1.04/1.14x against 1.11/1.10/1.10x for the committed code in the same session.

**Tried, not kept:** `Normalize` on .NET 10+ through the span APIs (`IsNormalized`, then `GetNormalizedLength` and
`TryNormalize` into the result). This removes the copy, but the span normalization is much slower than
`string.Normalize`: 405/692/1303 ns against 154/185/467 ns at 8/32/256. `Normalize` keeps copying to a string. Item
31 (ASCII text at 256, 1.29x stored) read 1.07-1.09x in this session and was not changed.

## Form C of Latin text with accents (1.2-1.3x string, extra bytes for a view)

**Kept on .NET 8 and later:** all text below U+0300, the first combining mark, is in form C in every version of Unicode, so
`IsNormalized()` and `Normalize()` answer for such text without the runtime's check: ASCII first as before, then the first and last
character, then one search for a character from U+0300 on. The benchmarks hold ASCII and decomposed text only; a probe with fully
optimized code (`DOTNET_TieredCompilation=0`, `DOTNET_ReadyToRun=0`), ns, after against before (string):

| | 8 | 32 | 256 | 2000 |
|---|---|---|---|---|
| .NET 8 IsNormalized | 14 / 79 (62) | 16 / 116 (95) | 30 / 348 (302) | 145 / 2036 (1826) |
| .NET 8 Normalize | 14 / 103 (85) | 16 / 154 (118) | 30 / 401 (337) | 145 / 2301 (2038) |
| .NET 10 IsNormalized | 13 / 70 (66) | 14 / 78 (65) | 29 / 187 (182) | 144 / 957 (952) |
| .NET 10 Normalize | 11 / 106 (84) | 13 / 121 (96) | 27 / 270 (210) | 143 / 1396 (1143) |

ASCII is level. Greek, decomposed text, and a mark at the end of accented text: level to 7 ns slower, at most 65 ns at 2000.

**Tried, not kept:** the search alone, without the ASCII check: ASCII at 8 10 against 7, at 2000 140 against 46. The search without
the look at both ends: a mark at the end of 2000 characters 2849 against 2719.

## No form to check in the overloads without one (Normalize 1.3-1.7x string)

**Kept:** `IsNormalized()` and `Normalize()` called the overload that takes a form, which checks it and then picks the scan for it. They now
start the form C scan themselves, and both overloads share the part that asks the runtime. A probe with fully optimized code, ns, after against
before (string), `Normalize` of ASCII: .NET 8 8 8.0 against 11.3 (5.8), 256 13.5 against 17.1 (11.3); .NET 10 8 6.5 against 8.8 (4.5), 256
12.1 against 13.8 (10.6). `IsNormalized` level there: the JIT already saw through it. Accented text gains the same 2-3 ns; Greek and text
with a late combining mark level or a little faster. .NET Framework gains most, see [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
In the benchmarks: `Normalize` 1.65/1.57/1.29 on .NET 8, 1.28/1.17/0.99 on .NET 10.

## Form C of text with combining marks (1.1-1.3x string, extra bytes for the copy of the view)

**Kept on .NET 8 and later (`FormC`):** a character below U+0300 followed by one mark up to U+036F is a part that form C treats by
itself. What each such pair becomes is asked of the runtime once and kept in a table for each mark. `IsNormalized` stops at the first pair
that becomes one character, unless a surrogate or anything above follows, which may have to throw. Two rounds, ns, after against before
(string); `Normalize` makes no copy of the view any more:

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET 8 IsNormalized | 20 / 119-121 (103) | 22 / 163-166 (145) | 43 / 433-438 (325-351) |
| .NET 8 Normalize | 47-48 / 157-158 (143) | 56-59 / 202-207 (185) | 120-125 / 525-532 (474-492) |
| .NET 10 IsNormalized | 16 / 106 (98) | 18-19 / 139 (133) | 38-40 / 277-279 (266-282) |
| .NET 10 Normalize | 53 / 148-152 (132-141) | 57-61 / 182-184 (165) | 128 / 456-466 (397-409) |

ASCII gains about 1 ns at 8 and 32: the check for it is now small enough to inline.

**Costs, in a probe:** Latin text with composed accents 3-7 ns more at 8 to 256 (.NET 8 `Normalize` 8 21 against 14, string 89). Greek, text with
two marks on a letter, and a Greek word at the end 0-12 ns at 8, up to 8 percent at 256.

**Tried on the way:** counting all pairs in `IsNormalized` too: French decomposed text of 256 characters 577 against 290, since the runtime
stops at the first. The search for a character from U+0300 on in a step before `FormC`, which then searched again: 5-10 ns more on Greek.

## Normalize of ASCII inlined on .NET 8 (1.5x string at 8 and 32)

**Tried, not kept:** `AggressiveInlining` on `Normalize()`: 6.2-6.3 against 6.4-6.5 at 8, level at 32 and 256, and text with marks up to
7 more at 256. What is left is about 2 ns, for returning a view of 16 bytes where string returns a reference.
