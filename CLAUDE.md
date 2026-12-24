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
