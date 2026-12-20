# Tasks

## 1. Creation from memory

- [x] 1.1 Add `Stringlet.TryCreate(ReadOnlyMemory<char>, out Stringlet)` and `Stringlet.Create(ReadOnlyMemory<char>)`
  to `src/Stringlet/Stringlet.cs` next to the constructors, per design D1–D3: `MemoryMarshal.TryGetString` then
  `CreateUnchecked`; empty memory not backed by a string gives `Stringlet.Empty`; otherwise false and the null state;
  `Create` falls back to the span constructor. XML docs say when no copy is made, that the view keeps its source string
  alive (pointing to `Detach()`), and that the null state comes back as empty. Leave
  `StringletBuilder.Append(ReadOnlyMemory<char>)` unchanged. Verify: builds for every target with no warnings.
- [x] 1.2 Add `MemoryInteropTests` with an example for every scenario in `specs/stringlet-interop/spec.md` (string
  slice, `AsMemory` round trip, empty string region, `default`, null Stringlet, array-backed, empty array-backed,
  `Create` from string and array memory, array changed after `Create`), plus a CsCheck property: for random slices `s`
  of random strings, `TryCreate(s.AsMemory(), out t)` is true and `t` has the same `OriginalString`, `Start` and
  `Length`, and `Create(chars.AsMemory(a, n))` equals `new string(chars, a, n)`. Verify: pass on net48, net8.0,
  net10.0, net11.0 and in Stringlet.Tests.NetStandard.
- [x] 1.3 Add allocation tests to `AllocationTests` for `TryCreate` and `Create` on string-backed memory and for
  `TryCreate` on non-empty array-backed memory. Verify: pass on net8.0 and later targets.

## 2. Public API and documentation

- [x] 2.1 Append the two members to each target's `PublicAPI.Unshipped.txt` (netstandard2.0, net6.0, net8.0, net10.0,
  net11.0). Verify: no RS0016 or RS0017 warnings in a Release build.
- [x] 2.2 Add `Stringlet.TryCreate(memory, out s)`, `Stringlet.Create(memory)` to the README's "Additions beyond
  `System.String`" table, and a short paragraph with a snippet to the Interop section: zero-copy from string-backed
  memory, `Create` copies otherwise, and converting a `StringSegment` with
  `seg.HasValue ? new Stringlet(seg.Buffer, seg.Offset, seg.Length) : default`. Verify: ReadmeSnippetTests pass.
- [x] 2.3 Tick item 3 in `to-do.md` with a status line naming this change. Verify: the item reads as done.

## 3. Integration check

- [x] 3.1 Run the full Release test suite (including the embedded and generator tests) and
  `openspec validate add-memory-interop --strict`. Verify: all pass.

## Workflow follow-up

- Commit, archive with spec sync, and push only when the user asks.
