# Proposal

## Why

Stringlet's main gains (lookups without a key string, builders that take slices, span parsing) disappear when code calls
`s.ToString()` or `(string)s` out of habit, and nothing points that out today. A format specifier on a Stringlet
interpolation hole (`$"{s:U}"`) is also silently ignored, which reads like it should do something. Both are easy for an
analyzer to spot and fix.

## What Changes

- New analyzer rule **STRINGLET002** (Info, category Performance): a Stringlet is turned into a string by
  `s.ToString()` or `(string)s` only to be passed where the Stringlet itself would bind without the copy:
  - as a method or constructor argument, when the call still binds with `s` or `s.AsSpan()` in that position to an
    overload (instance, static or extension, including the package's own lookup extensions) taking `Stringlet` or
    `ReadOnlySpan<char>` there, for example `sb.Append(s.ToString())`, `int.Parse(s.ToString())`,
    `dict.TryGetValue(s.ToString(), out v)`;
  - as an interpolation hole, when the interpolated string is built by an interpolated-string handler that formats a
    Stringlet without a string (the BCL handler on .NET 6+, the Stringlet builders' handlers on every target).
- A code fix for STRINGLET002 that removes the conversion: it writes `s` where that binds to a `Stringlet` or span
  overload, and `s.AsSpan()` where only that does.
- New analyzer rule **STRINGLET003** (Info, category Usage): a format specifier on a Stringlet interpolation hole is
  ignored, since Stringlet formats as its characters (like `string`). A code fix removes the specifier, keeping any
  alignment.
- Both rules recognise the Stringlet type under the Stringlets.Embedded namespace, as STRINGLET001 does.
- README "Analyzer" section and `AnalyzerReleases.Unshipped.md` list the new rules.
- Not included: a rule for `params object[]` formatting (`string.Format("{0}", s)`). On .NET 6+ it costs one box and
  no copy, and rewriting it into interpolation is fiddly.

## Capabilities

### New Capabilities
- `stringlet-analyzers`: the diagnostics and code fixes shipped with the Stringlets packages that steer code toward
  copy-free Stringlet use. This change adds STRINGLET002 and STRINGLET003; STRINGLET001 and the CS0121 fix are
  specified in the still-open `add-stringlet-core-library` change and are unchanged.

### Modified Capabilities
(none)

## Impact

- `src/Stringlet.Analyzers`: two new analyzers, one or two new code fix providers, shared helpers for Stringlet
  detection, `AnalyzerReleases.Unshipped.md`.
- `tests/Stringlet.Analyzers.Tests`: the harness runs any analyzer and code fix, not only STRINGLET001's; new tests.
- `README.md`: Analyzer section.
- No change to the library's public API; no new package dependencies. Both packages (Stringlets and
  Stringlets.Embedded) already ship the analyzer assembly, so they pick up the rules.
- Info severity: existing builds, including ones that treat warnings as errors, are not affected on upgrade.
