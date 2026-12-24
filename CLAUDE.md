# Stringlet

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
    class (as the casing tables in `Stringlet.Transform.cs` do), so the struct's own initialization stays minimal.
- **Put `[SkipLocalsInit]` on methods, never on `Stringlet` or another type whose small members are hot.** On the
  `Stringlet` struct it applied to every member, and small members with no stack buffer (`RemovePrefix`,
  `RemoveSuffix`) got about 3 ns slower on .NET 8 (11 → 14 ns at 8 characters); bisecting found the commit that
  added it, and removing it brought them back. Mark only the methods that `stackalloc` a buffer and only read what they wrote, and
  only where a quick run shows a gain.
- **Attributes and settings that apply to a whole type or project change code generation for every member.** Before
  adding one (`[SkipLocalsInit]`, `[StructLayout]`, a static constructor, a project-wide define), quick-run a few
  small members that don't use the feature, as well as the ones meant to gain from it.
