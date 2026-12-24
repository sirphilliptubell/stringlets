# Building strings

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## Join (item 20)

**Goal:** 1.45x at 8, 1.48x at 32: four parts joined with `", "`, about 13 ns more than `string.Join`.

**Tried, not kept:** `StringFactory.AllocateForFill` allocating with `new string('\0', n)` (the runtime skips the fill
for `'\0'`) instead of `string.Create` with an empty delegate: 1.52/1.59/1.35x against 1.47/1.49/1.28x for the committed
code in the same session, no gain. That helper is used by six members, so the result applies to them too.

**Not tried, needs a decision:** each part's `AsSpan()` checks `_start` and `_length` against its string. An unchecked
span (`MemoryMarshal.CreateReadOnlySpan` over `Unsafe.Add`) would remove that from every member, but a torn `Stringlet`
(a 16-byte struct read while another thread writes it) would then read outside its string instead of throwing.
`Memory<T>.Span` keeps its check for the same reason.

## IsNormalized and Normalize (items 31, 33, 44)

**Kept:** on .NET 10+, `IsNormalized` on non-ASCII text checks the span (`MemoryExtensions.IsNormalized`, new in
.NET 10) instead of copying the view to a string first. The extra allocation (+40/+88/+536 B) is gone. Time is level:
1.07/1.04/1.14x against 1.11/1.10/1.10x for the committed code in the same session.

**Tried, not kept:** `Normalize` on .NET 10+ through the span APIs (`IsNormalized`, then `GetNormalizedLength` and
`TryNormalize` into the result). This removes the copy, but the span normalization is much slower than
`string.Normalize`: 405/692/1303 ns against 154/185/467 ns at 8/32/256. `Normalize` keeps copying to a string. Item
31 (ASCII text at 256, 1.29x stored) read 1.07-1.09x in this session and was not changed.

## Format (item 24)

**Not changed:** `Format` copies a view that is not its whole string, because `string.Format` takes only a `string`
(or a `CompositeFormat`, parsed beforehand). Hence the extra allocation and time. Removing it needs a composite-format
parser over a span, feeding `DefaultInterpolatedStringHandler`, that matches `string.Format` exactly (escapes,
alignment, format strings, `ICustomFormatter`, error cases). Too large and too risky for an unattended change.

## PadLeft and PadRight (items 36, 39)

**Kept for PadLeft:** writing the result through `StringFactory.AllocateForFill` (no state struct) instead of
`string.Create` with a 24-byte state. Two alternating rounds of quick runs: 1.01-1.04x at 8 and 0.85-1.03x at 32,
against 1.14-1.33x and 1.18-1.52x for the committed code; 256 unchanged.

**Not kept for PadRight:** the same change measured no better in two alternating rounds (1.16-1.22x against
0.98-1.05x at 8). In those rounds the committed `PadRight` was level anyway.

## Concat (item 40)

**Not changed:** `Concat` of two views already calls `string.Concat(ReadOnlySpan<char>, ReadOnlySpan<char>)`. The
~2.5 ns over string at 8 characters is the two bounds-checked `AsSpan()` calls: the unchecked-span decision noted
under Join.

## Concat (.NET 8: 1.40x at 8, 1.36x at 32)

**Tried, not kept:** `AggressiveInlining` on `Concat(Stringlet, Stringlet)`, so the views aren't copied to pass
them. Two rounds were within noise on both runtimes: on .NET 8, 1.31-1.47x against 1.32-1.64x at 8, and
1.33x against 1.15-1.17x at 32.

## Insert (.NET 8: 1.33x at 8, 1.25x at 32)

**Tried, not kept:** allocating the result with `AllocateForFill` and copying the three parts, instead of
`string.Concat` over three spans. Two rounds: .NET 8 level with the committed code (23.7-24.9 against 23.8-23.9 ns
at 8); .NET 10 about 1 ns slower at 8 and 32.

## PadLeft / PadRight

**Not tried:** measured level on both runtimes (within 2-5 ns of string at every length).

## Join (.NET 10: 1.52/1.55/1.31x; .NET 8: about 1.16x)

**Kept:** a separator of one or two characters (`", "`) is written with direct stores instead of a `CopyTo` call per
part, and the lengths are summed by index instead of copying each 16-byte view in a `foreach`. Two rounds against the
committed code:

| (ns) | .NET 8 | .NET 10 | .NET Framework |
|---|---|---|---|
| 8 | 36.0-36.3 against 46.3-46.7 (string 39) | 31.9-32.6 against 42.9-43.7 (string 28.5-28.9) | 162.9-166.3 against 195.4-196.2 (string 47-49) |
| 32 | 36.8-37.2 against 48.1-49.8 (string 42-46) | 33.1-34.5 against 42.9-46.2 (string 28-29) | 160.7 against 225.0-225.9 |
| 256 | 62.3-64.3 against 70.5-75.4 (string 66-70) | 56.8-61.6 against 67.3-70.4 (string 54-55) | 197.9-213.1 against 256.3-265.0 |

**Still open:** .NET 10 about 1.1-1.2x; .NET Framework 2.6-3.4x.

**Kept (.NET Framework, `STRINGLET_UNSAFE`):** Join copies each part and the separator with `Buffer.MemoryCopy` from
pinned strings instead of portable span copies, which are managed loops there. Each view is copied to a local and its
range checked against that local's string; each copy is bounded by the room left in the result, so a torn view
throws instead of writing past it. Two rounds against the committed code on net48: 8 84.2-84.7 ns against
164.1-164.3; 32 83.7-85.5 against 160.0-163.9; 256 110.0-117.8 against 197.9-201.3 (string 45-52 / 49-52 / 69-97).
Builds without the symbol (Stringlets.Embedded without the opt-in) keep the span copies.

## Concat of two views on .NET Framework (about 7x string)

**Kept (`STRINGLET_UNSAFE`):** `ConcatFramework` checks both views' ranges against their own strings (copied to locals)
and copies them with `Buffer.MemoryCopy` into `new string('\0', n)`. Without the opt-in, the netstandard2.0 build uses
`AllocateForFill` and `StringFactory.Copy` instead of `StringFactory.Create` with a state tuple. Two rounds on net48:
8 43.9-44.6 ns against 101.2-103.7; 32 47.0-47.5 against 103.9-107.1; 256 69.3-80.4 against 139.5-143.7 (string 13-15
/ 15-19 / 40-50). Join level.

**Tried on the way, not kept:**
- `AllocateForFill` plus `StringFactory.Copy` alone, with the opt-in: 71-75 ns at 8. `AllocateForFill` gets its span
  through `Memory<char>.Span`, which is slow on .NET Framework, and each `AsSpan()` builds a portable span.
- A helper `CopyFramework(Stringlet, char*, int)` shared by Concat and Join: Join 8-20 ns slower at 8 and 32 even with
  `AggressiveInlining`, and still about 10 ns slower with Join's own loop restored while the helper existed (not
  understood; removing the helper made Join level again).

**Still open:** .NET Framework Concat about 3.3x string; the remaining cost is probably the pinning and the checks.

## AllocateForFill's span on .NET Framework

**Tried, not built:** reusing the new string's `ReadOnlySpan<char>` as a `Span<char>` (same layout) instead of
`MemoryMarshal.AsMemory(...).Span`, which is slow on .NET Framework (about 25 ns per call, judging by the Concat
steps above). `Unsafe.As<ReadOnlySpan<char>, Span<char>>` doesn't compile on netstandard2.0 (CS9244: the Unsafe
package's type parameters don't allow ref structs), and a pointer cast of a span local takes the address of a managed
type, which older C# compilers (Stringlets.Embedded consumers) reject. `MemoryMarshal.CreateSpan` isn't in the
netstandard2.0 System.Memory. Members that need the speed copy from pinned strings instead (Join, Concat).

## Remove and Insert on .NET Framework (about 7x and 5.5x string)

**Kept (`STRINGLET_UNSAFE`):** as Concat: the fields are copied to locals and checked against their own strings
(including the index and count against the local length), and each `Buffer.MemoryCopy` is bounded by the room left in
`new string('\0', n)`. Two rounds on net48 against the committed code:
- Remove: 8 23.7-24.9 ns against 90.8-91.4; 32 24.4-26.3 against 93.0-94.6; 256 34.5-35.7 against 107.7-130.5
  (string 8-12 / 12 / 24-25).
- Insert: 8 44.0-46.0 against 125.5-126.5; 32 46.4-49.4 against 128.3-128.8; 256 69.3-70.1 against 154.5-163.6
  (string 18-19 / 18-21 / 45-47).

## IsNormalized and Normalize on .NET Framework (52-55x string at 256)

`string.IsNormalized` on .NET Framework is nearly free for ASCII text: the string caches whether it is ASCII. A view
of part of a string can't use that flag, so it scans.

**Kept (`STRINGLET_UNSAFE`):** the scan (`IsAsciiView`) reads eight characters at a time as two 64-bit values from the
pinned string, after checking the copied fields against their own string. Two rounds on net48 against the committed
code: IsNormalized 32 8.0-8.8 ns against 20.6-21.1, 256 20.6-20.7 against 150.2-151.3; Normalize 32 12.3-12.4
against 24.8-25.9, 256 27.2-27.6 against 150.3-150.9 (string about 3 ns at every length). Non-ASCII text gains too:
IsNormalized at 256 600 against 729-734, Normalize 1088-1109 against 1217-1249. 8 level.
