# Design

## Context

- **Search today.** `Stringlet.IndexOf(char)` is ordinal. `IndexOf(Stringlet)` and `StartsWith(Stringlet)` without a
  comparison are culture-sensitive, mirroring `System.String`. The `StringComparison` overloads switch on the
  comparison and, for the ordinal cases, call `MemoryExtensions` on the spans. A null-state argument throws
  `ArgumentNullException`; a null-state `this` is searched as empty.
- **Slicing.** `SliceUnchecked` makes a view without validation; slices of the null state are the null state.
- **Requirements** are in `specs/split-once/spec.md` and `specs/affix-removal/spec.md`.

## Goals / Non-Goals

**Goals:**
- Results identical to `IndexOf`/`LastIndexOf`/`StartsWith`/`EndsWith` with the same comparison, plus slicing.
- No allocation and no overhead beyond the one span search, on every target.

**Non-Goals:**
- Culture-sensitive comparisons (D3).
- New public types, such as a result struct.

## Decisions

### D1. `Try` methods with two `out` views, not a tuple or a result struct
`bool TrySplitFirst(char separator, out Stringlet before, out Stringlet after)` fits the .NET `Try` pattern and reads
naturally in an `if`.
- **Rejected: returning `(Stringlet Before, Stringlet After)?`.** A nullable tuple of two 16-byte structs is 40 bytes
  to copy, and it reads worse at the call site (`if (s.SplitFirst('=') is var (k, v))`).
- **Rejected: a `SplitOnceResult` struct with `Found`, `Before`, `After`.** A new public type for little gain.
- **Not-found outputs:** `before` is this view and `after` is the empty view at its end. Callers that only want "the
  part before the separator, or everything" can ignore the return value, as with Go's `strings.Cut`.

### D2. Ordinal by default, with no culture-sensitive defaults
`System.String.IndexOf(string)` and `StartsWith(string)` are culture-sensitive by default, a well-known trap. These
members are new, so they don't need to copy that: the overloads without a comparison are ordinal. The XML docs say so.
- **Overload shape:** `TrySplitFirst(Stringlet separator, StringComparison comparisonType, out ..., out ...)` keeps the
  comparison next to the separator, as `IndexOf(value, comparisonType)` does. A string argument binds to the
  `Stringlet` overload through the implicit conversion, with no ambiguity because there is no span overload.

### D3. Only `Ordinal` and `OrdinalIgnoreCase`
A culture-sensitive match can cover a different number of characters from the separator (ignorable characters,
composed and decomposed forms), so slicing by the separator's length would be wrong. The match length is only
available from `CompareInfo.IndexOf`/`IsPrefix` overloads with `out int matchLength`, which exist on .NET 5 and later
but not on netstandard2.0. Supporting cultures on some targets only would make the members behave differently per
target. `OrdinalIgnoreCase` compares char by char, so its match always has the separator's length.
- Other values throw `ArgumentException` (`comparisonType`). This can be relaxed later without breaking anyone.

### D4. Implementation
All members live in `src/Stringlet/Stringlet.SplitOnce.cs` as thin wrappers:
- `TrySplitFirst`: `int i = AsSpan().IndexOf(separator[, comparison])`; when found, `before = SliceUnchecked(0, i)` and
  `after = SliceUnchecked(i + separator.Length)`; otherwise `before = this` and `after = SliceUnchecked(_length, 0)`.
- `TrySplitLast`: the same with `LastIndexOf`. An empty separator is handled before searching, on every target:
  `TrySplitFirst` splits at 0 and `TrySplitLast` at `_length`, matching .NET 5+ `string.LastIndexOf("")`. This is
  fixed behavior rather than a mirror of the runtime, because .NET Framework's `string.LastIndexOf("")` returns
  `Length - 1` and the span `LastIndexOf` result for an empty value has not been the same on every runtime.
- `RemovePrefix`/`RemoveSuffix` and their `Try` forms: `StartsWith`/`EndsWith` on the spans, then one slice.
- **netstandard2.0 and `OrdinalIgnoreCase`:** ordinal searches use the spans on every target and never allocate. On
  the netstandard2.0 build, the `OrdinalIgnoreCase` search goes through the existing `IndexOf`/`LastIndexOf`/
  `StartsWith`/`EndsWith(Stringlet, StringComparison)`, which create a temporary string for a partial view so results
  match the running runtime (the library-wide rule in the README's netstandard2.0 notes). The allocation tests run on
  net8.0 and later, as for the other members.
- Methods are small enough for the JIT to inline, as `Slice` is; `AggressiveInlining` only where a benchmark shows it
  helps.

### D5. Names
- **`TrySplitFirst`/`TrySplitLast`:** "Split" ties them to `Split`/`EnumerateSplit`, and "First"/"Last" says which
  occurrence. Go's `Cut` was considered; it means nothing to .NET users.
- **`RemovePrefix`/`RemoveSuffix`:** used by Python (`removeprefix`) and Kotlin, and consistent with `string.Remove`.
  `TrimPrefix` was rejected because .NET's `Trim` removes repeated occurrences, which these don't.

## Risks / Trade-offs

- **[Name clash with a future .NET API]** If `System.String` later adds members with these names but different
  semantics, the surface test would require mirroring them.
  → The names have no current .NET proposal with conflicting behavior that we know of; a clash would be handled
  like any new `String` member.
- **[Users expect culture-aware defaults]** Someone used to `StartsWith(string)` might expect culture rules.
  → The XML docs state "ordinal" in their first sentence, and culture comparisons throw rather than silently
  behaving differently.
- **[`after` on not found]** Some callers may expect `after` to be the null state.
  → The spec and docs define it as the empty view at the end; it is non-null for non-null sources, so
  `after.Length == 0` checks work either way.
