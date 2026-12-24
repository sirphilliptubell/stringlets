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
