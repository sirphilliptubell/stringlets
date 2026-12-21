# Design

## Context

- `Slice`, `Substring` and ranges validate and throw past the end (spec `stringlet-core`, "Indexing and ranges").
  `SliceUnchecked` builds a view without validation.
- The constructors `Stringlet(string?)`, `(string, int)` and `(string, int, int)` hold the validation `AsStringlet`
  must match; the implicit conversion from `string` already maps null to the null state.
- `Stringlet` implements `IEnumerable<char>`, so LINQ's `Take`/`TakeLast`/`Skip` apply to it and return
  `IEnumerable<char>`.

## Goals / Non-Goals

**Goals:**
- `Left`/`Right` as cheap as `SliceUnchecked` after one comparison.
- One extension class on `string`, nothing more on `string`.

**Non-Goals:**
- `SkipLeft`/`SkipRight` (everything except the first or last N): possible later; `Slice(Math.Min(n, Length))` covers
  it today.
- Extensions on `char[]`, `ReadOnlyMemory<char>` or `StringBuilder`: creation from memory already exists
  (`Stringlet.TryCreate` and friends, spec `stringlet-interop`).

## Decisions

### D1. Names `Left`/`Right`
Familiar from VB and Excel and unambiguous. `Take`/`TakeLast` (Kotlin) would bind ahead of LINQ's `Take` on
`IEnumerable<char>` with a different return type, silently changing what existing `s.Take(3)` code means; `First(n)`
clashes with LINQ's `First`. `Prefix`/`Suffix` suggest a match test (`HasPrefix`).

### D2. Negative counts throw, large counts clamp
Clamping applies only past the end, which is the case the methods exist for; a negative count is a bug in the caller,
as for `Slice`. The null state returns the null state for any non-negative count, as `Slice(0, 0)` does.

### D3. `AsStringlet` on a static class `StringletStringExtensions`
In the `Stringlets` namespace (imported implicitly by the package's build props), so `text.AsStringlet()` works
without a `using`. It delegates to the constructors so validation and parameter names stay identical; the extension's
`this` parameter is named `value` to match them.
- **Rejected: `ToStringlet`**: .NET uses `To*` for conversions that copy (`ToArray`, `ToString`) and `As*` for views.
- Every `string` in a consuming project shows the method in IntelliSense; one method family is acceptable, and is the
  reason not to add more extensions on `string`.

## Risks / Trade-offs

- [A consumer already has its own `AsStringlet` extension on `string`] → Calls become ambiguous only where both
  namespaces are imported, and the fix is a qualified call. Libraries that embed Stringlet get the class generated
  `internal`, so they never leak it to their own consumers.
