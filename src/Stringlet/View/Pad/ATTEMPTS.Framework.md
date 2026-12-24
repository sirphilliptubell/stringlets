# PadLeft and PadRight: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## PadLeft and PadRight (2.1x and 2.5x string at 8)

**Kept (`STRINGLET_UNSAFE`):** `PadFramework` copies the view with `Buffer.MemoryCopy` into the pinned new string and writes
the padding four characters at a time. Before, both wrote through a span over the new string, which costs about 25 ns to
get on .NET Framework, and copied with a managed loop. Two rounds on net48, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| `PadLeft` | 25 / 71-74 (35-36) | 27-31 / 80-83 (39-43) | 52-54 / 112-120 (61-68) |
| `PadRight` | 25 / 81-84 (33-35) | 28 / 86-89 (37-40) | 50-51 / 114-121 (59-70) |

A probe of texts of 0 to 2000 characters with 0 to 2000 of padding was faster in every combination, including the one that
returns the view unchanged.
