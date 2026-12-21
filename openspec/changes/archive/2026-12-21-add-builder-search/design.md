# Design

## Context

- `StringletBuilder` holds its text as segments (`BuilderSegment[]`: a referenced `string` or a pooled `char[]` chunk
  with start and length). The ordinal `Replace` (`ReplaceCore` and `Rebuild` in `StringletBuilder.Edit.cs`) copies the
  range into an `ArrayPool` buffer with `CopyRange`, finds matches with span `IndexOf`, and rebuilds only the segments
  in range, so unmatched referenced text stays referenced.
- `ValueStringletBuilder` is one contiguous buffer with `AsSpan()`.
- On net6.0+ span `IndexOf`/`LastIndexOf`/`StartsWith`/`Equals` take `StringComparison.OrdinalIgnoreCase`. On
  netstandard2.0 they don't; `Internal/AsciiIgnoreCase.cs` answers ASCII text in place and callers fall back to
  `string` methods otherwise (archived change `allocation-free-ignore-case-netstandard`).
- The split-once helpers' `CheckOrdinalComparison` rejects culture comparisons with the error this change reuses.

## Goals / Non-Goals

**Goals:**
- One internal search core per builder, shared by `Contains`, `IndexOf`, `LastIndexOf` and `Replace`, so they agree.
- No managed allocation on .NET 8+ (pooled buffers are reused, not allocated per call).

**Non-Goals:**
- Culture comparisons: a culture match can differ in length from the value, which `Replace`'s segment edits can't
  express, and netstandard2.0 can't report match lengths (same reasoning as `TrySplitFirst`).
- `Remove(string)`, `RemoveAll`, `RemoveFirst`: `Replace(value, "")` covers removal (user decision).
- `Rune` search overloads: can follow later if wanted.
- Searching without copying for multi-segment builders (a segment-walking matcher): see D1.

## Decisions

### D1. `StringletBuilder` searches a pooled copy of the range it needs
Multi-segment builders copy the searched range into an `ArrayPool<char>` buffer (as `Replace` does today) and search
it as a span; a builder with one segment searches that segment's text directly. `StartsWith`/`EndsWith` copy only
`value.Length` characters from the start or end; `Equals` checks length first. Copying is a fast memory move,
the code is shared with `Replace`, and a match spanning segments needs no special case.
- **Rejected: a matcher that walks segments** with carry-over for matches across boundaries: avoids the copy but
  duplicates the search logic for both comparisons, and the copy is not the cost that matters (a builder's text is
  copied once anyway by `ToString`).
- Large builders: the copy is O(range) per call, so calling `IndexOf` in a loop over a large builder is O(n²); the
  docs say to prefer `ToStringlet()` once when searching many times.

### D2. One comparison-aware search helper
An internal helper `IndexOf(ReadOnlySpan<char> text, ReadOnlySpan<char> value, StringComparison comparison)` (and
`LastIndexOf`, `StartsWith`, `Equals`) returns the span answer on net6.0+, and on netstandard2.0 uses
`AsciiIgnoreCase.TryIndexOf` etc., falling back to `new string(text).IndexOf(value.ToString(), comparison)` for
non-ASCII text. Both builders and `Rebuild` call it. The empty-value results are fixed to .NET 11's (`IndexOf("")` is
`startIndex`, `LastIndexOf("")` as .NET 11 defines it), so .NET Framework's different `LastIndexOf("")` doesn't leak.

### D3. `Rebuild` takes the comparison
`ReplaceCore` and `Rebuild` gain a `StringComparison` parameter used for every match search; the ordinal overloads
pass `Ordinal`, so existing behavior is unchanged. For `OrdinalIgnoreCase` a match always has `oldValue.Length`
characters, which is what lets the segment rebuild stay as it is.

### D4. Signatures
`Replace(Stringlet oldValue, Stringlet newValue, StringComparison comparisonType)` puts the comparison after the
values, as `string.Replace(string, string, StringComparison)` does; the range form is
`Replace(oldValue, newValue, startIndex, count, comparisonType)`. String arguments bind through the implicit
conversion to `Stringlet`, so no separate `string` overloads are needed for the new members; `char` overloads exist
for the search members, which `string` has.

## Risks / Trade-offs

- [O(n) copy per search on large multi-segment builders] → documented (D1); single-segment builders don't copy.
- [The netstandard2.0 fallback allocates for non-ASCII ignore-case text] → same rule as `Stringlet`'s members, stated
  in `docs/platform-notes.md`.
- [Ordinal default differs from `string.StartsWith(string)`] → stated in XML docs and `docs/builders.md`; there is no
  `StringBuilder` member whose default it could break.
