# Tasks

## 1. Shared groundwork

- [x] 1.1 Move Stringlet detection (`KnownTypes`) into a shared internal helper and add the D2 check ("is this operation
  a parameterless `ToString()` on a Stringlet, or the explicit Stringlet → `string` conversion, ignoring parentheses").
  STRINGLET001 keeps using it unchanged. Verify: the analyzer project builds and the existing Stringlet.Analyzers.Tests
  pass.
- [x] 1.2 Generalise the test `Harness` (D5) so `DiagnoseAsync` and `FixAsync` take the analyzer and code fix provider
  to run, and add a helper that builds the same document over netstandard2.0 or an Embedded namespace through
  `GeneratorHarness`. Verify: existing AnalyzerTests and EmbeddedAnalyzerTests pass unchanged in behaviour.

## 2. STRINGLET002: needless string conversion

- [x] 2.1 Add the STRINGLET002 descriptor (Info, Performance, help link) and the argument analysis of D1: for each
  explicit by-value argument matching D2 in an invocation or object creation, speculatively bind the call with the bare
  Stringlet, then with `.AsSpan()`, and report when one binds to a `Stringlet` or `ReadOnlySpan<char>` parameter,
  recording the chosen form in the diagnostic properties. Verify: tests for `sb.Append(s.ToString())`,
  `int.Parse(s.ToString())`, `dict.TryGetValue((string)s, out var v)`, `a.StartsWith(b.ToString())` report, and
  `list.Add(s.ToString())`, `dict.Add(s.ToString(), 1)` and an object-only overload do not.
- [x] 2.2 Add the interpolation-hole analysis of D3: report a D2 hole when the interpolated string is lowered to a handler
  that has `AppendFormatted(Stringlet)` or when Stringlet implements `ISpanFormattable`. Verify: tests report
  `$"id={s.ToString()}"` on net10 and `builder.Append($"id={s.ToString()}")` on a `StringletBuilder` over
  netstandard2.0, and do not report the plain `$"…"` string over netstandard2.0.
- [x] 2.3 Add the STRINGLET002 code fix (D4): replace the conversion with the receiver (`bare`) or `receiver.AsSpan()`,
  parenthesising non-trivial expressions, keeping hole alignment and format; Fix All supported. Verify: tests check the
  fixed text for `dict.TryGetValue(s, out var v)`, `sb.Append(s.AsSpan())`, `$"[{s,8}]"` and a non-trivial receiver
  (`items[i].Slice(1).ToString()`, a conditional expression), and that every fixed document compiles with no errors and
  no STRINGLET002.
- [x] 2.4 Add an Embedded test: Stringlet embedded under `MyCsv.Text` with `sb.Append(s.ToString())` reports STRINGLET002
  and the fix gives `sb.Append(s.AsSpan())`. Verify: the test passes.

## 3. STRINGLET003: ignored format specifier

- [x] 3.1 Add the STRINGLET003 descriptor (Info, Usage, help link) and the analysis of D3 on the format clause of a hole
  whose expression is a Stringlet. Verify: tests report `$"{s:U}"` (net10 and netstandard2.0) and not `$"{s,10}"` or
  `$"{s}"`.
- [x] 3.2 Add the STRINGLET003 code fix removing the format clause; Fix All supported. Verify: tests check `$"{s:U}"` →
  `$"{s}"` and `$"{s,-10:x}"` → `$"{s,-10}"`, and that the fixed documents compile.

## 4. Release tracking and documentation

- [x] 4.1 Add STRINGLET002 and STRINGLET003 to `AnalyzerReleases.Unshipped.md`. Verify: Release build of the analyzer
  project has no RS2000-series warnings.
- [x] 4.2 Document both rules in the README Analyzer section: what they flag, an example and its fix, Info severity, the
  `.editorconfig` line to turn them off, and the note that the fix assumes the `string` and span/Stringlet overloads do
  the same thing. Keep any code fence compilable. Verify: ReadmeSnippetTests pass.
- [x] 4.3 Mark the `params object[]` idea in `to-do.md` as skipped and note #9 as in progress under `add-analyzer-rules`
  (the file stays uncommitted). Verify: `git status` shows only `to-do.md` untracked outside the change.

## 5. Integration

- [x] 5.1 Run the full `dotnet test -c Release` and `openspec validate add-analyzer-rules --strict`. Verify: all tests pass
  and validation is clean.

## Workflow follow-up

- Commit only when the user says so.
- Archive the change with spec sync (creates `openspec/specs/stringlet-analyzers/spec.md`).
