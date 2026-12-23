# Architecture decision records

Decisions that shape how Stringlet is built, and why. Each record keeps its number for good; a decision that
changes gets a new record that supersedes the old one.

| # | Decision | Status |
|---|---|---|
| [0001](0001-microsoft-only-package-dependencies.md) | The package depends only on Microsoft-published packages | Accepted |
| [0002](0002-performance-parity-with-bcl.md) | Every member is as fast as or faster than its Microsoft counterpart | Accepted |
| [0003](0003-backport-newer-framework-apis.md) | Newer framework API additions are backported to older targets | Accepted |
| [0004](0004-unsafe-code-opt-in-for-embedding.md) | Unsafe code in the package, opt-in when embedded | Accepted |
| [0005](0005-size-based-algorithm-choice.md) | A member may switch algorithms at a measured size threshold | Accepted |

New records follow the same layout: Status, Context, Decision, Consequences.
