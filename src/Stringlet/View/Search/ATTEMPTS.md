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
