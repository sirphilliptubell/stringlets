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

## Fallbacks inside a method on .NET Framework

The members that read the string directly on .NET Framework often keep the span code for other runtimes in an `else`. Its locals
cost time on every call even though that branch never runs there: `TryCopyTo(Span)` took 21-22 ns with the fallback and 13 without
(24 before the change that copies from the pinned string), and `CompareOrdinal` over ranges 28 against 19-22. So either the direct
code runs on every runtime that loads the netstandard2.0 build (it is correct there, only not tuned), or the fallback goes in a
`NoInlining` method.

**Kept:** `CopyTo(Span)` and `TryCopyTo(Span)` without the fallback (`STRINGLET_UNSAFE`). `CopyTo`, quick runs on net48, ns, after
against before (string): 8 20.4-20.7 against 22.1-22.2 (20.2-20.6), 32 21.7-22.0 against 23.8-24.4 (21.9-22.3), 256 29 against 36
(35). `TryCopyTo`, a probe: 8 13.6 against 24.1, 2000 85 against 151, a destination that is too short 8.3 against 13.6.

**Kept as well (all builds for netstandard2.0):** `IsNullOrWhiteSpace` and `ToCharArray()` without the fallback. Quick runs on net48,
ns, after against before (string): `IsNullOrWhiteSpace` 8 6.6 against 10.4-10.6 (17.4-17.8), 32 26 against 29 (72), 256 142-143
against 146-148 (525); `ToCharArray` 8 9.5-9.8 against 12.5-12.7 (7.3-8.3), 32 12.5-12.8 against 14.1-15.8 (10.4-11.1), 256 36-37
against 43-45 (34-43).

**Tried, not kept:** the same in `Equals`, `IndexOf(char)`, `LastIndexOf(char)`, `IndexOfAny`, `LastIndexOfAny`, `PadLeft` and
`PadRight`: level in a probe at 1, 8, 32 and 256 characters. In `Remove(int, int)` 27 against 23 at 32 and 49 against 41 at 256. So a
fallback doesn't always cost something: measure each member.

**Adding methods to the struct can slow others on .NET Framework:** with two or three new private methods on `Stringlet`, members
whose code hadn't changed and which don't call them read 5-14 ns slower in the benchmarks (`Concat` of two views, `Join` of an array),
in every run, though not in a probe. In a nested class the difference was gone or small. The likely cause is where the runtime places
methods and their entry points; that isn't confirmed. When an unrelated member gets slower, try the new methods in a nested class.

## Create from memory (1.5-1.7x string on .NET Framework at 8 and 32)

**Kept:** `Create(ReadOnlyMemory<char>)` calls `MemoryMarshal.TryGetString` itself, and copies in a method of its own. It called `TryCreate`,
which copied the 16-byte memory and passed the view back through memory, and its span local was cleared on every call. Two rounds, ns, after
against before (string): .NET Framework 13.5-13.9 against 30.2-30.6 at every length (18, 20, 43-45); .NET 8 6.0-6.7 against 6.0-6.4;
.NET 10 2.0 against 5.8-6.4.

## Parsing integers (.NET 8: 1.2x string)

**Kept (.NET 8 and later):** `ParseInt32()`, `TryParse(out int)` and the others without a style read plain digits, with a minus sign before
them or not, in a loop of their own. Anything else, and a number that doesn't fit, goes to the runtime's parser, which gives the exception
too. The 64-bit loops take two digits a step. Two rounds, ns, after against before (string):

| | .NET 8 | .NET 10 |
|---|---|---|
| Byte, 3 digits | 6 / 11 (8-9) | 5 / 10 (9-10) |
| SByte, 3 digits | 6 / 12 (10-12) | 5 / 11 (11-12) |
| Int16, 5 digits | 6-7 / 14-19 (13-14) | 6 / 13-14 (12-13) |
| UInt16, 5 digits | 7 / 12-13 (10-11) | 6 / 11-12 (12-13) |
| Int32, 10 digits | 11-12 / 16-17 (14-16) | 9 / 14 (15) |
| UInt32, 10 digits | 11-12 / 15 (13-14) | 9-10 / 14 (17) |
| Int64, 19 digits | 15 / 23-24 (22-23) | 14-15 / 22 (21-24) |
| UInt64, 20 digits | 15 / 23 (20-21) | 11 / 22 (25) |

**Costs, in a probe:** text with white space or a plus sign, and text that isn't a number, about 1 ns more; eleven digits for an `int`, 12.

**Tried on the way:**
- Without the inlined look at the first and last character: text that isn't plain digits 3-10 ns more, plain digits 1-2 ns less.
- One digit a step for 64 bits: 19 digits on .NET 8 28 against 25 before the change.

## IsNullOrWhiteSpace (.NET 10: 1.4x string at 8)

**Kept (.NET 8 and later):** the first character is tested by itself, and up to 8 characters one at a time, before the search for all white
space, which has a cost to start and on .NET 8 has no vectors below 8 characters. White space outside ASCII goes to the search at once.
The benchmark holds spaces only: .NET 10 8 6.0-6.2 against 7.4-7.8 (5.4-5.8), .NET 8 8 level. A probe with fully optimized code, ns, after
against before (string):

| | .NET 8 | .NET 10 |
|---|---|---|
| a word, any length | 5.7 / 10-11 (3.0) | 4.4 / 6-10 (3.0) |
| 1 space | 5.8 / 10 (3.0) | 4.4 / 6.0 (2.8) |
| 4 spaces | 7.4 / 24 (5.3) | 6.1 / 8.2 (5.3) |
| 6 spaces | 8.6 / 34 (7.0) | 7.7 / 9.9 (6.8) |

**Costs:** more white space than that: 2-4 ns in the probe, 1 ns in the benchmark (32 6-9 against 5.5-8, string 18-33). Text that starts with
white space outside ASCII 2-4 ns.

**Tried on the way:** one character at a time up to 12: on .NET 8 11.5 against 9.6 at 12 characters. White space outside ASCII one character
at a time too: 8 of them on .NET 10 29 against 13.

## ToString (.NET Framework: 1.2-1.4x Substring at 8)

**Tried, not kept:** `AggressiveInlining`. .NET Framework 8 9.7-9.9 against 11.7-16.2 (8.2-8.7) but 32 13.7-14.4 against 13.5-13.8; .NET 8 8
10.2-10.5 against 9.4-9.8, 32 11.8-11.9 against 13.1-13.7; .NET 10 level. Not worth the larger callers. The method is two checks and
`Substring`, so what is left is the call.

## IsNullOrWhiteSpace takes the view's fields (.NET 8: 1.4x string at 8)

**Kept (.NET 8 and later):** the public method is an inlined wrapper that passes the string, the start and the length to a private one, in
registers. Passed as a view, the 16 bytes go through a copy on the stack, since Windows x64 passes larger structs by reference to a copy.
Two rounds, ns, after against before (string): .NET 8 8 5.2-5.3 against 6.9-8.0 (6.4-7.1), 32 7-8 against 9 (33), 256 20-22 against 22 (205);
.NET 10 8 5.5 against 6.0-6.1 (5.7), 32 5.8-5.9 against 6.5-6.7 (18-23), 256 16.3 against 16.6-17.1 (145-151).

## RemovePrefix and RemoveSuffix ignoring case (.NET 8: 1.2x string at 8)

**Kept (.NET 6 and later):** `TryRemovePrefix` and `TryRemoveSuffix` compare the spans themselves, as they did for ordinal, instead of
through `StartsWith` and `EndsWith`, which were passed the views again and check the comparison type once more. Two rounds, ns, after against
before (string): `RemovePrefix` on .NET 8 8 10 against 14 (12-14), 32 14 against 16.5 (15.7), 256 31 against 34 (48-52); `RemoveSuffix` the
same within 1. .NET 10 6.1-6.6 against 6.8-7.5 at 8 (12-13), level from 32 on. Ordinal within 0.5 on both.
