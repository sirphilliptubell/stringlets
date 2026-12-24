# Stringlet

## Source layout

`src/Stringlet/View/<Family>/` holds everything about one member family, so a task needs one folder, not the library.
The other families are in `src/Stringlet/Stringlet.<Area>.cs`. Give one a folder only when it has become complicated
enough; the `perf-loop` skill says when, and how to move it.

- `Stringlet.<Family>.cs`: public members, docs, length thresholds, shared code. Start here.
- `Stringlet.<Family>.<Suffix>.cs`: members only some runtimes compile, under one whole-file `#if`. `Framework` =
  netstandard2.0, `Net8` = .NET 8 only, `Net8Plus` = 8 and later, `Net10` = 10 and later.
- `ATTEMPTS.md`: what was tried. `ATTEMPTS.Framework.md`: .NET Framework only. Read the one for your runtime before
  tuning; log what you tried there.

Tuned runtimes: .NET Framework (the netstandard2.0 build), .NET 8, .NET 10. net6.0 and net11.0 only need to be correct.

- An `#if` holds whole members or whole statements; it never ends one method and starts another.
- Use `#if`, not csproj conditions: Stringlets.Embedded ships every `.cs` file to its consumers.
- Don't add a call or a wrapper just to tidy the layout. It costs time in small members.
- Moving code: compare the builds with `tools/compare-builds.cs`. No difference, no benchmarks needed.

`SourceLayoutTests` checks the file rules.

## Performance rules

- **No static constructors on types that hot methods use.** An explicit static constructor (`static T() { ... }`)
  makes the type lose `beforefieldinit`, so the JIT has to check initialization before each use of a static
  member, inside every method that reads one. `StringletHashing` once had one, and slice hashing paid about 7 ns
  per call on .NET Framework for it (archived change `netframework-fast-path`, design.md); field initializers
  fixed it.
  - Use field initializers instead (`static readonly T x = Create();`), which keep `beforefieldinit`.
  - When one-time setup really needs a static constructor (ordering, try/catch around several fields, as in
    `SipHash`), put it in a separate internal class that only the methods needing it reference, never on
    `Stringlet` or another type that every member touches.
  - Treat new static fields on the `Stringlet` struct itself the same way: prefer a small nested or internal holder
    class (as the casing tables in `Stringlet.Casing.cs` do), so the struct's own initialization stays minimal.
- **Put `[SkipLocalsInit]` on methods, never on `Stringlet` or another type whose small members are hot.** On the
  `Stringlet` struct it applied to every member, and small members with no stack buffer (`RemovePrefix`,
  `RemoveSuffix`) got about 3 ns slower on .NET 8 (11 → 14 ns at 8 characters); bisecting found the commit that
  added it, and removing it brought them back. Mark only the methods that `stackalloc` a buffer and only read what they wrote, and
  only where a quick run shows a gain.
- **Attributes and settings that apply to a whole type or project change code generation for every member.** Before
  adding one (`[SkipLocalsInit]`, `[StructLayout]`, a static constructor, a project-wide define), quick-run a few
  small members that don't use the feature, as well as the ones meant to gain from it.
