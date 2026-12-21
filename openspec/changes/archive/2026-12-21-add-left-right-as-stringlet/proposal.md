# Proposal

## Why

Two small gaps make everyday code longer than it should be. Taking "at most the first N characters" (a preview, a
prefix check, a fixed-width field) needs `s.Slice(0, Math.Min(n, s.Length))`, because `Slice` and ranges throw past
the end. And a chain can't start from a `string`: `text.Left(2)` needs `((Stringlet)text).Left(2)` or
`new Stringlet(text).Left(2)` first.

## What Changes

- `Left(count)` and `Right(count)` on `Stringlet`: the first or last `count` characters, or the whole view when it is
  shorter. `"abde".Left(2)` is `"ab"`, `"abc".Left(100)` is `"abc"`, `"abcd".Right(2)` is `"cd"`. Zero-copy views; a
  negative count throws.
- `AsStringlet()` extension on `string`, with `AsStringlet(start)` and `AsStringlet(start, length)`, mirroring
  `AsSpan`: `text.AsStringlet().Left(2)`. Named `As*`, not `To*`, because it copies nothing (as `AsSpan` and
  `AsMemory`); a null string gives the null state, as the implicit conversion does.
- Documentation: rows in the additions table of `docs/migrating.md` and short examples.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `stringlet-core`: adds clamped slicing (`Left`, `Right`) and creating a Stringlet from a string with an extension
  method (`AsStringlet`).

## Impact

- **Code:** `src/Stringlet/Stringlet.cs` (or `Stringlet.Transform.cs`) for `Left`/`Right`, a new static class for the
  extension; `PublicAPI.Unshipped.txt` for all five targets. `Stringlets.Embedded` generates the extension class
  `internal`, like every embedded type.
- **Tests:** new tests in `tests/Stringlet.Tests`, on all test targets and the netstandard2.0 build.
- **Docs:** `docs/migrating.md`.
- **Dependencies:** none.
