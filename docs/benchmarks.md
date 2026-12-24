# Benchmarks

Every measurement quoted in the documentation, in one place. Back to the [README](../README.md).

All figures: BenchmarkDotNet 0.15.8, Windows 11, AMD Ryzen 7 2700X, .NET 10.0.16 (x64 RyuJIT). They are one machine and
one runtime, so read them as ratios, not absolutes. Source:
[`benchmarks/Stringlet.Benchmarks`](../benchmarks/Stringlet.Benchmarks); the class for each table is named beside it.

The aim is that every member is as fast as or faster than the `string` or span method it mirrors, apart from the small
fixed cost of delegating to it ([ADR 0002](adr/0002-performance-parity-with-bcl.md)). Where something is slower, the
tables below show it and the text says why.

The tables here tell stories about whole workloads. For every public `Stringlet` member against its counterpart, on
.NET Framework 4.8, .NET 8 and .NET 10, see the generated [benchmarks reference](benchmarks-reference.md).

## Run them yourself

```
cd benchmarks/Stringlet.Benchmarks
dotnet run -c Release -f net10.0 -- --filter "*"
```

BenchmarkDotNet 0.15.8 does not yet recognize .NET 11; on `-f net11.0` add `--inProcess`.
On Windows, `-f net48` runs the classes that compile on .NET Framework (`IgnoreCaseBenchmarks`, `MicroBenchmarks`,
`NetFrameworkHashingBenchmarks`). To compare both runtimes in one run, use
`-f net10.0 -- --filter "*NetFrameworkHashing*" --runtimes net48 net10.0`.

### Updating the benchmarks reference

The [benchmarks reference](benchmarks-reference.md) is generated from `benchmarks/results/<target>.json` and
`benchmarks/coverage.json` by a small tool. From the repository root, with the library's changes committed (runs refuse
uncommitted `src/Stringlet` code unless given `--allow-dirty`):

```
dotnet run --project benchmarks/Stringlet.BenchmarkTools -- affected          # what changed on each target since the stored results
dotnet run --project benchmarks/Stringlet.BenchmarkTools -- run --affected    # re-run just that, on the targets it changed
dotnet run --project benchmarks/Stringlet.BenchmarkTools -- run --all         # everything: about 8 h 20 min
```

`run` measures one target after another (`--targets net48,net8.0,net10.0`), merges the results, regenerates the page
and checks it: a member slower than its counterpart by more than 10% and 2 ns, or allocating more, needs an explanation
in `coverage.json`. Leave the machine otherwise idle while it runs. `render` and `check` also work on their own.

After each merge, `run` also scores each target and appends the scores to `benchmarks/results/summary-history.json`.
The page shows them under "Summary": the time score is the geometric mean of every case's time ratio, and the
allocation score is Stringlet's total bytes divided by the counterparts'. Lower is better for both, so the history
should trend down. `summary` prints the current scores, and `summary --backfill` rebuilds the history from the
results' git history.

Each run records how long every benchmark class took in `benchmarks/results/run-times.json`, and the time `affected`
and `run` print beforehand comes from those numbers. Each case takes about 15 seconds. The first full run, on
2026-12-22, took:

| Class | Cases (.NET 10) | .NET Framework 4.8 | .NET 8 | .NET 10 |
|---|--:|--:|--:|--:|
| Casing | 72 | 16 min 34 s | 17 min 27 s | 17 min 14 s |
| Equality | 66 | 15 min 1 s | 16 min 49 s | 16 min 6 s |
| Parse | 20 | 4 min 38 s | 4 min 56 s | 5 min 27 s |
| Search | 96 | 22 min 50 s | 24 min 27 s | 26 min 17 s |
| Slice | 144 | 36 min 5 s | 41 min 6 s | 42 min 12 s |
| Split | 72 | 15 min 7 s | 17 min 6 s | 17 min 18 s |
| Transform | 156 | 37 min 13 s | 40 min 17 s | 42 min 16 s |
| Utf8 | 30 | 7 min 6 s | 8 min 3 s | 7 min 38 s |
| **Total** | 656 | **2 h 35 min** | **2 h 50 min** | **2 h 54 min** |

## Whole workloads

Source: `ReadmeBenchmarks`.

The same code with only the type names changed (`string` → `Stringlet`), plus a third column written with Stringlet's
streaming enumerators. A test keeps the `string` and `Stringlet` versions identical apart from the type names.

**Word frequency over *Moby-Dick*** (1.2 MB, split into lines and words, trimmed, counted case-insensitively)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 40.1 ms | 15.12 MB |
| `Stringlet` (same code) | 24.6 ms (0.61×) | 6.42 MB (0.42×) |
| `Stringlet` with `EnumerateSplit` | 17.3 ms (0.43×) | 2.40 MB (0.16×) |

**CSV totals by city** (100k rows, `Split` per row, `decimal.Parse` of one field)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 52.8 ms | 36.69 MB |
| `Stringlet` (same code) | 24.4 ms (0.46×) | 11.45 MB (0.31×) |
| `Stringlet` with `EnumerateSplit` | 15.7 ms (0.30×) | 1.4 KB |

**Log filtering** (200k lines, count `[ERROR]` lines per component)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 75.4 ms | 39.21 MB |
| `Stringlet` (same code) | 10.0 ms (0.13×) | 3.05 MB (0.08×) |
| `Stringlet` with `EnumerateLines` | 7.0 ms (0.09×) | 544 B |

The remaining `Stringlet` allocations are the arrays `Split` returns and the dictionaries themselves.

## Dictionary lookups

Source: `StringCollectionLookupBenchmarks`.

Time per lookup in a 100-key dictionary, with slice keys of 8 and 32 chars, half of them
hits:

| Lookup | 8 chars, ordinal | 32 chars, ordinal | 8 chars, ignore case | 32 chars, ignore case | Allocated |
|---|---:|---:|---:|---:|---:|
| `dict.TryGetValue(slice.ToString(), …)` | 19.8 ns | 28.5 ns | 33.6 ns | 46.6 ns | 40–88 B |
| `dict.TryGetValue(slice, …)` | 18.1 ns | 22.7 ns | 31.0 ns | 40.2 ns | 0 |
| The same, through `IReadOnlyDictionary` | 19.9 ns | 24.6 ns | 32.1 ns | 41.2 ns | 0 |
| A held `GetAlternateLookup<ReadOnlySpan<char>>()` | 13.0 ns | 18.3 ns | 24.5 ns | 35.9 ns | 0 |
| `Dictionary<Stringlet, int>` | 15.9 ns | 34.7 ns | 24.1 ns | 43.7 ns | 0 |
| `StringletDictionary<int>` | 9.7 ns | 17.6 ns | 18.0 ns | 23.4 ns | 0 |

The extension methods remove the allocation and are as fast or faster than `ToString()`, and the gap grows with key
length. Each call checks whether the dictionary's comparer supports span lookup, which costs about 5 ns. In a hot loop
over one dictionary, hold the alternate lookup yourself to skip that check. `Dictionary<string, T>` hashes its keys
with a faster non-randomized hash than `Stringlet.GetHashCode()`, so it beats `Dictionary<Stringlet, T>` on longer
keys. `StringletDictionary<TValue>` uses the same kind of hash and needs no
span-lookup check or span conversion, so it is the fastest of all here, ignoring case most of all.

## String pooling

Source: `StringletPoolBenchmarks`.

Time per token, for 10,000 slices of 6–24 characters with every value already pooled:

| Method | 50 distinct | 5,000 distinct | Allocated |
|---|---:|---:|---:|
| `token.ToString()` | 9.9 ns | 10.0 ns | 52 B |
| `pool.GetOrAdd(token)` | 24.8 ns | 29.1 ns | 0 |
| `HashSet<string>` with a span alternate lookup (.NET 9 and later only) | 25.0 ns | 26.5 ns | 0 |

Pooling is slower than allocating: creating a short string costs about 10 ns, and finding one in a table costs more. It
pays off when the strings are kept, because the heap then holds one copy per distinct value.

## Reading lines

Source: `LineReadingBenchmarks`.

Reading every line of a UTF-8 file and summing the line lengths,; time, then allocated:

| Method | *Moby-Dick* (1.2 MB) | Log (200k lines, 16 MB) |
|---|---:|---:|
| `File.ReadLines(path)` | 2.34 ms, 2.74 MB | 26.0 ms, 36.7 MB |
| `File.ReadAllText(path)`, then `EnumerateLines()` | 4.15 ms, 4.68 MB | 51.0 ms, 64.6 MB |
| `Stringlet.ReadLines(path)` | 2.02 ms, 2.33 MB | 22.9 ms, 32.2 MB |
| `File.ReadLinesAsync(path)` | 8.10 ms, 4.31 MB | 108.0 ms, 51.2 MB |
| `Stringlet.ReadLinesAsync(path)` | 7.56 ms, 2.34 MB | 100.4 ms, 32.3 MB |

`Stringlet.ReadLines` is 12–14% faster than `File.ReadLines` and allocates 12–15% less. The saving in bytes is modest
because the characters still have to live in strings; what goes away is the per-string overhead and one object per
line, so the garbage collector tracks one string per block instead of thousands. Reading the whole file first is
slowest, and puts the file on the large object heap. Async reading costs about four times as much as synchronous
reading for both, which is the cost of asynchronous file I/O rather than of splitting lines. Blocks of 8K and 16K
characters measured the same as the default.

## Builders

Source: `BuilderBenchmarks` and `BuilderFormattingBenchmarks`.

Append every piece, then `ToString`; "reused" clears and refills one builder; time, then allocated.

| Content | `StringBuilder` | `StringBuilder` reused | `StringletBuilder` | `StringletBuilder` reused | `ValueStringletBuilder` |
|---|---:|---:|---:|---:|---:|
| 100 × 1,000-char slices | 132.0 μs, 400 KB | 75.2 μs, 195 KB | 68.7 μs, 195 KB | 67.6 μs, 195 KB | 79.9 μs, 195 KB |
| 1,000 × 40-char slices | 14.2 μs, 162 KB | 10.3 μs, 78 KB | 11.8 μs, 78 KB | 11.2 μs, 78 KB | 16.2 μs, 78 KB |
| 10,000 words | 107.8 μs, 183 KB | 63.6 μs, 88 KB | 104.7 μs, 88 KB | 102.4 μs, 88 KB | 90.3 μs, 88 KB |

| Workload (1,000 lines) | `StringBuilder` | `StringletBuilder` | `ValueStringletBuilder` |
|---|---:|---:|---:|
| Mixed text and numbers | 154.7 μs, 119 KB | 161.4 μs, 55 KB | 163.2 μs, 55 KB |
| Interpolation | 164.9 μs, 85 KB | 170.1 μs, 38 KB | 182.2 μs, 37 KB |

`ToString()` alone takes 72 μs against `StringBuilder`'s 95 μs for the large slices, and 6.7 μs against 4.5 μs for
the 40-char slices. Each referenced piece is a separate copy, while `StringBuilder` copies a few large chunks. For many
words the two are on par: the 90 KB result lands on the large object heap, and GC noise dominates. Appending many
very short pieces costs 1–2 ns more per call than `StringBuilder`, because the builder checks that the last piece is
still open for writing. That's the gap in the "10,000 words" row once `StringBuilder` is reused.

## Casing

Source: `CasingBenchmarks` and `BuilderCasingBenchmarks`.

Uppercasing a whole-string view, compared with `string.ToUpperInvariant()` on an equivalent string and with the
two-step `ToUpperInvariant().ToString()`. "Mixed" text has an accented letter in one char of eight:

| Text | `string.ToUpperInvariant()` | `ToUpperInvariant().ToString()` | `ToString(Casing.UpperInvariant)` | `ToString(Casing.UpperAscii)` |
|---|---:|---:|---:|---:|
| 16 chars, ASCII | 22 ns | 34 ns | 37 ns | 33 ns |
| 256 chars, ASCII | 67 ns | 90 ns | 80 ns | 76 ns |
| 4,096 chars, ASCII | 739 ns | 936 ns | 793 ns | 791 ns |
| 256 chars, mixed | 1,776 ns | 1,786 ns | 1,774 ns | 408 ns |
| 4,096 chars, mixed | 28.7 μs | 28.4 μs | 28.5 μs | 4.5 μs |

Every column allocates only the result. `string.ToUpperInvariant()` stays ahead on ASCII text: it starts from a string
and needs no view or casing checks. Against the two-step conversion, `ToString(Casing)` wins from a few hundred chars
up and costs a few nanoseconds more on very short text. Slices of a longer string give the same times. `UpperAscii`
is the fast choice for identifiers and protocol text, which never need culture rules.

| 1,000 × 40-char slices, uppercased | Time | Allocated |
|---|---:|---:|
| `StringBuilder.Append(s.ToString().ToUpperInvariant())` | 54.9 μs | 281 KB |
| `StringBuilder`, then `ToString().ToUpperInvariant()` | 23.9 μs | 156 KB |
| `StringletBuilder.Append(s, Casing.UpperInvariant)` | 18.0 μs | 78 KB |
| `ValueStringletBuilder.Append(s, Casing.UpperInvariant)` | 23.1 μs | 78 KB |

## UTF-8 output

Source: `Utf8Benchmarks` and `BuilderUtf8Benchmarks`.

Encoding a slice of a longer string. "Mixed" text has an accented letter in one char of eight; allocations are in
parentheses:

| Text | `Encoding.UTF8.GetBytes(s.ToString())` | `s.ToUtf8Bytes()` | `Encoding.UTF8.GetBytes(s.AsSpan(), buf)` | `s.TryEncodeToUtf8(buf, out n)` |
|---|---:|---:|---:|---:|
| 8 chars, ASCII | 24.8 ns (72 B) | 18.9 ns (32 B) | 7.2 ns | 7.3 ns |
| 8 chars, mixed | 30.6 ns (80 B) | 29.7 ns (40 B) | 13.4 ns | 16.9 ns |
| 64 chars, ASCII | 53.7 ns (240 B) | 29.1 ns (88 B) | 10.9 ns | 12.7 ns |
| 64 chars, mixed | 95.7 ns (256 B) | 75.9 ns (104 B) | 41.6 ns | 45.3 ns |

| `Utf8.TryWrite(buf, $"[{s}]", out n)` | 8 chars, ASCII | 64 chars, ASCII | 64 chars, mixed |
|---|---:|---:|---:|
| hole `s.ToString()` | 19.1 ns (40 B) | 31.2 ns (152 B) | 63.7 ns (152 B) |
| hole `s` | 11.9 ns | 16.1 ns | 53.7 ns |

| `StringletBuilder` of 100 × 40-char slices, mixed | Time | Allocated |
|---|---:|---:|
| `Encoding.UTF8.GetBytes(b.ToString())` | 4.26 μs | 12,584 B |
| `b.ToUtf8Bytes()` | 4.92 μs | 4,560 B |
| `b.TryEncodeToUtf8(buf, out n)` | 4.28 μs | 0 B |

`ToUtf8Bytes()` skips the intermediate string, so on a Stringlet it is as fast or faster and allocates less than going
through `ToString()`. `TryEncodeToUtf8` is within a few nanoseconds of calling `Encoding` on the span directly. A
builder's `ToUtf8Bytes()` takes a little longer than `GetBytes(ToString())` but allocates about a third as much, and
`TryEncodeToUtf8` matches it without allocating.

## Regular expressions

Source: `RegexBenchmarks`.

Matching `\w+` and splitting on `\s*,\s*` (both compiled) in a 1,000-char slice:

| | Time | Allocated |
|---|---:|---:|
| `regex.Matches(s.ToString())` | 22.7 μs | 54,376 B |
| runtime `regex.EnumerateMatches(s.AsSpan())`, index and length only | 10.1 μs | 0 B |
| `s.EnumerateMatches(regex)` | 10.8 μs | 0 B |
| `regex.Split(s.ToString())` | 7.0 μs | 9,760 B |
| runtime `regex.EnumerateSplits(s.AsSpan())`, ranges only | 5.2 μs | 0 B |
| `s.EnumerateSplit(regex)` | 5.5 μs | 0 B |

The runtime's span enumerators are `ref struct`s that yield positions; the Stringlet versions cost about 5–7% more and
yield views you can keep.

## Parsing numbers and GUIDs

Source: `ParsingBenchmarks`.

Parsing a slice. "Portable" is the parser the netstandard2.0 build uses, measured here; .NET 10's own `Guid` parser
is vectorized, so there the portable one is slower than `ToString()` plus parsing, but it still allocates nothing.

| Input | `int.Parse(s.ToString())` | BCL span overload | `s.TryParse(...)` | Portable (netstandard2.0) |
|---|---|---|---|---|
| `int`, 2 digits | 17.2 ns, 32 B | 7.6 ns | 8.2 ns | 5.4 ns |
| `int`, 11 characters | 24.8 ns, 48 B | 15.8 ns | 15.6 ns | 15.0 ns |
| `ulong`, 16 hex digits | 30.1 ns, 56 B | 16.6 ns | 16.1 ns | 28.0 ns |
| `Guid`, D format | 36.1 ns, 96 B | 23.7 ns | 25.9 ns | 40.9 ns |

## .NET Framework: ignoring case

Source: `IgnoreCaseBenchmarks`, on .NET Framework 4.8.10011 (x64 RyuJIT), which uses the netstandard2.0 build.

Slices of lower-case ASCII text compared with upper-case text. Three columns per member: the `string` method on strings
that already exist, the Stringlet member on slices, and `ToString()` then the `string` method, which is what the
netstandard2.0 build did before it answered these in place. Times in ns for 8 / 32 / 256 characters.

| Member | `string` | Stringlet | `ToString()` + `string` |
|---|---:|---:|---:|
| `Equals(…, OrdinalIgnoreCase)` | 16 / 34 / 212 | 44 / 60 / 214 | 45 / 126 / 673 |
| `Compare(…, OrdinalIgnoreCase)` | 15 / 41 / 358 | 42 / 57 / 211 | 45 / 115 / 845 |
| `StartsWith(…, OrdinalIgnoreCase)` | 37 / 57 / 282 | 40 / 48 / 121 | 48 / 77 / 343 |
| `IndexOf(…, OrdinalIgnoreCase)` | 122 / 218 / 1,097 | 95 / 151 / 437 | 144 / 262 / 1,375 |
| `LastIndexOf(…, Ordinal)` | 63 / 86 / 234 | 40 / 48 / 131 | 89 / 130 / 501 |
| `Equals`, non-ASCII last character | 48 / 97 / 535 | 143 / 247 / 1,072 | 83 / 166 / 835 |

The Stringlet members allocate nothing; the `ToString()` column allocates both copies (48 to 1,091 bytes).

- **Searches** beat the `string` methods at every length: candidates are found with a vectorized search for the first
  character in either case, then confirmed in place.
- **`Equals`, `Compare` and `StartsWith` on short text are slower than `string`**, which on .NET Framework is native
  code with no slicing to do. The difference is a fixed cost of about 25 ns: creating and reading the netstandard2.0
  build's portable spans, which .NET Framework's JIT does not optimize as .NET Core's does. Comparing four characters
  at a time makes up for it on longer text: `StartsWith` is as fast as `string` from 32 characters, and `Equals`
  from 256. `Compare` is faster than `string` at 256.
- **Text outside ASCII is slower than before.** Every runtime agrees only on ASCII, so at the first character outside
  it the member falls back to copying and calling the runtime's method. The last row is the worst case: equal up to a
  non-ASCII last character, so the whole text is scanned before falling back, and the cost is that scan on top of the
  copy. Text with an earlier non-ASCII character, or that differs earlier, costs less. On .NET 6 and later none of this
  applies: the runtime's span methods are used directly.

## .NET Framework: hashing, equality, trimming and lookups

Source: `NetFrameworkHashingBenchmarks`, on .NET Framework 4.8.10011 (x64 RyuJIT), which uses the netstandard2.0 build,
and on .NET 10.0.16 for comparison. Two inputs: every word of *Moby-Dick*, and every line of `source-sample.txt` (the
library's own source, 14,535 lines, most of them indented). Each pass runs the operation once per token, on slices and
on the same tokens held as strings. The `string` column of a lookup row is `Dictionary<string, int>` looked up by a
held `string`. Nothing allocates.

**.NET Framework 4.8** (µs per pass; ratio = Stringlet ÷ `string`)

| Operation | Words: `string` | Words: Stringlet | Ratio | Lines: `string` | Lines: Stringlet | Ratio |
|---|---:|---:|---:|---:|---:|---:|
| `GetHashCode()` | 429 | 428 | 1.00 | 457 | 623 | 1.36 |
| `Equals(string)`, ordinal | 337 | 401 | 1.19 | 266 | 252 | 0.95 |
| `Trim()` | 231 | 301 | 1.30 | 679 | 432 | 0.64 |
| Lookup: `StringletDictionary<int>` by slice | 1,516 | 1,912 | 1.26 | 957 | 1,117 | 1.17 |
| Lookup: `Dictionary<Stringlet, int>` | 1,516 | 1,969 | 1.30 | 957 | 1,167 | 1.22 |

**.NET 10** (µs per pass; ratio = Stringlet ÷ `string`)

| Operation | Words: `string` | Words: Stringlet | Ratio | Lines: `string` | Lines: Stringlet | Ratio |
|---|---:|---:|---:|---:|---:|---:|
| `GetHashCode()` | 308 | 342 | 1.11 | 587 | 605 | 1.03 |
| `Equals(string)`, ordinal | 318 | 235 | 0.74 | 175 | 152 | 0.87 |
| `Trim()` | 53 | 80 | 1.51 | 436 | 157 | 0.36 |
| Lookup: `StringletDictionary<int>` by slice | 925 | 981 | 1.06 | 538 | 548 | 1.02 |
| Lookup: `Dictionary<Stringlet, int>` | 925 | 985 | 1.06 | 538 | 813 | 1.51 |

On .NET Framework the netstandard2.0 build reads text through System.Memory's portable span, whose indexer costs about
twice the string indexer per character. Hashing, ordinal equality, trimming, `StringletDictionary` and `StringletPool`
lookups, and `ToString(Casing)` therefore read the view's own string instead. The results are unchanged; before that
the ratios were 1.6 to 2.7 for most rows. What remains:

- **`GetHashCode()` matches `string` on words and is about 1.4× on lines.** The framework hashes a string in native
  code; Stringlet computes the same value in managed code, which checks the bounds of each read, and that shows on
  longer text. A version with `fixed` pointers measured 1.1× on lines, but needs `unsafe` code, which the embedded copy
  of the library cannot contain.
- **`Dictionary<Stringlet, int>` costs more than `StringletDictionary<int>`**, slightly on .NET Framework and up to
  1.5× on .NET 10: the comparer is called through an interface for every hash and comparison. Use
  `StringletDictionary` for lookups by slice.
- **Short views compare in a plain loop, longer ones with `SequenceEqual`.** The cutoff is 12 characters, from this
  sweep of ordinal `StringletDictionary` lookups on .NET Framework (µs, lines / words; 0 means always `SequenceEqual`):

  | Cutoff | 0 | 8 | 12 | 16 | 24 | 32 | never |
  |---|---:|---:|---:|---:|---:|---:|---:|
  | Lines / words | 269 / 582 | 243 / 413 | 241 / 403 | 245 / 408 | 271 / 406 | 277 / 409 | 651 / 403 |
