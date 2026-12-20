# Design

## Context

- `src/Stringlet.Analyzers` (netstandard2.0, shipped in both packages) holds `BoxedStringletAnalyzer` (STRINGLET001)
  and `AsSpanCodeFixProvider` (STRINGLET001 + CS0121). Shared helpers: `KnownTypes.Stringlets` finds the package type
  and the Embedded copy (via `build_property.StringletEffectiveNamespace`); `SpanOverloads.HasSpanSibling` compares
  signatures of members of the same type.
- STRINGLET001 and the CS0121 fix are specified only in the delta of the still-open change
  `add-stringlet-core-library` (`stringlet-interop`), so there is no main spec to modify. This change starts the
  `stringlet-analyzers` capability; folding STRINGLET001 into it is left to whenever that change is archived.
- Stringlet converts implicitly to `ReadOnlySpan<char>`; the conversion to `string` is explicit. Both
  `IFormattable.ToString` and `ISpanFormattable.TryFormat` on Stringlet ignore the format (`Stringlet.Interop.cs`).
- Both builder handlers (`StringletBuilder`, `ValueStringletBuilder`) have `AppendFormatted(Stringlet …)` on every
  target. Stringlet implements `ISpanFormattable` only on net6+, so the BCL `DefaultInterpolatedStringHandler` formats it
  without a string there.
- Tests: `tests/Stringlet.Analyzers.Tests` (net10, TUnit). `Harness` is hard-wired to `BoxedStringletAnalyzer` and
  `AsSpanCodeFixProvider`. `GeneratorHarness` can compile embedded Stringlet for netstandard2.0 or net10 with a renamed
  namespace, which covers the netstandard2.0 and Embedded scenarios.

## Goals / Non-Goals

**Goals:**
- Report only where the fix is known to compile and bind to a copy-free overload. No false positives is worth more than
  catching every case.
- Keep analysis cheap: do the expensive check only for arguments that are already a Stringlet-to-string conversion.

**Non-Goals:**
- Conversions stored first and used later (`var t = s.ToString(); sb.Append(t);`): needs data flow; skipped.
- `string.Concat(s.ToString(), ...)` style calls are covered only if they pass the binding check; no special casing.
- Rewriting `params object[]` formatting (see proposal).
- VB.

## Decisions

### D1. Decide by binding, not by comparing signatures
For a candidate argument, build the call with the argument replaced and ask the compiler how it binds
(`SemanticModel.GetSpeculativeSymbolInfo` on the rewritten invocation / object creation, at the original position).
Try the bare Stringlet expression first; accept it if it binds to a single method whose parameter for that argument is
`Stringlet` or `ReadOnlySpan<char>`. Otherwise try `<expr>.AsSpan()` and accept a `ReadOnlySpan<char>` parameter.
Report only when one succeeds, and put the chosen form in the diagnostic's properties for the fix.

*Why:* this handles every case the spec lists with one mechanism: extension methods (the lookup extensions are generic
over `TValue` and live on another type, which `HasSpanSibling` cannot see), implicit-conversion overloads
(`int.Parse(s)`), Stringlet's own `string`/`Stringlet` overload pairs, the CS0121 ambiguity (`sb.Append(s)` fails to bind,
so it falls through to `.AsSpan()`), and an `object` overload (rejected by parameter type). *Alternative:* extend
`HasSpanSibling` with `LookupSymbols(includeReducedExtensionMethods: true)` and type-argument matching; more code, and it
still could not prove the rewritten call is unambiguous.

### D2. What counts as the conversion
An argument (or hole) whose operation, after stripping parentheses, is either an `IInvocationOperation` of the
parameterless `ToString()` whose receiver type is a known Stringlet type, or an explicit `IConversionOperation` using the
Stringlet → `string` operator. `ToString` on other types, `ToString(format)` overloads, and `ToStringOrNull()` are not
matched. Named arguments, `ref`/`out` and `params` expansions are skipped (the argument must be explicit and by value).

### D3. Interpolation holes
Register on `InterpolationSyntax`. For STRINGLET002, the hole's expression must match D2, and the enclosing
interpolated string must be lowered to a handler: the operation for the interpolated string is wrapped in an
`IInterpolatedStringHandlerCreationOperation`. Report when the handler type has an `AppendFormatted` whose first
parameter is a Stringlet type, or when the Stringlet type implements `System.ISpanFormattable`. No speculative binding
is needed: the handler pattern already accepts any `T`.

For STRINGLET003, report when the hole's expression type is a Stringlet type and the hole has a format clause, located
on the format clause. This works whether or not a handler is used.

### D4. Code fixes
One provider per rule:
- STRINGLET002 replaces the conversion expression with the receiver/operand (from the diagnostic property: `bare` or
  `asSpan`), adding parentheses around non-trivial expressions the same way `AsSpanCodeFixProvider.Wrap` does. In a
  hole it replaces only the expression, so alignment and format clauses stay.
- STRINGLET003 removes the `InterpolationFormatClause`.
Both support Fix All (batch fixer). The existing `AsSpanCodeFixProvider` is unchanged.

### D5. Shared helpers and harness
Move Stringlet detection (`KnownTypes`) and the "is this a Stringlet-to-string conversion" check into a shared internal
helper used by all analyzers and fixes. Generalise the test `Harness` so a test passes the analyzer and fix provider it
exercises; existing tests keep their behaviour.

### D6. Severity and categories
STRINGLET002: Info, Performance. STRINGLET003: Info, Usage. Both enabled by default, help link to the README Analyzer
section, listed in `AnalyzerReleases.Unshipped.md`. Info shows in the IDE and in build logs at normal verbosity but does
not fail warnings-as-errors builds.

## Risks / Trade-offs

- [Speculative binding of calls with `out var` or lambdas could fail to bind] → if it fails, nothing is reported (safe
  direction). Tests cover `out var` since `TryGetValue` is a main target.
- [Overloads not semantically equivalent: a `string` overload that keeps the instance vs a span overload that copies]
  → same assumption STRINGLET001 makes; Info severity, and the user chooses whether to apply. Noted in the README.
- [`(string)s` on a null-backed empty Stringlet gives `null`; the fixed call gets an empty span or a null-state
  Stringlet] → can change behaviour only where the `string` overload treats `null` specially (for example throwing);
  documented in the README note, not checked.
- [Cost of speculative binding] → only runs for arguments already matching D2, which are rare.

## Migration Plan

Additive. Ships in the next minor version; no API or behaviour change in the library. Users who do not want the hints
can set `dotnet_diagnostic.STRINGLET002.severity = none` in `.editorconfig`.
