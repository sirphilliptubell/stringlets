# Search: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

On .NET Framework, ignoring case, an attempt on `AsciiIgnoreCase.TryIndexOf` is in the log of
[Between](../Between/ATTEMPTS.Framework.md) (idea 7).

## LastIndexOf(string, Ordinal) (item 35)

**Kept:** `LastIndexOf(value, StringComparison.Ordinal)` over a non-empty view for a non-empty value is
`span.LastIndexOf` directly, instead of going through `CompareInfo.LastIndexOf` with `CompareOptions.Ordinal`. The
empty cases keep string's fix-ups. Quick run against the committed code in the same session: 0.84/0.83/0.91x (was
1.19/1.22/1.11x).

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

## Contains(char) (.NET 10: 1.7x string at 8, 1.6x at 32; .NET 8: 1.2x)

**Kept (.NET 8 and later):** the span's own `Contains`, as `string.Contains(char)` uses, instead of `IndexOf(value) >= 0`: it doesn't
work out the position. Two rounds against the committed code, ns: .NET 10 8 2.5 against 3.7-3.8 (string 1.9-2.1), 32 3.2 against
4.8-4.9 (2.7); .NET 8 8 4.8 against 5.0-5.1 (4.2-4.3), 32 5.1-5.2 against 5.6-5.8 (4.7-4.8). 256 level.

## IndexOf(char, OrdinalIgnoreCase) for an ASCII character (.NET 10: 2.6x string at 8; .NET 8: 2.3x; no reference benchmark)

**Kept (.NET 6 and later):** `IndexOfCharOrdinalIgnoreCase`, which the overload with a range already used and which searches for both
cases with `IndexOfAny`, instead of the search for a string of one character. A probe with fully optimized code, ns, after against
before (string): .NET 10 8 8.8 against 20.1 (7.8), 32 9.5 against 21.4 (9.0), 256 16.8 against 28.8 (16.3); .NET 8 8 11.3 against
22.0 (9.6), 256 19.6 against 30.6 (18.3). `Contains(char, OrdinalIgnoreCase)` gains the same.

**Not changed:** a character outside ASCII still goes through the search for a string, as `string` does.

## LastIndexOf ignoring case (.NET 8: 1.2x string at 8)

**Kept (.NET 6 and later):** `LastIndexOfIgnoreCase` looks for the value's first character in both cases with `LastIndexOfAny`, and
compares only where it stands. The runtime compares at every position, about 2.4 ns each. When comparisons that fail come close
together (`MissCost`, `MissCredit`), the rest goes to the runtime, as does a value that starts outside ASCII. Two rounds, ns, after
against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET 8 | 17 / 33-34 (27-28) | 18 / 92-95 (89-90) | 32 / 558-566 (604-615) |
| .NET 10 | 11 / 31-32 (29-30) | 12 / 104-105 (102-103) | 26 / 665-672 (663-666) |

**Cost:** text in which the value's first letter stands at every position, or every fourth, takes 5-25 ns more, whatever its length: 16
times the same letter 83-106 ns against 80-90. A first allowance of 24 instead of 12 cost 20-30 there.

`BeforeLast` and `AfterLast` ignoring case, and the builders' `LastIndexOf`, use the same search. `BeforeLast`: .NET 8 8 19 against 26-27
(27-29), 32 27 against 118-119 (112-115), 256 171 against 760 (755-760); .NET 10 8 10 against 25 (27-29), 32 18 against 115-123 (133-139),
256 130 against 800-805 (922-932).

**Tried on the way:** the span's own `LastIndexOf(value, OrdinalIgnoreCase)` over the whole view, without `CompareInfo`: .NET 8 8 26-27,
256 603-608.

## IndexOf and Contains ignoring case in short text (level with string at 8)

**Kept (.NET 8 and later):** with fewer than 8 positions a match could start at, `TextSearch.ShortIndexOfIgnoreCase`, a plain loop, looks for the
value. The runtime searches in vectors only from 8 positions on. Two rounds, ns, after against before (string):

| | .NET 8 | .NET 10 |
|---|---|---|
| IndexOf 8 | 13-14 / 18 (17-18) | 6 / 10 (9-10) |
| Contains 8 | 12 / 18 (18) | 6 / 9 (10) |
| IndexOf 8, accented | 29 / 31 (31-33) | 16-17 / 21 (20-21) |
| IndexOf 32 | 18 / 16-17 (16) | 11-12 / 10-12 (11-13) |
| IndexOf 256 | 35 / 35-36 (34-42) | 29 / 27 (29-30) |

In a probe, text of one letter that the value starts with: 8 characters 21 against 64 on .NET 8 and 21 against 49 on .NET 10. A value that
starts outside ASCII pays about 4 for the call, with fewer than 8 positions.

**Tried on the way:**
- The views by reference to a method that isn't inlined, to keep the inlined code small: every length 7 to 15 slower on .NET 10. The views are
  copied to the stack for it.
- `Contains` on .NET 10 without `AggressiveInlining`: 32 25 against 10-11, since it is then a call that copies both views. On .NET 8 the
  attribute cost the gain at 8 (17-18 against 12-13), so it is for .NET 10 only.
- At a character outside ASCII in the value, the runtime's search over the whole text: 8 accented 42 against 29 on .NET 8. The loop now
  compares the rest at its own position.
- `Replace` ignoring case with it: level.

## IndexOf with OrdinalIgnoreCase: the limit of the loop on .NET 10

**Kept:** the runtime takes over at a difference of 7 between the lengths instead of 8 (`ShortIgnoreCase`). Its vectors need 8 positions, and that is a
difference of 7, so the loop ran one length too far. Both forced at every length from 6 to 24, loop / runtime, ns, values of 2, 3 and 5 characters that
aren't there: .NET 10 9.3 / 4.2, 8.6 / 5.3, 8.8 / 4.8 at 7, and 8.3 / 12.6, 8.8 / 9.0, 8.5 / 10.0 at 6.

On .NET 8 it stays 8: at 7 the loop takes 8.9 against 10.1, 8.3 against 10.0 and 9.0 against 10.5. There it wins up to 9 without the first letter, and
loses up to 2 when that is common.

**Nearby thresholds:** `ShortIgnoreCaseSearch` in `Between` separates the same two. On .NET 10 `Between` now uses this rule (its log). `MissCost` and
`MissCredit` are for the last match, and weren't swept.
