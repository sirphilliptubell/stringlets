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

**Kept on .NET 8:** `AllocateForFill`, as `PadLeft` does. Two rounds, ns, after against before (string): 8 15.6-15.8 against 16.9-17.0
(14), 32 17.5-17.9 against 18.9-19.5 (15-16), 256 44-47 against 46-47 (40-42).

**Not on .NET 10:** 8 14.6-14.8 against 13.3-13.7 (12-13), 32 17.0-17.6 against 15.4-17.7 (14-15), 256 41-42 against 42-46 (42-46).

## PadRight of short text (.NET 10: 1.29x string at 8, 1.2x at 32)

**Kept on .NET 10:** text of up to 16 characters is copied with loads and stores that may overlap over `new string(paddingChar, totalWidth)`
(`ConcatHelpers.PadRight`), without a callback or a call for the copy. Longer text goes to `string.Create` as before, in a method of its own that
takes the view's fields. Two rounds, twice, ns, after against before (string): 8 10.5-12.6 against 13.4-15.0 (12-13), 32 15.5-17.9 against
16.3-17.6 (14-16), 256 43-45 against 43-44 (42-46). A probe from 0 to 300 characters, padded by 1 to 1000: 5 to 11 less up to 16 characters, then
0 to 5 less, and at most 1.4 more.

**Tried, not kept:**

- The same with the longer path left in `PadRight`: 32 18-21 against 16-19.
- .NET 8: 8 17-18 against 16-16.6, 32 19-22 against 18-19.5, 256 46-51 against 44-46.

## PadLeft of short text (.NET 10: level with string)

**Tried, not kept:** copying as `PadRight` does. Two rounds, twice, on .NET 10, ns, after against before (string): 8 11.4-12.6 against
12.1-13.1 (12-14), 32 14.9-16.0 against 14.6-16.0, 256 42-44 against 39-42. `PadLeft` has no callback with a state to save.
