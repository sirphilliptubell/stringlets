# Design

## Context

Greenfield repository (only LICENSE/.gitignore). See proposal.md for motivation and specs/ for the behavior contract. Constraints: five target frameworks spanning netstandard2.0 (no in-box spans, no `Index`/`Range`, no span-based `CompareInfo` or `string.GetHashCode(ReadOnlySpan<char>)`) through net11.0; performance is the top priority; drop-in fidelity with `System.String` must not be traded for speed.

## Goals / Non-Goals

**Goals:**
- Hot paths (`Length`, indexer, slicing, `AsSpan`, equality, hashing) compile to minimal, inlinable, bounds-check-light code.
- One source tree; per-TFM differences confined to small `#if` regions and polyfill files.
- Fidelity verified by differential tests rather than by inspection.

**Non-Goals:**
- Wrapping `char[]`, `Memory<char>`, or pooled buffers (string-only by design).
- Roslyn analyzers / code fixes (possible follow-up package).
- Newtonsoft.Json support, `IConvertible`, `TypeConverter`.
- Automatic detaching heuristics.

## Decisions

### D1. Layout: `string _value; int _start; int _length` (not `ReadOnlyMemory<char>`)
Same 16 bytes as `ReadOnlyMemory<char>` but avoids its object-type dispatch on every `.Span`. `AsSpan()` is `_value.AsSpan(_start, _length)` (null-safe: a null string yields an empty span, which gives null-as-empty semantics for free). `OriginalString`/`Start` are field reads. Alternative `ReadOnlyMemory<char>` + `MemoryMarshal.TryGetString` rejected for per-access overhead.

### D2. Two constructor paths
Public constructors validate once (single unsigned-compare check). A private `Stringlet(string, int, int, bool unchecked)`-style constructor is used by all internal slicing whose bounds are already proven, so chained operations pay no repeated validation. No `unsafe` code; `MemoryMarshal`/`Unsafe` only where a benchmark proves a gain.

### D3. Delegate algorithms to span primitives
Searching, trimming, comparing, and splitting are implemented over `ReadOnlySpan<char>` via `MemoryExtensions` (vectorized on net8+), using `SearchValues<char>` on net8+ for `IndexOfAny`/`Split` with multiple separators and `Trim(char[])`. On netstandard2.0 the `System.Memory` package's implementations are used. We do not hand-roll SIMD.

### D4. Hash parity strategy (layered)
1. `IsWholeString` → `_value.GetHashCode()` (all runtimes).
2. net6+ builds → `string.GetHashCode(ReadOnlySpan<char>)`.
3. netstandard2.0 build → at type init, probe via reflection for `string.GetHashCode(ReadOnlySpan<char>)` (present on .NET Core 3.0+/.NET 5 runtimes; `System.Memory`'s span type-forwards to CoreLib there) and bind it to a custom `delegate int SpanHasher(ReadOnlySpan<char>)` (generic `Func<>` cannot take a ref struct).
4. Else, on .NET Framework with randomized hashing disabled (the default), a port of the legacy 32-/64-bit algorithm selected by `IntPtr.Size`; validated by differential tests on net48.
5. Else (Mono/Unity/unknown, or randomized hashing on Framework) → `ToString().GetHashCode()` (allocates; exact).
The selected strategy is cached in a static readonly field so the JIT can fold the branch.

### D5. Culture-sensitive operations
net6+: `CultureInfo.CurrentCulture.CompareInfo` span overloads (`IsPrefix`, `IndexOf`, `Compare`), no allocation. netstandard2.0: those overloads don't exist, so culture paths on a non-whole Stringlet materialize via `ToString()` (exact, allocates). Ordinal paths never allocate on any target.

### D6. Range support without a public `System.Range` dependency
C# lowers `s[a..b]` to `Slice(start, length)` when a type has `Length`/`Count` and `Slice(int, int)` (pattern-based), which works on netstandard2.0 even if no `System.Range` exists. On net6+ we additionally expose `this[Range]`/`this[Index]` for explicit `Range` values. Any internal `Index`/`Range` polyfill for netstandard2.0 is `internal` to avoid type conflicts with consumers.

### D7. Producing operations return Stringlet, short-circuit first
Each producing method first runs a cheap detection (e.g. `IndexOf(oldValue) < 0` for `Replace`, `IndexOfAnyInRange('a','z') < 0` for ordinal/invariant `ToUpper`, width check for `Pad*`) and returns `this` if unchanged. Otherwise it builds the result with `string.Create` (net6+) or a pooled/stack buffer + `new string(char*, …)` equivalent (ns2.0), then wraps it as a whole-string Stringlet.

### D8. Split / enumerators
`Split` does a counting pass (or a growable stack buffer of ranges) then allocates exactly one `Stringlet[]`. `EnumerateSplit` / `EnumerateLines` return `ref`-free structs (`SplitEnumerable`/`SplitEnumerator`, `LineEnumerable`/`LineEnumerator`) holding a Stringlet + state; `Current` is a Stringlet, so pieces are storable. `EnumerateLines` mirrors .NET's `string.EnumerateLines`/`ReplaceLineEndings` terminator set (CR, LF, CRLF, NEL, LS, PS, FF).

### D9. Operator overload set to avoid ambiguity
Equality: `==`/`!=` for (Stringlet,Stringlet), (Stringlet,string), (string,Stringlet). Concatenation `+` for the same three pairs. Because `string → Stringlet` is user-defined while `null` and literals convert to `string` via standard conversion, `s == null` and `s == "x"` bind to the (Stringlet,string) overload unambiguously. `CompileTests` project locks this in.

### D10. Namespace + auto global using
Types in `Stringlets`. `build/Stringlet.targets` (and `buildTransitive/`) adds `<Using Include="Stringlets" Condition="'$(StringletImplicitUsing)' != 'false'" />`. It is a `.targets` file, not `.props`, because NuGet imports `.props` before the project body, so an opt-out property set in the consumer's project would not be visible yet. MSBuild `Using` items are ignored by pre-C#10 compilers.

### D11. Interop
net6+: `ISpanFormattable.TryFormat` copies the span into the destination; `$"{s}"` therefore uses `DefaultInterpolatedStringHandler.AppendFormatted<Stringlet>` with no boxing. `[JsonConverter(typeof(StringletJsonConverter))]` applied via `#if NET6_0_OR_GREATER`; the converter reads with `reader.GetString()` and writes with `writer.WriteStringValue(s.AsSpan())`.

### D12. Repository layout and tooling
```
Stringlet.slnx
Directory.Build.props        (LangVersion latest, Nullable, TreatWarningsAsErrors, Deterministic, SourceLink, MinVer)
src/Stringlet/               (partial struct split by area: Core, Search, Compare, Split, Transform, Statics, Enumerators, Hashing, Polyfills/)
tests/Stringlet.Tests/       (TUnit + CsCheck 2.14.1; TFMs net48;net8.0;net10.0;net11.0)
tests/Stringlet.Tests.NetStandard/ (same test sources, run against the netstandard2.0 build on net10.0)
tests/Stringlet.CompileTests/(compiles only; asserts overload binding via a small source-generator-free trick: typed helper methods + TreatWarningsAsErrors)
benchmarks/Stringlet.Benchmarks/ (BenchmarkDotNet; data/moby-dick.txt; generators for CSV/log)
.github/workflows/ci.yml, release.yml
```
`Microsoft.CodeAnalysis.PublicApiAnalyzers` tracks the API in `PublicAPI.Shipped/Unshipped.txt` per TFM.

### D13. Testing approach
- Differential property tests: generate (source string, start, length, args) with CsCheck; run op on `string` slice vs Stringlet; assert equal content/exception type. Inputs include surrogate pairs, `\0`, soft hyphen, Turkish i, and all line terminators; run under `InvariantCulture`, `en-US`, and `tr-TR`.
- Allocation guards: `GC.GetAllocatedBytesForCurrentThread()` deltas on net8+ (warm-up call first to exclude JIT/tiering allocations).
- Hash parity tests run on net48 (x86 and x64) and modern TFMs.

## Risks / Trade-offs

- [Implicit `ReadOnlySpan<char>` conversion causes ambiguous overloads on some BCL APIs or compiler versions] → CompileTests project per TFM; document `AsSpan()` workaround; can be revisited before 1.0.
- [Retention of large source strings] → `Detach`, debugger display, README section.
- [Legacy .NET Framework hash port diverges from runtime in some configuration] → detect `UseRandomizedStringHashAlgorithm` and fall back; differential tests on x86/x64 net48.
- [netstandard2.0 culture-sensitive ops and Mono hashing allocate] → accepted for exactness; documented.
- [Surface area is large (hundreds of overloads)] → generated checklist from reflection over `System.String` in a test that fails when a non-excluded member is missing.
- [`IEnumerable<char>` boxing via LINQ] → accepted for compatibility; struct `GetEnumerator` covers `foreach`.
- [Third-party `System` namespace collision avoided, but `Stringlets` must not collide with type name] → namespace `Stringlets`, type `Stringlet`.

## Migration Plan

Not applicable (new package). Release 0.x until the API settles; breaking changes allowed before 1.0.

## Open Questions

- Exact list of BCL APIs in the compile-test matrix beyond the required set (can grow over time).
- Whether to also expose a `StringletBuilder` — deferred, not in this change.

## Implementation notes (recorded during apply)

- Tests use **TUnit** (user decision during implementation, replacing xUnit v3) on Microsoft.Testing.Platform (`global.json` `test.runner`).
- **CsCheck is pinned to 2.14.1**: CsCheck 3.0+ dropped netstandard2.0 (5.x supports only net10+), and the suite must also run on net48 and net8.
- A second test project, `Stringlet.Tests.NetStandard`, compiles the same test sources against the **netstandard2.0 build** running on net10.0, so ns2.0-only code paths (reflection-bound hashing, materialization fallbacks) are exercised on a modern runtime as well as on .NET Framework.
- **No bait-and-switch:** every netstandard2.0 public member also exists in each net* build. Members built on types missing from netstandard2.0 (`SpanAction`, `DefaultInterpolatedStringHandler`, `CompositeFormat`, `Rune`, `Index`/`Range`) exist only on the TFMs that have those types.
- **netstandard2.0 culture work:** culture-sensitive *and* `OrdinalIgnoreCase` operations on a partial view, plus all string `LastIndexOf` overloads (whose empty-value and argument fix-up rules differ between .NET Framework and .NET Core), materialize a string and call the runtime's own `string` method, so results match the running runtime exactly. Pure ordinal operations never allocate.
- `Replace(..., StringComparison)` / `Replace(..., bool, CultureInfo)` on netstandard2.0 bind the runtime's `string` overloads through reflection when present (.NET Core); on .NET Framework, which lacks them, a portable fallback assumes the match length equals `oldValue.Length`.
- Extra drop-in overloads beyond `System.String`: `Split`/`EnumerateSplit`, `Join` and `Concat` also accept `string[]` / `IEnumerable<string>` so code that keeps string arrays still binds directly.
- **BCL nondeterminism in culture-sensitive `LastIndexOf`:** on Windows (ICU) with .NET 8, 10 and 11, culture-sensitive `string.LastIndexOf` and `CompareInfo.LastIndexOf(span, …)` sometimes return a result that depends on the *previous* call (it can alternate call by call; e.g. the same 20-char search returned 18, -1, 18). This reproduces with no Stringlet code involved. Stringlet calls the same APIs, so it matches `string` including this behavior. The differential harness therefore re-evaluates a mismatch a few times and accepts it if any `string` outcome equals any Stringlet outcome; a deterministic fidelity bug never shares an outcome and still fails.
- `IndexOfAny`/`LastIndexOfAny` specialize 1–3 characters and otherwise delegate to `MemoryExtensions.IndexOfAny(ReadOnlySpan<char>)`, which uses the runtime's vectorized probabilistic map (the `SearchValues` machinery) on net8+; a per-call `SearchValues.Create` would cost more than it saves for ad-hoc `char[]` arguments.
- **Overload resolution with C# 14 first-class spans:** a `string` argument converts both to `Stringlet` (user-defined) and to `ReadOnlySpan<char>` (span conversion). Without help, `Stringlet.Concat(str, stringlet)` is ambiguous, and `s.Split("ab")` could bind to `Split(params ReadOnlySpan<char>)` (split on any of the chars) instead of the string separator. The Stringlet-typed `Concat` (2–4 args), `Split(Stringlet …)` and `EnumerateSplit(Stringlet …)` overloads carry `[OverloadResolutionPriority(1)]` (polyfilled below net9; C# 13+ honors it by name). Compilers older than C# 13 ignore it but also lack span conversions, so the better-conversion-target rule already picks `Stringlet`. `Stringlet.CompileTests` pins this down.
- **Span conversion vs `object` overloads (decided during apply):** with the implicit `Stringlet → ReadOnlySpan<char>` conversion, `StringBuilder.Append(s)`, `TextWriter.Write(s)`, `Console.Write(s)` and `string.Concat(s, s)` are ambiguous on net6+ (boxing and the user-defined span conversion rank equally). Extension methods cannot break the tie: C# considers them only when no instance method is applicable (verified, including C# 14 `extension` blocks). Removing the conversion would make those calls bind to `object` and silently copy via `ToString()`. Decision: keep the conversion, document `.AsSpan()`, and ship an analyzer + code fix (`STRINGLET001` for silent boxing where a span sibling exists; a fix for CS0121 inserting `.AsSpan()`).
- **.NET 11 additions (decided during apply):** `String` members new in .NET 11 are mirrored too, and brought to older targets where their parameter types exist (`Rune` overloads on net6+, everything else on all targets). Older targets reproduce .NET 11 behavior, not the running runtime's, since the runtime has no such member to defer to.

### Packaging and benchmark notes (implementation)

- The implicit using ships as `build/Stringlet.targets` (and `buildTransitive/`), not `.props`: NuGet imports `.props` before the consumer's project body, so `<StringletImplicitUsing>false</StringletImplicitUsing>` would not yet be set there.
- The analyzer (`Stringlet.Analyzers`, netstandard2.0, Roslyn 4.8) is packed into `analyzers/dotnet/cs`. Its tests use a current Roslyn (5.x) so test sources compile as C# 14. STRINGLET001 fires only for compiler-inserted boxing (an explicit `(object)s` is intentional) and also when the span sibling has extra optional parameters.
- RS0026/RS0027 are suppressed: System.String's `Split` overload set (several overloads with optional parameters) is mirrored deliberately. All other PublicAPI rules are enforced, with per-TFM baselines in `PublicAPI/<tfm>/`.
- README snippets (`csharp` fences) are compiled and run by `ReadmeSnippetTests`; a `Console.WriteLine(x); // value` comment is asserted. `cs` fences are reserved for deliberately non-compiling examples.
- The CSV/log generators use their own xorshift PRNG because `System.Random`'s seeded sequence is not guaranteed across runtimes; their output hashes are pinned in `WorkloadTests`.
- `Split` (array) finds every separator in one pass into a stack buffer (pooled when it outgrows 128), vectorized for a single `char` on net8+, then allocates the result exactly once. `RemoveEmptyEntries` alone uses a count-then-fill loop; trimming and count limits go through a general loop that mirrors `SplitEnumerator`. Count ≤ 1, empty sources, sources without a separator and multiple string separators fall back to the enumerator. This took `Split` on 18 short words from 485 ns to ~160 ns (`string.Split`: ~265 ns).
- `SplitEnumerator.MoveNext` has a direct path for a single `char` separator without trimming or a count limit (285 → ~185 ns on the same input). A buffered bitmask scan inside the enumerator was measured and rejected: it gave no gain because the time was in the enumerator's general machinery.
- `EnumerateLines` uses a static `SearchValues<char>` on net8+: plain `IndexOfAny` with its six terminators falls back to a slow probabilistic search (log-filter workload 18.7 → 7.1 ms).

### TrimEntries and EnumerateSplit notes

- `Split` with `TrimEntries` was slower than `string.Split` because each piece was trimmed twice (once to count, once to emit). It now trims in a single pass: directly into an exact array without `RemoveEmptyEntries`, or into a `count`-sized array that is resized once with it.
- `EnumerateSplit` reuses the first separator search instead of repeating it, and takes a direct path for the common case (single char, no trimming, no count limit), including the first `MoveNext`.
- Measured and ruled out as causes of the remaining gap to a minimal hand-written enumerator: struct size, and the `try/finally` that `foreach` adds for `IDisposable` (a `while` loop over the same enumerator is no faster).
- The remaining per-piece gap is inlining: a minimal enumerator with `NoInlining` on `MoveNext` is slower than `SplitEnumerator`. The general `MoveNext` is too large to inline, and splitting it into an inlined fast path plus an out-of-line general path measured worse. The enumerator is still allocation-free and faster than `string.Split`.

### Package rename

The package ID and assembly are `Stringlets` (and `Stringlets.Embedded` / `Stringlets.Analyzers`), matching the
namespace. The main type keeps its name, `Stringlet`, and project folders keep theirs. An earlier pre-release was
published as `Stringlet`; it is to be unlisted and deprecated on nuget.org in favour of `Stringlets`.

### Ordinal casing depends on the OS's ICU

.NET 11's `ToUpperOrdinal`/`ToLowerOrdinal` take their data from the operating system's ICU, so .NET 11 itself returns
different results on machines with different ICU versions for characters only newer Unicode versions case (for
example U+019B -> U+A7DC, Unicode 16). The generated table used on older targets therefore matches .NET 11 except for
such characters. The exhaustive test allows a difference only where one side maps the character and the other leaves it
unchanged. The table should be regenerated on the newest ICU available, so it is not behind.
