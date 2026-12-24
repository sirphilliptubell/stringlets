# 0004. Unsafe code in the package, opt-in when embedded

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

`Stringlet.csproj` sets `AllowUnsafeBlocks` to `false`, deliberately. Stringlets.Embedded compiles the same source
into its consumers' assemblies, and code that needs unsafe blocks would force every consumer to enable them.

The cost shows in the benchmarks. Without `AllowUnsafeBlocks` there is no `[SkipLocalsInit]`, so every `stackalloc`
buffer is zeroed before use. Short inputs pay that on every call to a method with a stack buffer (Replace, casing,
Split's position buffer). Pointer-based members such as `StringletBuilder.Append(char*, int)` were skipped for the
same reason.

[0002](0002-performance-parity-with-bcl.md) holds every member to the speed of its counterpart, which argues for
using these tools where they measurably help.

## Decision

Code that needs unsafe blocks is allowed when it sits behind the conditional-compilation symbol `STRINGLET_UNSAFE`,
and it always comes with a safe fallback under `#else`.

- **The Stringlets package** defines `STRINGLET_UNSAFE` and sets `AllowUnsafeBlocks` to `true`. NuGet users always
  get the faster paths.
- **Stringlets.Embedded** leaves the symbol undefined by default, so embedding still needs no unsafe code. A consumer
  opts in with one property, `<StringletAllowUnsafe>true</StringletAllowUnsafe>`. The package's build targets then
  add `STRINGLET_UNSAFE` to `DefineConstants`. If the project doesn't also allow unsafe blocks, the build stops with
  a diagnostic that says to set `AllowUnsafeBlocks`.
- `[SkipLocalsInit]` goes on Stringlet's own methods (a type only where a quick run shows it pays, see CLAUDE.md),
  never on the module. Embedded, a module-level attribute would change the consumer's code too.
- Each unsafe path earns its place: a quick benchmark shows it faster than the safe path, and the tests run both
  ways (the package build and an Embedded build without the symbol).

## Consequences

- Two builds of the same source must stay correct, so the test suites cover both: the package tests with the symbol,
  the Embedded and NetStandard tests without it.
- `docs/embedding.md` documents `StringletAllowUnsafe`, what it changes, and that it requires `AllowUnsafeBlocks`.
- Members skipped only for needing unsafe code (to-do "Skip": `StringletBuilder.Append(char*, int)`) can be
  reconsidered. They would exist only where `STRINGLET_UNSAFE` is defined, so the Embedded API would differ by
  setting. That needs its own decision before any such member is added.
- Reviews of `#if STRINGLET_UNSAFE` code check the bounds by hand, since the runtime no longer does.
- `[SkipLocalsInit]` applies on .NET 5 and later only (`#if STRINGLET_UNSAFE && NET5_0_OR_GREATER`): the attribute
  doesn't exist on netstandard2.0, and a polyfill would be one more type to embed. It sits on the types that use
  `stackalloc` (`Stringlet`, `StringletBuilder`, `ValueStringletBuilder`, `InvariantParser`, `SplitArray`), each of
  which reads only what it has written. A new `stackalloc` in those types has to keep to that.
- `AsSpan()` keeps its bounds check even under `STRINGLET_UNSAFE`. A `Stringlet` is a string reference and two ints,
  and a struct field is not copied in one step: a thread reading a field while another writes it can see one view's
  string with another view's start and length. The check turns that race into an exception instead of a read past
  the string, as `Memory<T>.Span` does for the same reason.
