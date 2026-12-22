## 1. Casing and normalization

- [x] 1.1 `OrdinalCasing.ChangeWithTable`: copy ASCII runs with `Ascii.ToUpper`/`ToLower` on NET8+ and an inline
  `c < 0x80` branch below, sending only non-ASCII characters through the table (D2); property test against the
  table path on random BMP, surrogate and ASCII input
- [x] 1.2 `ChangeCase` (culture `ToUpper`/`ToLower`/`Invariant`) on NET6+: find the first character that changes, then
  write once with `string.Create`, as `ToString(Casing)` does; no zeroed 256-character buffer (D1)
- [x] 1.3 `Normalize`/`IsNormalized`: return at once for all-ASCII views (D2); tests for ASCII, decomposed and composed
  input in every `NormalizationForm`
- [ ] 1.4 Build, run the full suite, commit; re-run the Casing and Normalize/IsNormalized pairs on all three targets and
  record which flags cleared

## 2. Building strings

- [x] 2.1 `StringFactory.Create` on NET6+: one delegate, no wrapping tuple; `Concat`, `Insert` and `Remove` use
  `string.Concat(ReadOnlySpan<char>, …)` on NETCOREAPP3_0+; `PadLeft`/`PadRight` and `Replace(char, char)` call
  `string.Create` with one static lambda (D1)
- [x] 2.2 `JoinCore`, `ConcatViews`, `ConcatSpans` and `Replace(string, string)`: compute the length, then fill the new
  string directly; size any remaining `stackalloc` to the data (D1)
- [x] 2.3 `ReplaceLineEndings`: `static readonly SearchValues<char>` for the newline set on NET8+, and write once (D3)
- [x] 2.4 `Replace` with `OrdinalIgnoreCase`: span `IndexOf(…, StringComparison.OrdinalIgnoreCase)` instead of
  `CompareInfo.IndexOf` (D3); culture comparisons keep the `CompareInfo` path
- [x] 2.5 On netstandard2.0, keep or improve each of these: no extra copy through a stack buffer where a `char[]` or
  `string` constructor can take the result directly
- [ ] 2.6 Build, run the full suite, commit; re-run the Transform pairs for these members on all three targets

## 3. Splitting, enumerating and lines

- [x] 3.1 `Split(char)` calls `SplitArray` directly; `SplitArray` sizes its index buffer to the input; `CollectAnyChar`
  makes one vectorized pass like `CollectChar`; the regex `ToArray` fills an array without a `List` (D3, D4)
- [ ] 3.2 `EnumerateSplit` and `EnumerateBetween`: enumerators carry only their mode's fields and return through a
  local; the string `Between` path stops splitting twice (D4)
- [x] 3.3 `EnumerateRunes`: store the string and bounds, and take `new Rune(c)` for non-surrogates (D4)
- [ ] 3.4 `ReadLines`: one class that is its own enumerator; `ReadLinesAsync`: hand-written `IAsyncEnumerator` that
  returns a completed `ValueTask<bool>` when a line is ready (D4); tests for cancellation, disposal and lines spanning
  blocks stay green
- [x] 3.5 `GetLineIndex`/`GetLinePosition`: one `'\r'` check, then `Count('\n')` and `LastIndexOf('\n')` on NET8+ (D3)
- [ ] 3.6 `GetEnumerator` on .NET 8 and `IsNullOrWhiteSpace`: remove the bounds check in `Current`, and skip spaces with
  `IndexOfAnyExcept(' ')` before the `char.IsWhiteSpace` loop
- [ ] 3.7 Build, run the full suite, commit; re-run the Split, EnumerateSplit, EnumerateBetween, EnumerateRunes,
  ReadLines, ReadLinesAsync, GetLineIndex, GetLinePosition, GetEnumerator and IsNullOrWhiteSpace pairs

## 4. .NET Framework (netstandard2.0 build)

- [x] 4.1 Call `string`'s offset-and-length overloads on `_value` for `IndexOf`, `LastIndexOf`, `Contains`,
  `StartsWith`, `EndsWith`, `Before`, `BeforeLast`, `IndexOfAny`, `LastIndexOfAny`, `RemovePrefix`, `RemoveSuffix`
  when the runtime is .NET Framework (D5); compare with the span path on random input in a property test
- [ ] 4.2 The same for `CompareOrdinal`, `Equals`, `GetHashCode`, `CopyTo`, `ToCharArray` and `Create`
- [ ] 4.3 UTF-8 members (`GetUtf8ByteCount`, `EncodeToUtf8`, `ToUtf8Bytes`): `Encoding` overloads that take the string
  with an index and a count
- [x] 4.4 `EnumerateLines` and `ToString(Casing)` on .NET Framework: read the string, not the portable span
- [ ] 4.5 Build, run the full suite (including net48 as a 32-bit process), commit; re-run the net48 pairs of these
  members

## 5. Explanations and wrap-up

- [ ] 5.1 For each member still flagged after its re-run, report it to the user with numbers; write explanations in
  `benchmarks/coverage.json` for what is platform-bound (group C: culture comparison and casing on .NET Framework,
  non-ASCII normalization) or confirmed noise (group D), and nothing else
- [ ] 5.2 Run the benchmark tool's `affected` command against the commit before this change and confirm every member it
  lists was re-run (`run --affected` for any that was not); render the reference and confirm `check` passes and the
  page-in-sync and explained-results tests pass
- [ ] 5.3 Update `docs/benchmarks.md` sections whose hand-written numbers these fixes change (Casing, .NET Framework)
