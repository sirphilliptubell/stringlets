# ReadLines and ReadLinesAsync: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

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

## ReadLines on .NET Framework (1.8x string at 8, 1.5x at 32)

**Tried, not kept:** finding CR and LF in the pinned string (`FindPinned`, as `EnumerateSplit` does) instead of `IndexOfAny` over a
portable span: level on short lines, 256 characters of indented lines 425 against 381 and lines of 120 characters 290 against 264.
At 8 the cost is the sequence object and its interface calls, not the search.
