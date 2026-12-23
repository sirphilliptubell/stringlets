# Library-wide changes

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## `[SkipLocalsInit]` (ADR 0004)

**Kept:** `STRINGLET_UNSAFE` in the package, opt-in for Embedded (`StringletAllowUnsafe`, STRINGLET105 without
`AllowUnsafeBlocks`), and `[SkipLocalsInit]` on the five types with `stackalloc` buffers. Two rounds on members with
large buffers: Replace(string) at 256 was faster in all four comparisons (.NET 8: 508-523 against 536-544 ns;
.NET 10: 500-513 against 530-536 ns). Split and non-ASCII casing were within noise; casing at 256 on .NET 8 looked
slower in two rounds, and three more rounds showed that as noise (baseline 101-146 ns, change 107-129 ns). The gain
is small: the 512-byte buffers cost less to zero than the work done in them.

Not affected: the 288-byte zeroing in a `foreach` over `EnumerateSplit` on .NET 8. That is in the caller's frame, and
it zeroes the enumerator's object references, which the runtime always clears.
