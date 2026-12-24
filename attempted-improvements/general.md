# Library-wide changes

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

Attempts on `StringFactory.AllocateForFill`, which several families use, are with Concat, Join and Format:
[every runtime](../src/Stringlet/View/ConcatJoinFormat/ATTEMPTS.md) ("Join (item 20)") and
[.NET Framework](../src/Stringlet/View/ConcatJoinFormat/ATTEMPTS.Framework.md) ("AllocateForFill's span").

## `[SkipLocalsInit]` (ADR 0004)

**Kept:** `STRINGLET_UNSAFE` in the package, opt-in for Embedded (`StringletAllowUnsafe`, STRINGLET105 without
`AllowUnsafeBlocks`), and `[SkipLocalsInit]` on the five types with `stackalloc` buffers. Two rounds on members with
large buffers: Replace(string) at 256 was faster in all four comparisons (.NET 8: 508-523 against 536-544 ns;
.NET 10: 500-513 against 530-536 ns). Split and non-ASCII casing were within noise; casing at 256 on .NET 8 looked
slower in two rounds, and three more rounds showed that as noise (baseline 101-146 ns, change 107-129 ns). The gain
is small: the 512-byte buffers cost less to zero than the work done in them.

Not affected: the 288-byte zeroing in a `foreach` over `EnumerateSplit` on .NET 8. That is in the caller's frame, and
it zeroes the enumerator's object references, which the runtime always clears.

## Static constructors

**Found earlier (change `netframework-fast-path`):** `StringletHashing` had an explicit static constructor, so it
lost `beforefieldinit` and every call read its strategy field behind an initialization check. That cost about 7 ns
per slice hash on .NET Framework (1.64 / 1.57 of string); field initializers plus a direct 64-bit check brought it
to 1.00 / 1.36. The rule is in [CLAUDE.md](../CLAUDE.md): no static constructors on types hot methods use, and
one-time setup that needs one goes in a separate class only its users reference.

## CopyTo and ToCharArray on .NET Framework (CopyTo 1.35x at 8 and 32, 1.2x at 256)

**Kept:**

- `CopyTo(int, char[], int, int)` and `ToCharArray(int, int)`: string's own copy of the range, instead of a portable span
  copy (all builds for netstandard2.0). A probe, ns, after against before (string): `CopyTo` 8 9 against 25 (7), 256 17 against
  39 (15); `ToCharArray` 8 11 against 38 (10), 256 37 against 67 (35).
- `CopyTo(Span<char>)`: from the pinned string with `PinnedCopy` (`STRINGLET_UNSAFE`). Two rounds on net48, ns: 8 22-23 against 30
  (`AsSpan().CopyTo` on a string 21); 32 24-25 against 31 (22); 256 31 against 44 (35-36).

`TryCopyTo` still copies through spans. `ToCharArray()` already used string's own copy.
