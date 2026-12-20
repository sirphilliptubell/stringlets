# Tasks

## 1. Scaffolding

- [x] 1.1 Create `Stringlet.slnx`, `Directory.Build.props` (LangVersion latest, Nullable, TreatWarningsAsErrors, Deterministic, SourceLink, MinVer) and `global.json`; verify `dotnet build` succeeds on an empty solution
- [x] 1.2 Create `src/Stringlet` targeting `netstandard2.0;net6.0;net8.0;net10.0;net11.0` with `System.Memory` (+ `Microsoft.Bcl.HashCode`, `System.Runtime.CompilerServices.Unsafe`) for netstandard2.0 only, PublicApiAnalyzers, and `IsAotCompatible`/`IsTrimmable` on net8+; verify `dotnet build` produces all five assemblies
- [x] 1.3 Create `tests/Stringlet.Tests` (TUnit + CsCheck 2.14.1, the last CsCheck release that supports net48/net8; `net48;net8.0;net10.0;net11.0`) plus `tests/Stringlet.Tests.NetStandard` (same sources against the netstandard2.0 build on net10.0) with a placeholder test; verify `dotnet test` runs on every TFM
- [x] 1.4 Create `tests/Stringlet.CompileTests` and `benchmarks/Stringlet.Benchmarks` (BenchmarkDotNet) projects; verify the solution builds
- [x] 1.5 Add the differential-test harness (CsCheck generators for source/start/length incl. surrogates, `\0`, soft hyphen, line terminators; culture runner for Invariant/en-US/tr-TR; helper comparing Stringlet vs string results and exception types) and an allocation-guard helper; verify with a trivial sample property

## 2. Core type (spec: stringlet-core)

- [x] 2.1 Implement the struct layout, validating public constructors, non-validating internal constructor, `string`-style constructors (`char[]`, `char`+count, span), `OriginalString`/`Start`/`Length`/`IsWholeString`/`IsNull`, `AsSpan`/`AsMemory`/`Slice`; verify with tests for every scenario in "Construction and validation" and "Source introspection"
- [x] 2.2 Implement `ToString()` (zero-copy whole-string path), explicit `(string)`, implicit from `string`, implicit to `ReadOnlySpan<char>`; verify "Materialization" and "Conversions" scenarios (incl. reference-equality and a CompileTests check that implicit-to-string does not exist)
- [x] 2.3 Implement null-state semantics, `IsNullOrEmpty`/`IsNullOrWhiteSpace`; verify the "Null state" scenario
- [x] 2.4 Implement indexer, pattern-based range support via `Slice`, and `this[Index]`/`this[Range]` on net6+; verify range tests compile and pass on net48 and net8+
- [x] 2.5 Implement struct `GetEnumerator()` + `IEnumerable<char>`; verify foreach allocation guard (0 bytes) and LINQ test
- [x] 2.6 Implement `Detach()` / `Detach(int retainedThreshold)` and `[DebuggerDisplay]`; verify the three Detach scenarios and a unit test of the debugger display string

## 3. Equality, hashing, ordering (spec: stringlet-equality)

- [x] 3.1 Implement `Equals` overloads, `==`/`!=` for all three operand pairs, `IEquatable<Stringlet>`; verify content-equality scenarios and a CompileTests check that `s == "x"` and `s == null` bind without ambiguity
- [x] 3.2 Implement layered `GetHashCode` (whole-string → span API on net6+ → reflection-bound delegate → .NET Framework legacy port → materialize fallback); verify parity property tests on net8+/net10/net11 and on net48 under both x86 and x64
- [x] 3.3 Implement `CompareTo`, `IComparable`, static `Compare`/`CompareOrdinal` overloads; verify differential tests vs `string` under all three test cultures
- [x] 3.4 Implement `StringletComparer` (six instances, equality + ordering) and `IAlternateEqualityComparer<string, Stringlet>` on net10/net11; verify case-insensitive dictionary and `GetAlternateLookup<string>()` scenarios
- [x] 3.5 Allocation guards for equality and hashing on net8+; verify 0 bytes

## 4. Search and inspection members (spec: stringlet-string-api)

- [x] 4.1 Implement `Contains`, `StartsWith`, `EndsWith` (char/string/StringComparison/culture overloads) with culture-default fidelity; verify differential property tests
- [x] 4.2 Implement `IndexOf`/`LastIndexOf`/`IndexOfAny`/`LastIndexOfAny` all overloads (using `SearchValues` on net8+); verify differential property tests incl. startIndex/count argument exceptions
- [x] 4.3 Implement `CopyTo` (both forms), `TryCopyTo`, `ToCharArray`, `GetPinnableReference`, `IsNormalized`; verify tests incl. `fixed (char* p = s)` reads the slice's first char

## 5. Slicing and producing members (spec: stringlet-string-api)

- [x] 5.1 Implement `Substring`, `Trim`/`TrimStart`/`TrimEnd` (all overloads), and start/end `Remove` as zero-copy; verify differential tests and allocation guards
- [x] 5.2 Implement `Replace` (char, string, comparison, culture overloads), `Insert`, middle `Remove` with no-change short-circuits; verify differential tests and "Replace with no match" allocation guard
- [x] 5.3 Implement `ToUpper`/`ToLower`/`ToUpperInvariant`/`ToLowerInvariant` (with culture overloads), `PadLeft`/`PadRight`, `Normalize`, `ReplaceLineEndings` with short-circuits; verify differential tests and no-op allocation guards
- [x] 5.4 Implement `+` operators for the three operand pairs; verify the concatenation scenario and null-operand behavior matches `string`

## 6. Split and enumerators (spec: stringlet-string-api)

- [x] 6.1 Implement `Split` for every `string.Split` overload incl. `TrimEntries` and count on all TFMs, returning `Stringlet[]`; verify differential property tests and source-sharing test
- [x] 6.2 Implement `EnumerateSplit(...)` struct enumerable mirroring Split parameters; verify equivalence with `Split` and 0-byte allocation guard
- [x] 6.3 Implement `EnumerateLines()` with the full terminator set; verify equivalence with string line splitting and 0-byte allocation guard over a multi-MB input

## 7. Static members (spec: stringlet-string-api)

- [x] 7.1 Implement `Empty`, `Concat` (all arities, params, IEnumerable, span forms), `Join` (all overloads incl. char separator and `IEnumerable<T>`), `Format` (all overloads), static `Equals`, `Create`; verify differential tests vs the `string` statics
- [x] 7.2 Add a reflection-based surface test that enumerates `System.String`'s public members (on net10) and fails if any non-excluded member/overload lacks a Stringlet counterpart; verify it passes

## 8. Interop (spec: stringlet-interop)

- [x] 8.1 Implement `IFormattable`/`ISpanFormattable` on net6+; verify interpolation result and 0-byte allocation for the Stringlet hole using `DefaultInterpolatedStringHandler`
- [x] 8.2 Implement `StringletJsonConverter` and attribute on net6+; verify round-trip and null scenarios
- [x] 8.3 Fill `Stringlet.CompileTests` with the BCL span-overload matrix: span-only APIs (`int/double/Guid.Parse`, `Path.GetFileName`) bind directly on net6+; span-or-object APIs (`StringBuilder.Append`, `TextWriter.Write`, `Console.Write`, `string.Concat`) work via `.AsSpan()` without allocating; verify build passes; README documents the ambiguity and the workaround
- [x] 8.4 Add `src/Stringlet.Analyzers` (netstandard2.0, Roslyn): `STRINGLET001` analyzer (Stringlet boxed to `object` where a `ReadOnlySpan<char>` sibling overload exists) and a code fix inserting `.AsSpan()` for STRINGLET001 and for CS0121 span-vs-object ambiguities; verify with analyzer/code-fix unit tests incl. no-false-positive cases
- [x] 8.5 Pack the analyzer into the Stringlet package under `analyzers/dotnet/cs`; verify a consumer project gets the diagnostic and the fix from the packed `.nupkg`

## 7b. .NET 11 String additions (spec: stringlet-string-api)

- [x] 7b.1 Add the .NET 11 `char` + `StringComparison` overloads (`IndexOf`, `LastIndexOf`, `StartsWith`, `EndsWith`) and `ToUpperOrdinal`/`ToLowerOrdinal` on every target; verify differential tests on net11 and table-based parity with .NET 11 casing on older targets
- [x] 7b.2 Add the `Rune` overloads (`Contains`, `IndexOf`, `LastIndexOf`, `StartsWith`, `EndsWith`, `Replace`, `Split`, `Trim`/`TrimStart`/`TrimEnd`) on net6+; verify differential tests against `string` on net11
- [x] 7b.3 Extend the surface test to net11 (all .NET 11 `String` members mirrored)

## 9. Packaging (spec: stringlet-packaging)

- [x] 9.1 Add `build/` and `buildTransitive/Stringlet.targets` with the `StringletImplicitUsing` global using; verify via a sample consumer project that `Stringlet s = "x";` compiles without `using` and fails to resolve when opted out
- [x] 9.2 Configure package metadata (ID `Stringlet`, MIT, README, icon optional, SourceLink, snupkg, XML docs); verify `dotnet pack` output contains all five TFMs, the targets files, the analyzer under `analyzers/dotnet/cs`, README, and passes `dotnet validate package` / Package Validation
- [x] 9.3 Verify a Native AOT publish of a net10.0 sample consumer produces no warnings from Stringlet
- [x] 9.4 Add `.github/workflows/ci.yml` (Windows + Linux, all TFMs, net48 x86/x64 on Windows); verify it runs green on a pushed branch (green on `main` for every push since v0.1.0: Windows and Linux jobs, net48 x86 and x64 on Windows)
- [x] 9.5 Add `.github/workflows/release.yml` (on `v*` tag: test, pack, NuGet Trusted Publishing via OIDC); verify with a dry-run job (`--dry-run`/pack-only) and document the one-time nuget.org trusted-publisher setup in README (verified by real publishes of v0.1.0–v0.7.0 rather than a dry run; the one-time setup is documented at the top of `release.yml` instead of the README, which is also the NuGet package page)

## 10. Benchmarks and README (spec: stringlet-benchmarks)

- [x] 10.1 Add `benchmarks/Stringlet.Benchmarks/data/moby-dick.txt` (Project Gutenberg #2701 with header/footer stripped); verify no "Project Gutenberg" license boilerplate remains
- [x] 10.2 Add deterministic seeded CSV (~100k rows) and log (~200k lines) generators; verify two runs are byte-identical
- [x] 10.3 Implement word-frequency, CSV-parse, and log-filter benchmarks in three variants each (string / Stringlet with identical code / Stringlet enumerator); verify a test asserts equal results across variants and that string/Stringlet variants differ only in type keywords
- [x] 10.4 Add micro-benchmarks (Substring chains, Split, Trim, IndexOf, Equals/GetHashCode, no-op Replace) vs string and span on net10/net11; verify they run via `dotnet run -c Release`
- [x] 10.5 Write README: pitch, install, quick start (the "The Quick Brown" example), drop-in migration notes (explicit string conversion, `??`, `switch` on constants via `AsSpan()`), null semantics, retention/`Detach` section, hashing/culture notes for netstandard2.0, benchmark tables with environment; verify every code snippet compiles in a doc-snippet test

## 11. Integration checks

- [x] 11.1 Run full test suite across all TFMs and both OSes in CI; verify green (CI runs every test project on every target on both OSes)
- [x] 11.2 Run `openspec validate add-stringlet-core-library --strict`; verify no errors

## Workflow follow-up

- Review changes and commit only after the user explicitly approves.
- Archive the change (with spec sync) after review.
