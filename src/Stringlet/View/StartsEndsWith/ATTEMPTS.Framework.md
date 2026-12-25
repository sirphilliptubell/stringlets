# StartsWith and EndsWith: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. New entries go at the end.

## StartsWith and EndsWith, ordinal (1.2x string at 8 and 256) and with OrdinalIgnoreCase (level at 8)

**Kept (`STRINGLET_UNSAFE`):** both compare the range with what `Equals` uses: `EqualsPinned` for Ordinal, `EqualsCore` for
OrdinalIgnoreCase. Before, ordinal used `string.CompareOrdinal` below 48 characters and portable spans above, and
OrdinalIgnoreCase used spans for ASCII text and copied both views to strings for the rest. Two rounds on net48, ns, after
against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `StartsWith` | 10.0 / 10.9 (8.5) | 11.6 / 12.9 (11.3) | 21 / 32 (24) |
| `StartsWith`, ignoring case | 24 / 35 (34) | 31 / 42 (55) | 87 / 114 (281) |
| `EndsWith` | 10.5 / 10.7 (9.7) | 11.8 / 12.8 (11.9) | 21 / 33 (25) |
| `EndsWith`, ignoring case | 24 / 39 (34) | 30 / 45-66 (54) | 86 / 116 (294) |

In a probe, a prefix whose first character differs takes 9 against 26 from 48 characters on, and accented text ignoring case 70
against 82 at 8, without allocating. An empty prefix, and one longer than the view, take 6 against 5 for ordinal and 7
against 14 ignoring case. A whole 256-character prefix read 41 against 35 there for `StartsWith` but 34 against 38 for `EndsWith`.

## StartsWith and EndsWith by culture (1.3x string at 8, 2.9x at 256 with a short prefix; no reference benchmark)

**Not tried:** the extra time is the copy of the view to a string. `CompareInfo.IsPrefix` and `IsSuffix` take whole strings on .NET
Framework. A copy of only as many characters as the prefix has isn't enough, since what follows can decide the answer (in Czech,
"ch" doesn't start with "c"), and `CompareInfo.IndexOf`, which takes a range, searches on past the start and treats ignorable
characters there in its own way.

## RemovePrefix and RemoveSuffix, ordinal (RemoveSuffix 1.25x string at 8 and 32)

**Kept (`STRINGLET_UNSAFE`):** the overloads without a comparison compare the affix themselves. They went through the overload with
a comparison, `TryRemovePrefix` or `TryRemoveSuffix`, and `StartsWith` or `EndsWith`, each of which was passed the view again. Two
rounds on net48, ns, after against before (string): `RemoveSuffix` 8 22.7-23.0 against 23.8-25.2 (19), 32 24.4-24.8 against
25.4-26.7 (21), 256 33 against 38-39 (49); `RemovePrefix` 8 23.3-23.6 against 23.9-24.8 (21), 256 33 against 37 (59).

**Tried, not kept:** working out the length to remove first and building the result in one place: `RemoveSuffix` 27.6 against 25.5
at 32.

The comparison itself is about 10 ns; the rest is passing the affix and returning a new view.
