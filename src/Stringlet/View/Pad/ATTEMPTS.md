# PadLeft and PadRight: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

## PadLeft and PadRight (items 36, 39)

**Kept for PadLeft:** writing the result through `StringFactory.AllocateForFill` (no state struct) instead of
`string.Create` with a 24-byte state. Two alternating rounds of quick runs: 1.01-1.04x at 8 and 0.85-1.03x at 32,
against 1.14-1.33x and 1.18-1.52x for the committed code; 256 unchanged.

**Not kept for PadRight:** the same change measured no better in two alternating rounds (1.16-1.22x against
0.98-1.05x at 8). In those rounds the committed `PadRight` was level anyway.

## PadLeft / PadRight

**Not tried:** measured level on both runtimes (within 2-5 ns of string at every length).

## PadRight (1.29x string at 8 and 1.2x at 32 on .NET 8 and .NET 10)

**Tried, not kept:** `new string(paddingChar, totalWidth)`, which allocates and fills in one runtime call, and the view copied over
it. Two rounds, ns, after against before (string): .NET 8 8 16.2-16.4 against 16.5-16.9 (14), 32 19.1-19.6 against 18.5-19.1 (16),
256 61-62 against 44-47 (40-47); .NET 10 8 13.8-14.3 against 14.3-14.5 (12), 32 14.7-15.1 against 15.6-15.8 (15), 256 54-55 against
41-43 (42). The characters that are written twice cost more than the callback of `string.Create` that it saves.
