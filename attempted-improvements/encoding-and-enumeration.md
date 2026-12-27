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

**Not worth an API change:** an enumerator that isn't `IDisposable`, so that `foreach` has no try/finally around the loop. A probe, ns at 8
/ 32 / 256: .NET Framework 20 / 35 / 162 against 7 / 19 / 133 now, .NET 8 6 / 18 / 139 against 6 / 15 / 109. .NET 10 gained in the
probe (108 against 143 at 256), which runs without profile-guided optimization; with it, the benchmark already reads 104.

## EncodeToUtf8 / TryEncodeToUtf8 (.NET Framework: 2.1x at 8, 2.9x at 32 and 256)

**Kept:** `Utf8Core.Framework.cs` encodes a view from its pinned string, four ASCII characters at a time, and other
characters one at a time. The committed code read and wrote portable spans. Two rounds, in ns:

| | 8 | 32 | 256 |
|---|---|---|---|
| Committed code | 54 | 109 | 569 |
| Now | 29 | 36 | 118 |
| string | 25-26 | 37-41 | 195-212 |

The "NonAscii" benchmark's numbers are nearly the same. A probe with other text, before against after: all accented words
at 32 characters 122 against 72 ns; Chinese at 256 1752 against 621; emoji at 256 1216 against 462. A destination of
exactly the right size is counted first, which costs 5-55 ns more up to 256 ASCII characters.

**Tried, not kept:**

- The runtime's pointer encoder (`Encoding.UTF8.GetBytes(char*, ...)`) over a pinned span: level at 8 (54 ns), 67-69 at
  32, 227 at 256, and slower than the committed code on accented text (702 against 627 ns at 256).
- Pinning the span in `Utf8Core.GetByteCount` and `Encode`, which the builders also use. Pinning a span costs about 20 ns,
  so `StringletBuilder` got slower up to 8 characters (`GetUtf8ByteCount` 101-105 against 81-91 ns).

The entry below tries the builders again.

## ValueStringletBuilder.TryEncodeToUtf8 (.NET Framework)

No string counterpart; the goal is the gain that views got above. Probe numbers in ns, best of 15, three rounds.

**Kept:** `Utf8Core.TryEncode` pins the span from 48 characters on. ASCII 48 characters 90 against 164, 256 178 against 604,
2000 859 against 4261; accented text 48 134 against 180, 256 443 against 674. Below 48 level, and `StringletBuilder` level.
Pinning a span costs about 20 ns: ASCII breaks even at 16 characters, accented text only at 48.

**Tried, not kept, for `StringletBuilder` (`ToUtf8Bytes`, `EncodeToUtf8`):** each made long text much faster (256 ASCII
characters 170-198 against 604) but text under 48 characters 5-10 ns slower (115 against 121-124 at 8), in every round:

- the length check in `Encode`; the same with `Encode` as an inlined wrapper around the portable loop (slower still);
- the check in `StringletBuilder.Run`, which leaves `Encode` as it was;
- pinning only runs that fill the 256-character window, which short text never reaches. That it got slower anyway means the
  cost isn't the check itself (not understood; perhaps how the JIT lays out `Transcode`). A separate `Transcode` for long
  text is untried.

## ToUtf8Bytes and GetUtf8ByteCount (.NET Framework: 1.0-1.3x string)

**Kept (`STRINGLET_UNSAFE`):** both count from the pinned string, and `ToUtf8Bytes` encodes from it instead of calling the runtime's
encoder. Counting takes eight ASCII characters at a time from the start, then four of any kind with arithmetic, except where one is a
surrogate. Encoding starts with eight ASCII characters at a time, which `EncodeToUtf8` and `ValueStringletBuilder` gain from too.
Two rounds, ns, after against before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| ToUtf8Bytes | 17 / 40-41 (45-48) | 22 / 78-79 (70-72) | 98-107 / 381-384 (372-381) |
| GetUtf8ByteCount | 7.5 / 8.2 (16) | 9 / 28-29 (29) | 30 / 147-148 (158) |
| EncodeToUtf8 | 26-27 / 28 (25) | 31 / 36 (36-37) | 78-79 / 127 (192-199) |

A probe with other text, `ToUtf8Bytes`: French at 256 282 against 540, Greek 676 against 939, Chinese 841 against 1077, emoji 719 against 928.

**Costs:** `GetUtf8ByteCount` of 1 to 4 characters 8 ns against 4-6 (string 9-12), and of text that is mostly emoji 17 against 12 at 8,
297 against 204 at 256 (string 75 and 570).

**Tried on the way:** counting four ASCII characters or one other at a time: Greek at 256 351 against 211, Chinese 464 against 270. Testing
for ASCII again only after an ASCII character: French at 256 212 against 166.

## GetUtf8ByteCount (.NET 8: 1.26x string at 32 for text outside ASCII)

**Tried, not kept:** `GetUtf8ByteCount` inlined, with `Encoding.UTF8.GetByteCount` called on the span straight away, without the test for empty
text. Two rounds, ns, after against before (string): .NET 8 8 10.1 against 9.3-9.7 (9-10), 32 12.5 against 11.9 (9-11), outside ASCII level;
.NET 10 8 7.1 against 6.6 (6), 256 17-18 against 15 (16).

## EnumerateRunes with four fields (.NET 8: 1.3x string at 8; .NET 10: 1.3x)

The JIT keeps the fields of a struct in registers only up to four of them; the enumerator has five, string's has three.

**Tried, not kept:** two rounds, ns, after against before (string):

- The start and the end in one `ulong`: .NET 8 8 13.5 against 13.0-13.3 (10.2), 32 63 against 64.5 (74-77), 256 537 against 562 (544-552);
  .NET 10 8 14 against 13 (10), 32 62.5-64 against 65.4 (60-61.5), 256 531-536 against 538.
- With `MoveNext` inlined as well, and surrogates decoded by a static method out of line: .NET 8 8 12.9 against 13.3, 32 and 256 level; .NET 10
  8 16.5 against 13, 32 75 against 65, 256 643 against 537.

## The builders' UTF-8 on .NET Framework, from pinned text at every length

**Kept (`STRINGLET_UNSAFE`):** `Utf8Core.Encode` and `GetByteCount` pin the span and use the methods that views use. `ValueStringletBuilder` did so
from 48 characters on (`MinPinnedSpan`, now gone), `StringletBuilder` never. The limit was stale, as the pinned encoder has become faster since. Both
forced, ASCII text in `ValueStringletBuilder.TryEncodeToUtf8`, ns, span / pinned: 1 56 / 54, 8 73 / 55, 48 158 / 64; Chinese 1 62 / 59, 48 403 / 175.

`StringletBuilder` also encodes each piece of more than 32 characters where it is (`Utf8InPlace`), instead of copying it to the window of 256 first.
`ToUtf8Bytes` of 4000 characters, after against before:

| Pieces of | 10 | 40 | 60 | 100 | 400 |
|---|---|---|---|---|---|
| ASCII | 1838 / 8980 | 3016 / 12580 | 2348 / 11910 | 1860 / 11074 | 1578 / 8837 |
| French, ", " between | 4686 / 13769 | 12335 / 17824 | 9696 / 16020 | 7433 / 14040 | 5995 / 12010 |

**Costs:** a `StringletBuilder` of 1 to 4 characters 180-182 against 160-171, of 8 179-196 against 179-185. From 16 on it is faster. The entry
above on `ValueStringletBuilder` gave this up for 5 to 10 ns on short text, when longer text gained less.

**Tried, not kept, on .NET 8 and 10:** encoding pieces in place from 33, 48, 96 or 160 characters: up to 25% faster when there is nothing between them,
but with ", " between pieces of 40 to 100 up to 74% slower on .NET 8 and up to 36% on .NET 10. A call of the runtime's encoder costs more
than the copy. A window of 32, 64, 96 or 128 characters instead of 256: each was slower for some length of piece (64: pieces of 40 2839 against 2081).

**Nearby thresholds:** `Utf8Window` compared with others and kept at 256; `CopyThreshold`, which `Utf8InPlace` follows, swept and kept at 32
(its row in `thresholds.md` has the times).
