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
