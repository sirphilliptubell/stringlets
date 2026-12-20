# Proposal

## Why

`ReadOnlyMemory<char>` is how many .NET APIs hand out text regions they don't want to copy (`string.AsMemory()`,
pipelines, `StringSegment.AsMemory()`, parsers). When that memory is a region of a string, a Stringlet over the same
region needs no copy, and `StringletBuilder.Append(ReadOnlyMemory<char>)` already takes advantage of that internally.
Users, though, can only turn memory into a Stringlet with `new Stringlet(memory.Span)`, which always copies, so a value
that started as a view of a string loses that on the way through `AsMemory()`.

## What Changes

- **New `Stringlet.TryCreate(ReadOnlyMemory<char> value, out Stringlet result)`**: returns true, with a view over the
  same string region (same `OriginalString`, `Start` and `Length`), when the memory is a region of a string. Empty
  memory that is not backed by a string, including `default`, also succeeds, with `Stringlet.Empty`. Otherwise it
  returns false and `result` is the null state. Never copies or allocates.
- **New `Stringlet.Create(ReadOnlyMemory<char> value)`**: the `TryCreate` result when it succeeds, otherwise a
  Stringlet over a new string holding a copy of the characters (as the `ReadOnlySpan<char>` constructor does).
- `s.AsMemory()` passed to either method gives back a view equal to `s` over the same string (the null state comes
  back as empty, since memory has no null state).
- `StringletBuilder.Append(ReadOnlyMemory<char>)` keeps its behavior; it may share the new code path.
- **README:** the members in the "Additions beyond `System.String`" table, and a note in Interop on converting
  `Microsoft.Extensions.Primitives.StringSegment` without a package dependency, guarding the default segment (whose
  `Buffer` is null): `seg.HasValue ? new Stringlet(seg.Buffer, seg.Offset, seg.Length) : default`.

Out of scope:
- A constructor taking `ReadOnlyMemory<char>`. Every existing constructor from a non-string source copies, and its
  docs say so; one that sometimes copies would break that pattern.
- A `StringSegment` overload or package reference (ADR 0001 would allow it, but the one-line conversion is enough).
- Memory backed by a `char[]` or `MemoryManager<char>` is never wrapped without copying: a Stringlet's storage is a
  string.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `stringlet-interop`: adds a requirement for creating a Stringlet from `ReadOnlyMemory<char>`, without copying when
  the memory is a region of a string.

## Impact

- `src/Stringlet`: two new public static members on `Stringlet`, on every target (netstandard2.0 gets
  `MemoryMarshal.TryGetString` from the already-referenced `System.Memory` package; no new dependency).
- `PublicAPI.Unshipped.txt` for all five targets.
- Tests in `tests/Stringlet.Tests` (also compiled into `Stringlet.Tests.NetStandard`), including allocation tests.
- README: Additions table and Interop section.
- `Stringlet.Embedded`: no change; the members ride along with the embedded sources.
- Non-breaking.
