# Proposal

## Why

Code that slices with Stringlet usually ends by stitching pieces back together, and today the only way to do that is
`StringBuilder`, which copies every piece as it's appended and takes Stringlets only as spans. A builder that mirrors
`StringBuilder` but keeps long pieces as references to their source strings makes building as cheap as slicing: the
characters are copied once, into the final string, and `ToString` stays as fast as `StringBuilder.ToString`.

## What Changes

- New `sealed class StringletBuilder` in namespace `Stringlets`, mirroring the public API of
  `System.Text.StringBuilder` as of .NET 11 (constructors, `Append`/`AppendLine`/`AppendFormat`/`AppendJoin` overloads,
  interpolated-string appends, `Insert`, `Remove`, `Replace`, settable indexer and `Length`, `Capacity`,
  `MaxCapacity`, `EnsureCapacity`, `Clear`, `CopyTo`, `Equals`, `GetChunks`, `ToString()` and
  `ToString(start, length)`), with `Stringlet` overloads wherever `StringBuilder` takes a `string`, plus
  `ToStringlet()`. Changing a variable's type from `StringBuilder` to `StringletBuilder` mostly still compiles and
  gives the same text.
- Hybrid storage: appended text longer than a small threshold is kept as a zero-copy reference to its source string;
  shorter text, characters and formatted values are copied into pooled character chunks. `ToString` allocates the
  result once at its exact length and copies each piece into it.
- Pooled internals: chunk and segment arrays are rented from `ArrayPool` and returned by `Clear` and `Dispose`
  (`StringletBuilder` implements `IDisposable`), so a reused builder appends without allocating.
- New `ref struct ValueStringletBuilder` for hot paths that can't allocate even the builder object: starts on a
  caller-provided (usually stack) buffer, grows into pooled arrays, copies what it's given, and mirrors the same
  append and edit surface.
- Benchmarks comparing both builders with `StringBuilder` (append-then-`ToString` workloads, and `ToString` alone),
  zero-allocation tests for reuse, and a README section.
- The embedded package (`Stringlets.Embedded`) carries the new types automatically, like the rest of the source.

No change to existing types' behaviour.

## Capabilities

### New Capabilities
- `stringlet-builder`: building strings from Stringlets and other values with `StringletBuilder` and
  `ValueStringletBuilder`: the mirrored `StringBuilder` surface, behavioural fidelity with `StringBuilder`, zero-copy
  appends, pooled reuse, `ToString` performance, and the benchmarks and documentation that hold those claims.

### Modified Capabilities
<!-- None: no change is archived yet, so there are no main specs to modify. Builder benchmarks and allocation
     guarantees are specified under stringlet-builder. -->

## Impact

- New source in `src/Stringlet` (`StringletBuilder*.cs`, `ValueStringletBuilder.cs`, internal segment and chunk
  helpers) and a polyfill for `InterpolatedStringHandlerAttribute` on targets that lack it.
- Public API files for every target framework.
- `src/Stringlet.Embedded`: new polyfill registered; generator tests updated for the new file and type counts.
- Tests in `tests/Stringlet.Tests` (picked up by the NetStandard and Embedded suites), benchmarks in
  `benchmarks/Stringlet.Benchmarks`, README.
- Dependencies: none new. Uses `System.Memory`'s `ArrayPool` on netstandard2.0, consistent with ADR 0001. Performance
  targets follow ADR 0002; newer `StringBuilder` members are backported to older targets per ADR 0003.
