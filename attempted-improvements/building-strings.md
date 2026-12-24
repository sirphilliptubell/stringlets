# Building strings

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## IsNormalized and Normalize (items 31, 33, 44)

**Kept:** on .NET 10+, `IsNormalized` on non-ASCII text checks the span (`MemoryExtensions.IsNormalized`, new in
.NET 10) instead of copying the view to a string first. The extra allocation (+40/+88/+536 B) is gone. Time is level:
1.07/1.04/1.14x against 1.11/1.10/1.10x for the committed code in the same session.

**Tried, not kept:** `Normalize` on .NET 10+ through the span APIs (`IsNormalized`, then `GetNormalizedLength` and
`TryNormalize` into the result). This removes the copy, but the span normalization is much slower than
`string.Normalize`: 405/692/1303 ns against 154/185/467 ns at 8/32/256. `Normalize` keeps copying to a string. Item
31 (ASCII text at 256, 1.29x stored) read 1.07-1.09x in this session and was not changed.

## PadLeft and PadRight (items 36, 39)

**Kept for PadLeft:** writing the result through `StringFactory.AllocateForFill` (no state struct) instead of
`string.Create` with a 24-byte state. Two alternating rounds of quick runs: 1.01-1.04x at 8 and 0.85-1.03x at 32,
against 1.14-1.33x and 1.18-1.52x for the committed code; 256 unchanged.

**Not kept for PadRight:** the same change measured no better in two alternating rounds (1.16-1.22x against
0.98-1.05x at 8). In those rounds the committed `PadRight` was level anyway.

## PadLeft / PadRight

**Not tried:** measured level on both runtimes (within 2-5 ns of string at every length).

## IsNormalized and Normalize on .NET Framework (52-55x string at 256)

`string.IsNormalized` on .NET Framework is nearly free for ASCII text: the string caches whether it is ASCII. A view
of part of a string can't use that flag, so it scans.

**Kept (`STRINGLET_UNSAFE`):** the scan (`IsAsciiView`) reads eight characters at a time as two 64-bit values from the
pinned string, after checking the copied fields against their own string. Two rounds on net48 against the committed
code: IsNormalized 32 8.0-8.8 ns against 20.6-21.1, 256 20.6-20.7 against 150.2-151.3; Normalize 32 12.3-12.4
against 24.8-25.9, 256 27.2-27.6 against 150.3-150.9 (string about 3 ns at every length). Non-ASCII text gains too:
IsNormalized at 256 600 against 729-734, Normalize 1088-1109 against 1217-1249. 8 level.
