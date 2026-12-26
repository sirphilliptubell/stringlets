# Insert and Remove: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## Insert (.NET 8: 1.33x at 8, 1.25x at 32)

**Tried, not kept:** allocating the result with `AllocateForFill` and copying the three parts, instead of
`string.Concat` over three spans. Two rounds: .NET 8 level with the committed code (23.7-24.9 against 23.8-23.9 ns
at 8); .NET 10 about 1 ns slower at 8 and 32.

## Insert of short parts (.NET 8: 1.36x string at 8, 1.28x at 32)

**Kept (.NET 8 and later):** when the text before the position, the text after it and the value have at most 16 characters each, they are
copied with loads and stores that may overlap (`ConcatHelpers.Insert`), as in `Concat`, instead of with `string.Concat` over three spans.
Two rounds, twice, ns, after against before (string): .NET 8 8 17.7-18.7 against 23.3-23.8 (17-18.7), 32 20.1-21.3 against 25.7-27.1
(19.3-20.7), 256 55-57 against 56-60 (45-54); .NET 10 level (13-14, 15-16 and 43-45).

A probe, with fully optimized code, of 3 characters at the start, near it, in the middle and at the end, from 1 to 200 characters: 4 to 7
less on both runtimes while every part is short, up to 1.3 more otherwise. With lengths and positions that change on every call: up to 8
characters 28 against 38 on .NET 8 and 24 against 36 on .NET 10, up to 30 32 against 41 and 30 against 41, up to 60 40 against 47 on both.

**Tried, not kept:** an inlined `Insert` that passes the fields of the views: .NET 8 level, .NET 10 20 against 13 at 8.
