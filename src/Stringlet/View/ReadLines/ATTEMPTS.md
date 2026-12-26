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

## Short lines on .NET Framework (1.8x string at 8, 1.5x at 32 and 256)

**Kept:** `LineBlockBuffer.TakeLine` reads the first 20 characters of a line one by one from the string instead of making a span for
`IndexOfAny`, unless the line before was longer than that. Two rounds on net48, ns, after against before (string): 8 85 against 92 (49),
32 182 against 205 (133-138), 256 1010 against 1250 (795-834). A probe, per line: 0 to 1 characters 18-19 against 26, 4 to 12 characters
25-31 against 32-38, from 32 on up to 2 more.

**Costs, in that probe:** lines of 20 to 32 characters 4-5 ns each, and lines of 5 and 35 in turn 4-5.

**Tried on the way:** the first 32 characters of every line, whatever the one before: lines of 32 to 120 characters 63-104 against 49-84. A
limit of 16: lines around 16 characters 41 against 36.

**Still open:** the rest is the interface calls and the view returned by one of them.

## No reference stored for each line (.NET Framework: 1.5x string at 32 and 256)

**Kept (every runtime):** the enumerators keep the current line as a start and a length over the text, and `Current` makes the view. They
stored the view and the text again on every line, and each store of a reference into an object goes through the garbage collector's write
barrier. Two rounds, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET Framework ReadLines | 85-88 / 85 (48-53) | 171-173 / 185-186 (133-141) | 853 / 1013-1015 (818-853) |
| .NET 8 ReadLines | 23-27 / 26-34 (11-13) | 65-66 / 81-85 (82-85) | 327-330 / 465-500 (574-594) |
| .NET 10 ReadLines | 21-22 / 21-22 (10-14) | 59-62 / 69 (78-83) | 321-332 / 417-427 (556-610) |
| .NET 8 ReadLinesAsync | 71-73 / 71-76 (43-47) | 147-151 / 157-161 (151-155) | 676-746 / 737-740 (938-1000) |
| .NET 10 ReadLinesAsync | 56-58 / 59-60 (33-35) | 113-119 / 123-125 (126-143) | 497-502 / 567-571 (789-828) |

A probe gained 1-5 ns per line at every line length from 0 to 1000, from a `StringReader` and from a `StreamReader`.

**Tried on the way:** the start of the enumeration kept out of line: 8 characters on .NET 10 24 against 21-23.
