# Lines, and Split(Regex)

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

`EnumerateLines` (item 42) was measured together with `EnumerateSplit`:
[Split](../src/Stringlet/View/Split/ATTEMPTS.md), "EnumerateSplit and EnumerateLines".

## Split(Regex) (item 10)

**Goal:** 1.77x at 8 characters. The input has no match, so the cost was renting a 16-element pooled array (and
clearing it on return) to hold one piece.

**Kept:** `ToArray` takes the first match before renting anything, and returns the whole view as a one-element array
when there is none, or when `count` is 1. Quick run: 8 characters 0.82x (the committed code read 1.84x in the same
session), 32 and 256 unchanged.

**Tried, not kept:** the pieces' bounds on the stack (`IntBuffer`, 16 pieces before it rents) and an exact-size array
for every input, removing the pooled `Stringlet[]`: 1.35x at 8, 0.89x at 32, 0.91x at 256, against 1.84x / 0.90x /
0.86x for the committed code. The early return does better at 8 and is simpler.

**Measuring note:** on this pair, quick runs read 32 and 256 characters at about 0.9x where the stored full run says
0.71x and 0.62x, for the same code. Comparing a quick run with the stored ratio made both attempts look like
regressions at first; compare against a quick run of the committed code instead (`git stash`, run, `git stash pop`).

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

## ReadLines(TextReader) with a StringReader (about 3x string at 8 on .NET 8 and .NET 10)

The 8-character input is one line without a terminator, so the case is fixed cost: the sequence object, interface
calls, and the block logic around a `StringReader` that is taken whole anyway.

**Kept:** `ReadLines(TextReader, int)` returns a smaller class for a reader of exactly type `StringReader`: it takes the
text with `ReadToEnd` on the first `MoveNext` (as before, so nothing is read until enumeration) and yields views over it
with the same line logic (`LineBlockBuffer.TakeLine`, now shared), with no block buffer. 56 B allocated instead of 80.
Two rounds against the committed code:
- 8: .NET 8 26.8-31.1 ns against 40.1-42.3; .NET 10 22.0-24.2 against 34.9-37.5; net48 92.9-118.1 against 128.2-129.9.
- 32: .NET 8 82.9-88.2 against 94.4-99.4; .NET 10 71.3-74.2 against 91.0-94.7; net48 201.8-212.7 against 239.9-240.1.
- 256: level on all three.

**Still open:** 8 stays about 2x string (one allocation and the `IEnumerable` interface calls against a plain
`ReadLine` loop over a `StringReader` that returns its own string); .NET Framework 1.5-2.2x at every length.
