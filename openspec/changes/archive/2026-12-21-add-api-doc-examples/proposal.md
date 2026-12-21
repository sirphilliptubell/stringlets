# Proposal

## Why

Stringlet's additions have names that don't say exactly what they return: `Before`, `Following`, `GapTo`, `Left`,
`TrySplitFirst`. Their XML docs describe them in prose, but none shows an input and its result. No source file has an
`<example>` today. A one- or two-line example on each addition shows what a call returns where the summary has to
explain it. A test that compiles and runs the examples keeps them true. This is to-do item 25.

## What Changes

- Every **addition** gets an `<example>` in its XML docs. An addition is a public member that has no namesake on the
  type it mirrors (`string` and the span extensions for `Stringlet`, `StringBuilder` for both builders), and every
  public type, with an example on the type itself. Over 90 member groups today. One example per member name covers all its
  overloads.
- Examples use the documentation's existing convention: statements that end in `Console.WriteLine(x); // result`.
- A test extracts every `<example>` from the library's XML documentation file, compiles and runs it, and checks each
  `// result` comment against what was printed, as the documentation snippet tests do for `docs/`.
- A coverage test fails when an addition has no example. It finds additions by reflection, so a new member is caught
  without anyone updating a list. A short checked-in list exempts members that mirror the BCL under another name or
  type.
- `openspec/config.yaml` gains a tasks rule, so every future change that adds a public member includes its example.
- No API or behavior changes. The examples ship in the package's XML documentation, and as comments in the
  `Stringlets.Embedded` source.

## Capabilities

### New Capabilities

- `api-doc-examples`: which public members carry a usage example in their XML documentation, the form the examples
  take, and the guarantee that every example compiles, runs and prints what its comments claim.

### Modified Capabilities

None. The existing per-capability documentation requirements cover `docs/` and are unchanged.

## Impact

- **Code:** XML doc comments across `src/Stringlet/` (`Stringlet*.cs`, both builders, `StringletDictionary`,
  `StringletPool`, `StringletComparer`, `Casing`, the extension classes). No executable code changes.
- **Tests:** in `tests/Stringlet.Analyzers.Tests`, a new examples test that shares the compile-and-run harness with
  `ReadmeSnippetTests`, and a new coverage test.
- **OpenSpec:** a `rules.tasks` entry in `openspec/config.yaml`.
- **Package:** a larger XML documentation file. The assembly is unchanged.
