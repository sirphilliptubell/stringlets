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

## The limit between the two ways to trim several characters (`TrimLoopCharacters`)

**Kept:** 12 instead of 6, on .NET 8 and later. The row was doubtful: 6 came from .NET 10 alone, and from an earlier build. Both ways forced for sets
of 2 to 20 characters, in text with 0, 1 and 20 characters to trim at each end, ns, loop / `IndexOf`:

| To trim | | 6 | 8 | 10 | 12 | 14 | 16 |
|---|---|---|---|---|---|---|---|
| 0 | .NET 8 | 6.7 / 15.2 | 8.2 / 12.6 | 9.3 / 12.6 | 10.4 / 12.6 | 11.5 / 12.6 | 12.8 / 12.6 |
| | .NET 10 | 5.9 / 10.9 | 7.5 / 9.9 | 8.5 / 9.9 | 9.9 / 9.9 | 10.9 / 9.9 | 12.4 / 9.9 |
| 20 | .NET 8 | 130 / 249 | 176 / 277 | 205 / 347 | 276 / 408 | 308 / 427 | 345 / 437 |
| | .NET 10 | 115 / 187 | 159 / 213 | 194 / 288 | 261 / 354 | 294 / 371 | 326 / 374 |

Text with nothing to trim decides: it crosses at 12 on .NET 10 and near 15 on .NET 8. The finished build agrees: a set of 7 7.3 against 16.7 on .NET 8
and 7.0 against 12.6 on .NET 10, sets of 13 and more level.

**Nearby thresholds:** .NET Framework's limit of 10 has the same name, and other code on both sides; not swept.
