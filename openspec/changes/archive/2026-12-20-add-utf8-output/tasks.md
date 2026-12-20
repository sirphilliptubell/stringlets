# Tasks

## 1. Transcoder and Stringlet members

- [x] 1.1 Add the internal `Utf8Core` (`GetByteCount`, `TryEncode`) following design D2. On net6+, delegate to
  `Encoding.UTF8.GetByteCount` and `Utf8.FromUtf16`. On netstandard2.0, use a scalar loop with an ASCII fast path and
  U+FFFD for unpaired surrogates. Verify: builds for every target framework with `AllowUnsafeBlocks=false`.
- [x] 1.2 Add a `Stringlet.Utf8.cs` partial with `GetUtf8ByteCount`, `TryEncodeToUtf8`, `EncodeToUtf8` and
  `ToUtf8Bytes`. Follow D3 (no write on a short destination), D4 (exact allocation) and D7 (null state is empty).
  Verify: builds for every target.
- [x] 1.3 Implement `IUtf8SpanFormattable` explicitly on `Stringlet` in net8.0 and later builds (D6), delegating to
  `TryEncodeToUtf8`. Verify: builds; `Utf8.TryWrite` with a Stringlet hole compiles on net8.0.

## 2. Builder members

- [x] 2.1 Add `GetUtf8ByteCount`, `TryEncodeToUtf8`, `EncodeToUtf8` and `ToUtf8Bytes` to `StringletBuilder`. Walk the
  pieces and encode a surrogate pair split across pieces as one character (D5). Verify: builds for every target.
- [x] 2.2 Add the same four members to `ValueStringletBuilder`, over `AsSpan()`. Verify: builds for every target.

## 3. Public API and embedding

- [x] 3.1 Append the new API to `PublicAPI.Unshipped.txt` for every target. (The explicit
  `IUtf8SpanFormattable.TryFormat` needs no entry: the analyzer does not track explicit interface members.) Verify: no RS0016 or RS0017 warnings in a Release build.
- [x] 3.2 Run Stringlet.Analyzers.Tests and Stringlet.Embedded.IntegrationTests. If the new code needs a polyfill on
  netstandard2.0, update the generator's expected lists and the OwnPolyfills fixture. Verify: both test projects
  pass.

## 4. Tests

- [x] 4.1 Add `Utf8Tests` with example tests for every spec scenario: mixed widths, a slice of a longer string, empty
  and null-state views, the short destination left unchanged, `EncodeToUtf8` throwing, a lone surrogate, and a slice
  that cuts a pair. Verify: pass on net48, net8.0, net10.0 and net11.0.
- [x] 4.2 Add CsCheck properties comparing each Stringlet member with `Encoding.UTF8.GetBytes((string)s)`, over
  random UTF-16 weighted toward surrogates and random slices, including destinations of every length from 0 to the
  exact count. Verify: pass on every test target and in Stringlet.Tests.NetStandard.
- [x] 4.3 Add CsCheck properties for both builders, built from random cut points (so pairs land on piece boundaries)
  and from mixes of `string` and Stringlet appends, comparing with `Encoding.UTF8` on `ToString()`. Include the
  `"\uD83D"` + `"\uDE00"` example. Verify: pass on every test target.
- [x] 4.4 Add `IUtf8SpanFormattable` tests on net8.0 and later: `Utf8.TryWrite` with a Stringlet hole, a format that
  is ignored, and a short destination. Verify: pass.
- [x] 4.5 Add allocation tests: `GetUtf8ByteCount` and `TryEncodeToUtf8` (Stringlet and both builders) and
  `Utf8.TryWrite` allocate nothing, and `ToUtf8Bytes` allocates only the result. Verify: pass in Release, including
  the netstandard2.0 rerun.

## 5. Benchmarks and docs

- [x] 5.1 Add `Utf8Benchmarks` comparing `Encoding.UTF8.GetBytes(s.ToString())`, `ToUtf8Bytes()`,
  `TryEncodeToUtf8` and `Encoding.UTF8.GetBytes(s.AsSpan(), buffer)`, for ASCII and non-ASCII slices of 8 and 64
  characters, plus a `StringletBuilder` against `Encoding.UTF8.GetBytes(sb.ToString())`. Verify: runs on .NET 10, and
  on net48 for the netstandard2.0 path if feasible.
- [x] 5.2 Add a README section "UTF-8 output" (with a TOC entry) covering the members, `Utf8.TryWrite`, the
  replacement behavior, and a benchmark table. Verify: the examples match the tests.
- [x] 5.3 Run the full solution test suite in Release and `openspec validate add-utf8-output --strict`. Verify:
  everything passes.
