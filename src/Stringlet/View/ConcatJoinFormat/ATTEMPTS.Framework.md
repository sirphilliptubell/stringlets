# Concat, Join and Format: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Join (.NET 10: 1.52/1.55/1.31x; .NET 8: about 1.16x)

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

## Concat of two views: fixed costs (3.2x string at 8, 3.1x at 32)

**Kept:** `ConcatFramework` takes the views by reference instead of by value, and the branch that needs spans is out of line
(`ConcatSpans`), so `Concat` has no span locals, which .NET Framework clears on every call. Two rounds on net48, ns: 8 33-35
against 45 (string 14-15); 32 35-42 against 47-49 (16-19); 256 too noisy to tell (75-79 against 72-103). A probe of every
pair of lengths from 0, 1, 4, 16, 128 and 1000 gained 6-19 ns each, also when one view is empty (14 against 23).

**Still open:** about 2.3x string at 8. `Concat` of three and four views still goes through spans.

## Join over an array (1.8x string at 8 and 32, 1.6x at 256)

**Kept (`STRINGLET_UNSAFE`):** the overloads for an array of views go to `JoinArray`, which has no span over the separator, the
array or the parts, writes separators of one or two characters directly, and copies parts of up to 16 characters four at a
time in a loop instead of with `Buffer.MemoryCopy`. Two rounds on net48, ns: 8 52-55 against 102-105 (string 47-51); 32 56-60
against 101-103 (50-55); 256 96-106 against 129-147 (73-81). A probe of 0 to 50 parts of 0 to 1000 characters gained in every
combination but 50 parts of 1000 (level), and is faster than string from ten parts on: ten parts of about 6 characters 88
against 144 (string 106).

**Tried, not kept:** `Buffer.MemoryCopy` for every part: ten parts of 3 characters 99 against 87. The loop for every part: ten
parts of 100 characters 310 against 197.

**Still open:** the overloads that take a span or a list still use `JoinFramework`.

## Concat of three and four views

No reference benchmark covers these; the numbers are from a probe on net48, ns, two parts of half the length around parts of 5.

**Kept (`STRINGLET_UNSAFE`):** `ConcatFramework` for four views, with an empty fourth for three, copies as the one for two views,
with a loop instead of `Buffer.MemoryCopy` for parts of up to 15 characters (`PinnedCopy`). Three views, after against before
(string): 8 41 against 128 (18), 256 66 against 153 (45). Four: 8 42 against 172 (30), 256 67 against 190 (51). Before, three went
through spans in a state tuple, and four through an array of views.

**Tried, not kept:** `PinnedCopy` for `Concat` of two views, `Insert` and `Remove` as well. Quick runs: 1-2 ns less at 8 (`Concat` 31
against 33-35, `Insert` 34-35 against 36, `Remove` 23 against 24-25), level at 32, and `Insert` and `Remove` 0-6 ns more at 256. In
`PadLeft` it was level to 3 ns slower. A limit of 32 characters for the loop: 1-5 ns slower with parts of 24 to 32.

## Concat of an array of views (3x string at five short views), and Join of a list

No reference benchmark covers these; the numbers are from a probe on net48, ns.

**Kept (`STRINGLET_UNSAFE`):** `ConcatViews(Stringlet[])` counts the views with text and then runs `JoinArray` without a separator;
`Join(Stringlet, IEnumerable<Stringlet>)` goes to `JoinArray` as well. After against before (string):

| views x characters | Concat of an array | Concat of an iterator | Join of a list | Join of an iterator |
|---|---|---|---|---|
| 0 | 7 / 23 (10) | 78 / 96 (58) | 36 / 46 (26) | 107 / 112 (39) |
| 5 x 3 | 49 / 149 (48) | 338 / 416 (184) | 77 / 142 (170) | 341 / 392 (201) |
| 5 x 200 | 157 / 257 (149) | 454 / 535 (565) | 198 / 222 (547) | 460 / 473 (580) |
| 100 x 20 | 866 / 2266 (837) | 4036 / 5359 (3016) | 1011 / 1233 (3156) | 3977 / 4298 (3400) |

No combination of 0 to 100 views of 0 to 200 characters got slower.

**Still open:** an iterator is collected in a list and then copied to an array, which costs more than the copy of the text. The
overloads that take a span use `JoinFramework` or spans.

## Join over part of an array (2.7x string for two views)

**Kept (`STRINGLET_UNSAFE`):** `Join(separator, value, startIndex, count)` copies from the pinned strings, as the overloads for a
whole array do, without a span over the array or the parts (`RangeJoin`). No reference benchmark covers it. A probe, ns, after
against before (string), views of 3 characters:

| | 0 views | 2 | 5 | 20 | 100 |
|---|---|---|---|---|---|
| `", "` | 25 / 33 (10) | 38 / 72 (27) | 55 / 109 (58) | 145 / 244 (187) | 657 / 950 (881) |
| `','` | 15 / 33 (10) | 28 / 73 (26) | 43 / 121 (66) | 132 / 262 (204) | 603 / 979 (975) |
| 10 characters | 24 / 32 (10) | 41 / 70 (27) | 63 / 99 (60) | 189 / 259 (202) | 864 / 1016 (1037) |

**Tried, not kept:**

- One method for whole arrays and parts of them: whole arrays 2-18 ns slower. With the separator written after each part instead of
  before it they were level or faster in the probe, but 88-106 against 84-88 at 256 in the `Join` benchmark.
- The new methods on the struct itself. The `Concat` benchmark of two views, whose code was the same, read 40 against 35 ns at 8 in
  each of three runs, and `Join` of a whole array, also the same code, 97-101 against 85-87 at 256. In a nested class `Concat` is
  level (35 / 34 at 8, 59 / 59 at 256) and `Join` 86-90 against 82-84 at 256.

## Concat of two views: where the rest goes (2.3x string at 8)

**Measured, nothing to keep.** A probe on net48, ns, less the 2 of an empty call, two views of 4 characters:

| Step | ns |
|---|---|
| `string.Concat` | 12 |
| `new string('\0', 8)` | 5 |
| The same, both strings pinned and copied with two `Buffer.MemoryCopy` | 16 |
| The same with the ranges checked, views by reference | 18 |
| `Concat` with views by value | 30-31 |
| An empty method with two views by value / by reference | 9 / 1 |

So passing two views by value costs 8 to 10 ns before any work, and `AggressiveInlining` doesn't avoid the copies (28). It is also most of
what `CompareOrdinal` pays over string. Parameters by `in` would avoid it, but change the public API.

## The limit of the loop that copies a part in Join (`ShortJoinCopy`)

**Tried, not kept:** 24 instead of 16. Both ways forced, loop / `MemoryCopy`, ns: three parts of 16 47 / 48, of 24 51 / 56, of 32 57 / 54; 50 parts of 16
511 / 530, of 20 461 / 541, of 24 499 / 497, of 28 545 / 527. The finished build with 24 didn't show it: 50 parts of 20 481 against 475, of 24 514 against 486.

**Nearby thresholds:** `ShortReplaceCopy` in `Replace` has the same two ways and moved to 32, where the finished build did gain. `PinnedCopy.ShortCopy` was not swept.
