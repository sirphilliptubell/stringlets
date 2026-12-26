# Concat, Join and Format: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## Join (item 20)

**Goal:** 1.45x at 8, 1.48x at 32: four parts joined with `", "`, about 13 ns more than `string.Join`.

**Tried, not kept:** `StringFactory.AllocateForFill` allocating with `new string('\0', n)` (the runtime skips the fill
for `'\0'`) instead of `string.Create` with an empty delegate: 1.52/1.59/1.35x against 1.47/1.49/1.28x for the committed
code in the same session, no gain. That helper is used by six members, so the result applies to them too.

**Not tried, needs a decision:** each part's `AsSpan()` checks `_start` and `_length` against its string. An unchecked
span (`MemoryMarshal.CreateReadOnlySpan` over `Unsafe.Add`) would remove that from every member, but a torn `Stringlet`
(a 16-byte struct read while another thread writes it) would then read outside its string instead of throwing.
`Memory<T>.Span` keeps its check for the same reason.

## Format (item 24)

**Not changed:** `Format` copies a view that is not its whole string, because `string.Format` takes only a `string`
(or a `CompositeFormat`, parsed beforehand). Hence the extra allocation and time. Removing it needs a composite-format
parser over a span, feeding `DefaultInterpolatedStringHandler`, that matches `string.Format` exactly (escapes,
alignment, format strings, `ICustomFormatter`, error cases). Too large and too risky for an unattended change.

## Concat (item 40)

**Not changed:** `Concat` of two views already calls `string.Concat(ReadOnlySpan<char>, ReadOnlySpan<char>)`. The
~2.5 ns over string at 8 characters is the two bounds-checked `AsSpan()` calls: the unchecked-span decision noted
under Join.

## Concat (.NET 8: 1.40x at 8, 1.36x at 32)

**Tried, not kept:** `AggressiveInlining` on `Concat(Stringlet, Stringlet)`, so the views aren't copied to pass
them. Two rounds were within noise on both runtimes: on .NET 8, 1.31-1.47x against 1.32-1.64x at 8, and
1.33x against 1.15-1.17x at 32.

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

## Concat and Join of a List of views

No reference benchmark covers these; the numbers are from a probe, ns, after against before (string), views of 3 characters.

**Kept:** `Concat(IEnumerable<Stringlet>)` reads a `List<Stringlet>` through `CollectionsMarshal.AsSpan` on .NET 8 and later, and
copies it once instead of twice on the others; `Join` reads it the same way on .NET 8 and later.

| | 0 views | 2 | 5 | 100 |
|---|---|---|---|---|
| Concat, .NET 10 | 7 / 18 (13) | 29 / 77 (74) | 45 / 99 (129) | 591 / 836 (1685) |
| Concat, .NET 8 | 8 / 23 (16) | 26 / 78 (68) | 43 / 103 (125) | 577 / 831 (1763) |
| Concat, .NET Framework | 19 / 39 (42) | 53 / 86 (90) | 79 / 110 (153) | 782 / 918 (2358) |
| Join, .NET 10 | 15 / 17 (9) | 33 / 50 (25) | 50 / 75 (65) | 671 / 813 (981) |
| Join, .NET 8 | 15 / 17 (9) | 32 / 49 (25) | 49 / 77 (58) | 663 / 808 (868) |

Collections of other types are level. They still cost up to twice what `string` takes for a few short views, because they are
collected in a list and copied to an array first.

**Tried, not kept:**

- A pooled array instead of that list and array: five views 210 against 255 on .NET 10, but none 60 against 44, and 100 views level
  to 10% slower (.NET 8 2939 against 2670).
- `values is List<Stringlet>` in `Concat`: 2-9 ns more for every other type of collection, which the exact type doesn't cost.

## Format of long formats (.NET 8 1.3x string at 256, .NET 10 1.3x; twice the allocation)

**Kept (.NET 8 and later):** `FormatPlain` formats without copying the format, from 64 characters on. It looks at the whole format first and
leaves anything unusual to `string.Format`, so it needs no copy of the rules for errors, and no argument is asked twice. It asks arguments
for their text in `string.Format`'s order, not through `DefaultInterpolatedStringHandler`, which never ends when an argument's
`TryFormat` always returns false. Two rounds, ns: 256 .NET 8 118-119 against 178-182 (string 122-155), .NET 10 116-119 against 150-164
(112-115), with one allocation instead of two. A probe with a format of 90 characters and three arguments: 133-151 against 152-160.

**Tried, not kept:** the same for short formats. An argument that is a string gained (.NET 10 48 against 78 in a probe), but one number in 8
characters took 48-50 against 44-45 on .NET 10 and 63 against 54-58 on .NET 8 in the benchmark. Finding the braces with a plain loop
didn't change that. `string.Format` gains much from profile-guided optimization, so a probe without it is misleading here.
On .NET Framework every format up to about 40 characters was 6-60% slower.

**Tried on the way:**
- More than a comparison and a call in the overloads: short formats 5-8 slower, since the JIT no longer inlines them.
- Reading an item's width through `ref` and `out` locals: 5 to 15 more for formats without a width.

**Costs:** a long format with something that is left to `string.Format` is looked at twice, 35 to 55 in the probe.

## Concat of two short views (.NET 8: 1.4x string at 8 and 32; .NET 10: 1.15-1.25x)

**Kept (.NET 8 and later):** when both views have at most 16 characters, the result is allocated with `new string('\0', n)` and each part is
copied with two loads and two stores that may overlap (`ConcatHelpers.Two`), without a call for each part. Longer ones go to `string.Concat`
as before. Two rounds, twice, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET 8 | 14.7-16.0 / 16.6-17.6 (12.2-13.5) | 17.1-19.1 / 18.1-20.3 (12-16) | 44-50 / 43-49 (38-46) |
| .NET 10 | 12.8-12.9 / 15.9-16.2 (11.9-13.5) | 14.3-14.5 / 16.6-22.1 (14.8-16.9) | 43-45 / 43-45 (41-52) |

A probe of pairs from 1 to 200 characters: 2 to 4 less when both are short, on .NET 8 0 to 2 less and on .NET 10 0 to 1 more otherwise. With
lengths that change on every call: up to 8 characters 22 against 25 and 20 against 24, up to 20 25 against 28 and 24 against 28, up to 60 level.

**Tried, not kept:** an inlined `Concat` that passes the six fields in place of the views, two of them on the stack, to a method that returns the string:
.NET 8 18.4-19.0 against 16.6-18.0 at 8, .NET 10 level. `Insert` the same way: .NET 8 level, .NET 10 20 against 13 at 8 and 23 against 16 at 32.

**Still open:** .NET 8 2-3 ns over string at every length. .NET 10 does the same work without them.

## Concat of three short views

No reference benchmark covers it; the numbers are from a probe with fully optimized code, ns, after against before (string).

**Tried, not kept (.NET 8 and later):** the copy that `Concat` of two views uses, when all three have at most 16 characters. With the same lengths
on every call: .NET 10 19-23 against 26-29 (18.5-21), .NET 8 25-27 against 27-29 (17-19). With lengths that change on every call it gained
nothing up to 20 characters (.NET 10 29.6 against 29.4 and 33.0 against 33.3) and cost 2 up to 60 (45-46 against 43-44), likely because three
branches on the length are predicted worse than two.
