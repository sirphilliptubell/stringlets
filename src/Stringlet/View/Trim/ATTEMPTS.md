# Trim: attempted improvements

What was tried, oldest first. [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md) has what was tried for .NET Framework only. New
entries go at the end.

## Trim, TrimStart and TrimEnd of several characters (.NET 8: 2x string at 8; .NET 10: 1.7x; no reference benchmark)

**Kept (.NET 8 and later):** for a set of up to 6 characters, a loop over it for each character of the text instead of a call to the
vectorized `IndexOf`. A probe with fully optimized code, ns, `Trim`, after against before (string):

| | nothing to trim | 2 each side | 20 each side |
|---|---|---|---|
| .NET 10, 1 character in the set | 8.5 / 14.5 (7.1) | 11.0 / 29.6 (17.8) | 35 / 185 (58) |
| .NET 10, 3 | 10.5 / 16.1 (8.4) | 15.5 / 35.9 (26.1) | 55 / 198 (87) |
| .NET 10, 6 | 13.6 / 15.4 (10.8) | 20.6 / 30.5 (32.3) | 83 / 184 (118) |
| .NET 8, 3 | 10.1 / 17.0 (8.8) | 14.2 / 39.6 (23.4) | 57 / 259 (78) |

**Limit:** with 10 characters in the set and nothing to trim the loop was slower on .NET 10 (17.4 against 14.0). **Cost:** sets over
the limit read up to 4 ns more on .NET 8 (45 against 41), level on .NET 10.
