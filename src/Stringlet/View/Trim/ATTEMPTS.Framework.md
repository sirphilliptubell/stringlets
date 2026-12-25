# Trim: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) covers the other runtimes. New
entries go at the end.

## Trim, TrimStart and TrimEnd of several characters (3x string at 8; no reference benchmark)

**Kept (all builds for netstandard2.0):** for an array of up to 10 characters, a loop over the array instead of a search of a
portable span for each character of the text. .NET 8 and 10 builds are identical. A probe on net48, ns, after against before
(string), "Words of text" with characters of the set on each side:

| | none | 2 each side | 20 each side |
|---|---|---|---|
| Trim, 1 character in the set | 15 / 34 (5) | 23 / 62 (17) | 110 / 332 (62) |
| Trim, 3 | 16 / 34 (8) | 29 / 64 (23) | 143 / 343 (96) |
| Trim, 10 | 25 / 37 (12) | 45 / 68 (32) | 223 / 367 (172) |

**Limit:** with 20 characters in the set the loop was level or slower for some texts (`TrimStart` 57 against 52, 287 against 244),
and with 40 slower for most; those keep the span search. **Cost:** sets over the limit take up to about 10 ns more, for the call.

The reference benchmarks (`Trim()`, `Trim(char)`, `TrimStart()`, `TrimEnd()`), whose code is unchanged, moved by -2.5 to +0.4 ns.
