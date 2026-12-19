# Proposal

## Why

Turning a Stringlet into an upper- or lowercased `string` today takes two calls (`s.ToUpperInvariant().ToString()`). On net6+ that converts into a scratch buffer and copies it into the new string; on netstandard2.0 a slice is materialized first and then case-converted, which allocates twice. In a builder, casing a piece means creating an intermediate string before appending it, even though the builder copies the text anyway. A casing option applied at the moment text is copied removes those intermediate steps. It also keeps `Stringlet` at 16 bytes, because no transform state is stored on the struct; a 24-byte struct was explicitly ruled out.

## What Changes

- Add a public `Casing` enum (`byte`, not flags): `Unchanged` (0), `Upper`, `Lower`, `UpperInvariant`, `LowerInvariant`, `UpperAscii`, `LowerAscii`.
- Add `Stringlet.ToString(Casing)`: produces the cased string with a single allocation. Returns the original string, with no allocation, when the view covers the whole string and casing changes nothing.
- Add `Stringlet.CopyTo(Span<char>, Casing)` and `Stringlet.TryCopyTo(Span<char>, Casing)`: case-convert directly into a caller's buffer, with no allocation.
- Add `Append(Stringlet, Casing)`, `Append(string?, Casing)`, `Insert(int, Stringlet, Casing)` and `Insert(int, string?, Casing)` to `StringletBuilder` and `ValueStringletBuilder`. The conversion happens at the call, while the builder copies the text. Builders store no per-piece casing state.
- Culture-sensitive members (`Upper`, `Lower`) use `CultureInfo.CurrentCulture` as it is at the time of the call.
- Not part of this change: deferred or lazy transforms stored on a Stringlet, packing state into spare bits of `_start`/`_length`, casing format codes in interpolated strings, transforms that change length (escaping, normalization), and an explicit `CultureInfo` parameter. `ToUpper(CultureInfo)` remains the way to use a specific culture.

## Capabilities

### New Capabilities
- `casing-conversion`: the `Casing` enum, and producing a cased copy of a Stringlet as a string or into a caller's buffer.

### Modified Capabilities
- `stringlet-builder`: builders gain append and insert overloads that case-convert the text as it is added.

## Impact

- **New source:** `src/Stringlet/Casing.cs`.
- **Edited:**
  - the casing helpers in `Stringlet.Transform.cs`
  - `StringletBuilder.Append.cs` and `StringletBuilder.Edit.cs`
  - `ValueStringletBuilder.cs`
  - `PublicAPI.Unshipped.txt` for each target framework
- **Embedded package:** `Stringlets.Embedded` picks up the new source. ASCII fast paths that use `System.Text.Ascii` must be guarded by `NET8_0_OR_GREATER`.
- **Tests:**
  - new conversion tests, compared against BCL `string.ToUpper*`/`ToLower*` output
  - builder fidelity tests
  - surface and overload tests, including literal `0` and the existing `(int)` overloads
  - allocation tests
- **Benchmarks:**
  - `ToString(Casing)` vs `ToUpperInvariant().ToString()` and vs `string.ToUpperInvariant()`
  - builder casing appends vs `StringBuilder.Append(s.ToUpperInvariant())`
- **Not affected:** the size and layout of `Stringlet` and `BuilderSegment`.
