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

## Replace(string, string) with a one-character old value (item 21)

**Kept:** when the old value is one character, all its positions are collected in one vectorized pass
(`SplitArray.CollectChar`, as `Split` does) instead of one `IndexOf` call per match, after a plain `IndexOf` check so
text without a match returns at once. Quick run against the committed code in the same session: 0.73/0.87/0.72x
(was 1.41/1.37/1.24x) at 8/32/256. Without that first check, text with no match went from 8.8 to 21 ns, paying for
the collector's stack buffer and `finally` block. Adds a differential test over long, match-dense text.

## Replace(char, char) (item 30)

**Tried, not kept:** copying with `new string(span)` and then replacing in place in the new string (no `string.Create`
delegate): 1.27/1.67/1.54x against 1.11/1.17/1.19x for the committed code in the same session. The current code
(search, then copy the prefix and `Replace` the rest straight into the result) is already close to string, and in
this session's baseline it was level at 8 and 256 and within 1.2x at 32.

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

## Replace(char, char) (.NET 8: 1.70x at 8; .NET 10: 1.37x at 8)

At 8 characters the text holds no space, so both sides search and return the original. **Kept on .NET 10:**
`Replace` only searches; building the result is a method of its own, written in place with `AllocateForFill`
instead of `string.Create` and its state. Two rounds against the committed code: 0.99-1.05 / 1.12-1.19 /
1.12-1.18x (was 1.33-1.39 / 1.13-1.53 / 1.17-1.41x).

**Not kept on .NET 8:**
- The same split brought 8 to 1.06-1.15x (from 1.51-1.61x).
- But it made replacing slower in three alternating rounds: 1.30-1.31x against 1.09-1.14x at 32, and 1.24-1.79x
  against 0.94-1.10x at 256.
- With `AllocateForFill` as well, 32 was 1.46-1.55x.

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

## Replace(string, string): short new values written directly

**Kept:** `BuildReplacement` writes a new value of one or two characters with direct stores instead of a `CopyTo`
call per match, as Join and ReplaceLineEndings now do. Two rounds against the committed code (benchmark: `" "` to
`", "`):
- .NET 8: 32 71.2-72.8 ns against 82.4-85.9; 256 345.6-355.6 against 489.5-497.8. 8 level.
- .NET 10: 256 325.1-332.9 against 472.7-473.3; 32 63.9 and 91.1 against 74.0-76.6 (one outlier); 8 level.
- .NET Framework: 32 309.9-310.0 against 360.3-365.7; 256 1516-1541 against 2116-2121.
- Ignore-case replacement ("E" to "3") at 256: .NET 8 191-200 against 210-215, .NET 10 about 180 against 224.

**Kept (.NET Framework, `STRINGLET_UNSAFE`):** Join copies each part and the separator with `Buffer.MemoryCopy` from
pinned strings instead of portable span copies, which are managed loops there. Each view is copied to a local and its
range checked against that local's string; each copy is bounded by the room left in the result, so a torn view
throws instead of writing past it. Two rounds against the committed code on net48: 8 84.2-84.7 ns against
164.1-164.3; 32 83.7-85.5 against 160.0-163.9; 256 110.0-117.8 against 197.9-201.3 (string 45-52 / 49-52 / 69-97).
Builds without the symbol (Stringlets.Embedded without the opt-in) keep the span copies.

**Kept (.NET Framework, `STRINGLET_UNSAFE`):** `StringFactory.Copy` copies one checked span into another with
`Buffer.MemoryCopy` on .NET Framework (a plain `CopyTo` elsewhere, inlined), and `BuildReplacement` uses it for the
text between matches and for longer new values. Two rounds on net48: 32 265.8-267.6 ns against 312.7-314.2; 256
1096-1115 against 1522-1527 (string 1086-1107: now level); 8 level.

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

## Replace(char, char) on .NET 8, one method written in place

**Tried, not kept:** keeping `Replace` one method (the split was slower before) but building the result with
`AllocateForFill` instead of `string.Create` and its state tuple. Two rounds: 8 7.7 ns against 8.9-10.0 (string
5.9), but 32 34.5-35.6 against 25.2-26.2 and 256 67.0-67.8 against 52.4-60.9. On .NET 8, writing into an
`AllocateForFill` result has now lost to `string.Create` in three members (here, the casing `CaseConverted`, and the
split Replace above); on .NET 10 it wins.

A probe of the allocation alone on .NET 8 (copy 8/32/256 characters into the new string): `string.Create` with state 9.6 / 10.8 / 39.9 ns, the `AllocateForFill` pattern 11.5 / 13.0 / 39.2. That is about 2 ns, not the 9 ns lost at 32, so the rest is elsewhere (code layout or inlining around the call).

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
