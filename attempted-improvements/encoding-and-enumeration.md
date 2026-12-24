# Encoding and enumeration

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## EnumerateRunes (item 26)

**Tried, not kept:** creating each BMP `Rune` without the constructor's second surrogate check (reinterpreting the
`uint`): 1.36/1.12/0.98x against 1.36/1.08/0.97x for the committed code, no change. The gap is a fixed ~3.5 ns at 8
characters; from 32 on the per-rune cost matches string's.

## EncodeToUtf8 and ToUtf8Bytes (items 27, 32, 41)

**Not changed:** both call `Encoding.UTF8.GetBytes` like the string side; the ~2 ns more at 8 characters is the
"always fits" check and the wrapper. `Encoding.TryGetBytes` (.NET 8+) would fold the check into the call, but it can
write part of the destination before failing, and spec `utf8-output` requires the destination unchanged when it is
too short.

## ToUtf8Bytes (.NET 8: 1.59x at 8, 1.52x at 32)

**Kept (.NET 8+):** ASCII text is checked with `Ascii.IsValid` and narrowed with `Ascii.FromUtf16` into an
exact-size array, skipping `Encoding`'s virtual calls and fallback setup. Other text keeps
`Encoding.UTF8.GetByteCount` plus `GetBytes`. Two rounds against the committed code:

| | Committed code | Now |
|---|---|---|
| .NET 8 | 1.45-1.51 / 1.54-1.56 / 0.95-1.01x | 0.93-0.95 / 0.90-0.93 / 0.58-0.62x |
| .NET 10 | 1.34-1.37 / 1.34-1.40 / 0.82-0.94x | 0.78-0.82 / 0.74-0.89 / 0.58-0.62x |

**Tried, not kept:** allocating arrays under 2 KB with `new byte[]` instead of `GC.AllocateUninitializedArray`, which
falls back to that size anyway. Slightly worse in two rounds on both runtimes.

## EncodeToUtf8 / TryEncodeToUtf8 (.NET 10: 1.32x at 8)

**Tried, not kept:** the ToUtf8Bytes ASCII path, run only when the text is all ASCII and fits (so a too-short
destination is never written). Worse in two rounds on both runtimes, for ASCII and non-ASCII text alike. On .NET 8,
for example, 1.15-1.22x against 1.04x at 8; non-ASCII 1.63-1.73x against 1.02-1.03x. Unlike ToUtf8Bytes, which
counts first and then encodes, this path is already one `Encoding.UTF8.GetBytes` call, so the extra `IsValid` scan
only adds work.

## The char enumerator (.NET 8: 1.72x at 32)

**Not tried:** `foreach` over a `string` compiles to an indexed loop whose bounds checks the JIT removes. Ours reads
`_value[_index]` with a check on each `Current`. Removing the check means an unchecked read, which a torn enumerator
(or `Current` before `MoveNext`) would turn into a read outside the string. ADR 0004 rules that out, as it does for
`AsSpan`. .NET 10 is level.

## EnumerateRunes (.NET 8: 1.27x at 8; .NET 10: 1.34x at 8)

**Tried, not kept:** `AggressiveInlining` on `EnumerateRunes` and the enumerator's constructor, so the view isn't
copied to pass it. Two rounds were within noise of the committed code on both runtimes (.NET 8 at 8: 13.2-13.3 against
13.7-14.1 ns; .NET 10: 13.6-14.0 against 13.4-13.5 ns). 32 and 256 are level or faster already.

## GetEnumerator (.NET 8: 1.71x at 8, 1.72x at 32)

**Kept before .NET 10:** `MoveNext` increments `_index` in place (`if (++_index < _end) return true;`) instead of
through a local. Two rounds against the committed code:
- .NET 8: 8 3.4 ns against 4.4-4.5 (string 2.3); 32 15.2-15.5 against 15.9-16.0 (string 10-11); 256 108.3 against
  136.3-136.4 (string 99).
- .NET Framework: 8 4.7 against 4.9-5.1; 256 133.2-134.2 against 137.3; 32 level.

**Not kept on .NET 10:** the same change made 32 slower (14.6-14.7 against 11.9-12.0), so .NET 10 keeps the local.

**Not tried:** an unchecked read in `Current`. The enumerator is a mutable public struct that can be kept in a shared
field, so a torn copy could pair one string with another's end.
