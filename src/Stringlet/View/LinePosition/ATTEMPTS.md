# GetLineIndex and GetLinePosition: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

## GetLineIndex and GetLinePosition at 32 on .NET 8 (regression from item 1)

**Kept.** Three changes:
- `GetLineIndex` has its own count-only path instead of `GetLinePosition().LineIndex`. On .NET 8 a returned
  `(int, int)` is written as two 4-byte stores and read back as one 8-byte load, which stalls store forwarding. That
  cost ~8 ns even when the view starts at 0. A probe measured 10.5 ns against 1.1 ns.
- The scalar loops read a span, so the bounds check runs once instead of per character.
- Each member has its own threshold for each runtime, from single-step sweeps of scalar against vectorized at a given
  start (scalar below):

  | | .NET 8 | .NET 10 |
  |---|---|---|
  | GetLineIndex (Contains + Count) | 25 | 8 |
  | GetLinePosition (Contains + Count + LastIndexOf) | 41 | 15 |

  Example of the .NET 8 GetLineIndex sweep: at 24, scalar 13.0-13.6 ns against vector 14.6-15.5 ns; at 25, scalar
  13.5-13.9 ns against vector 12.3 ns. On .NET 10, GetLinePosition's vector time jumps from 8 to 12.8 ns at 16;
  from 16 to 19 the two are within 0.5 ns.

Quick run against the committed code:

| | Committed code | Now |
|---|---|---|
| GetLineIndex at 8, .NET 8 | 8.3 ns | 1.2 ns |
| GetLineIndex at 32, .NET 8 | 1.65x | 0.73x |
| GetLineIndex at 32, .NET 10 | 0.89x | 0.53x |
| GetLinePosition at 32, .NET 8 | 1.64x | 1.14x |
| GetLinePosition at 32, .NET 10 | 0.78x | 0.74x |

The 256 cases are unchanged or faster. The property test now also checks `GetLineIndex`.
