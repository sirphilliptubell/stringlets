# Stringlet

[![NuGet](https://img.shields.io/nuget/v/Stringlets)](https://www.nuget.org/packages/Stringlets)
[![NuGet downloads](https://img.shields.io/nuget/dt/Stringlets)](https://www.nuget.org/packages/Stringlets)
[![CI](https://github.com/sirphilliptubell/stringlets/actions/workflows/ci.yml/badge.svg)](https://github.com/sirphilliptubell/stringlets/actions/workflows/ci.yml)

**A zero-copy string view with the `System.String` API.** `Stringlet` is a 16-byte `readonly struct` holding a string
reference, a start index and a length. `Substring`, `Split`, `Trim` and friends return new views over the *same*
string instead of copying characters, so changing `string` to `Stringlet` in text-heavy code mostly still compiles
and allocates far less.

Unlike `ReadOnlySpan<char>`, a `Stringlet` can live in fields, collections, dictionary keys, async methods and LINQ.

```
dotnet add package Stringlets
```

The package and its namespace are `Stringlets`; the type is `Stringlet`. Targets `netstandard2.0`, `net6.0`, `net8.0`,
`net10.0` and `net11.0`, so it runs on .NET Framework too. It has no dependencies on net6.0 and later.

## What it buys you

The same code with only the type names changed from `string` to `Stringlet`, and a third version rewritten with
Stringlet's streaming enumerators. Time, then memory allocated, on .NET 10:

| Workload | `string` | `Stringlet`, same code | `Stringlet`, streaming |
|---|---:|---:|---:|
| Word frequency over *Moby-Dick* (1.2 MB) | 40.1 ms, 15.1 MB | 24.6 ms, 6.4 MB | 17.3 ms, 2.4 MB |
| CSV totals by city (100k rows) | 52.8 ms, 36.7 MB | 24.4 ms, 11.5 MB | 15.7 ms, 1.4 KB |
| Log filtering (200k lines) | 75.4 ms, 39.2 MB | 10.0 ms, 3.1 MB | 7.0 ms, 544 B |

Details and every other measurement are in [Benchmarks](https://github.com/sirphilliptubell/stringlets/blob/main/docs/benchmarks.md), and every member against its `string` counterpart on .NET Framework, .NET 8 and .NET 10 is in the [benchmarks reference](https://github.com/sirphilliptubell/stringlets/blob/main/docs/benchmarks-reference.md).

## Quick start

This example parses an HTTP request line. Every piece is a view into the original text, so nothing is copied until
`ToString()` is called:

```csharp
string request = "GET /api/orders/42?expand=items&currency=EUR HTTP/1.1";
Stringlet line = request;  // implicit conversion, no copy

// Split once at the first or last separator: both sides are views, not new strings.
line.TrySplitFirst(' ', out var method, out var rest);
rest.TrySplitLast(' ', out var target, out var version);
target.TrySplitFirst('?', out var path, out var query);
path.TrySplitLast('/', out _, out var orderId);

Console.WriteLine(method == "GET");          // True
Console.WriteLine(path.StartsWith("/api/")); // True
Console.WriteLine(int.Parse(orderId) + 1);   // 43

// EnumerateSplit yields slices one at a time, without an array.
foreach (var pair in query.EnumerateSplit('&'))
{
    if (pair.TrySplitFirst('=', out var key, out var value) && key == "currency")
        Console.WriteLine(value); // EUR
}

// Nothing was copied: "42" is a view into `request`, starting at index 16.
Console.WriteLine(ReferenceEquals(orderId.OriginalString, request)); // True
Console.WriteLine(orderId.Start);                                    // 16

string id = orderId.ToString(); // the only copy, and only of 2 characters
```

The `Stringlets` namespace is imported automatically (C# 10+). To turn that off, set
`<StringletImplicitUsing>false</StringletImplicitUsing>` in your project.

## Switching from `string`

Stringlet mirrors every public member of `System.String`, with `Stringlet` wherever `string` appears, so most code
only needs its type names changed. Behavior matches `string` exactly on the same runtime and culture, including
culture-sensitive defaults such as `StartsWith(string)` and `ToUpper()`; results are differential-tested against
`string` on .NET Framework 4.8, .NET 8, 10 and 11.

Four things change:

| You wrote | With Stringlet |
|---|---|
| `string s = stringlet;` | Conversion to `string` is explicit, because it may allocate: `(string)s` or `s.ToString()`. |
| `s ?? "default"` | `Stringlet` is a struct; use `s.IsNull ? "default" : s`. |
| `switch (s) { case "a": ... }` | Switch on the span: `switch (s.AsSpan()) { case "a": ... }`. |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | A compile error, ambiguous between the `object` and `ReadOnlySpan<char>` overloads; write `s.AsSpan()`. The bundled code fix does it for you. |

The full guide is [Migrating from `string`](https://github.com/sirphilliptubell/stringlets/blob/main/docs/migrating.md).

## Three things to know

**A view keeps its whole source string alive.** A 10-character `Stringlet` cut from a 50 MB file keeps all 50 MB in
memory for as long as the view lives. When you store small views long-term, detach them:

```csharp
string file = new string('x', 1_000_000) + "needle";
Stringlet needle = new Stringlet(file).Substring(1_000_000);

Stringlet small = needle.Detach();        // copies "needle"; the 1 MB string can now be collected
Stringlet maybe = needle.Detach(100_000); // copies only if it keeps more than 100k unused characters alive
Console.WriteLine(small.IsWholeString);   // True
```

**There is a null state.** `default(Stringlet)` (or `Stringlet s = null;`) behaves like a null `string`: `s == null` and
`s.IsNull` are true and `(string)s` returns `null`. Unlike a null `string`, instance members never throw on it; they
behave as on an empty view.

**Equality is ordinal, on content.** Views over different strings with the same characters are equal, and
`GetHashCode()` returns exactly `string.GetHashCode()` for the same characters. `StringletComparer` offers the familiar
`Ordinal`, `OrdinalIgnoreCase` and culture comparers.

## When to use it

Stringlet pays off when code cuts large text into many pieces and most pieces are looked at and thrown away:

- **Parsing text formats:** CSV and other delimited files, logs, config files, HTTP and other line protocols, query
  strings, command lines.
- **Tokenizers and lexers,** where every token is a slice of the input.
- **Filtering and aggregating** large files: counting, grouping or searching lines, where few of them survive.
- **Lookups by a piece of a string,** such as matching keywords or header names without creating a string per lookup.
- **Rewriting and templating,** where the output is assembled mostly from slices of the input.
- **Code that has to store slices,** in fields, collections or across `await`, where a span cannot go.
- **Libraries that still target .NET Framework,** which has few span overloads to fall back on.

It is the wrong tool when:

- most pieces end up as strings anyway (each `ToString()` is the copy you were avoiding);
- the text is small, or the code is not allocation-sensitive: `string` is simpler;
- a span already does the job inside one method: a span is at least as cheap;
- you keep small pieces of large strings for a long time and can't detach or pool them.

How it compares with the alternatives:

| | `string` | `ReadOnlySpan<char>` | `ReadOnlyMemory<char>` | `StringSegment` | `Stringlet` |
|---|---|---|---|---|---|
| Slices without copying | No | Yes | Yes | Yes | Yes |
| Can be stored in fields and collections, and kept across `await` | Yes | No | Yes | Yes | Yes |
| Equality and hashing on content, usable as a dictionary key | Yes | No | No | Yes | Yes |
| `System.String` API | All | Searching, trimming, split enumerators | Little | A subset | All |

`StringSegment` is in the `Microsoft.Extensions.Primitives` package.

## Features

| Feature | In short | Documentation |
|---|---|---|
| The `System.String` API | Every member, returning views; members added in .NET 11 on every target. | [Migrating](https://github.com/sirphilliptubell/stringlets/blob/main/docs/migrating.md) |
| Slicing helpers | `TrySplitFirst`, `Before`/`After`, `RemovePrefix`, ranges, `EnumerateSplit`, `EnumerateLines`, and slices relative to the source (`Preceding`, `Through`, `GapTo`). | [Migrating](https://github.com/sirphilliptubell/stringlets/blob/main/docs/migrating.md#additions-beyond-systemstring) |
| Interop | Implicit conversion to `ReadOnlySpan<char>`, allocation-free interpolation, `ReadOnlyMemory<char>` round trips, a `System.Text.Json` converter. | [Migrating](https://github.com/sirphilliptubell/stringlets/blob/main/docs/migrating.md#interop) |
| Parsing | Integers and GUIDs parsed in place, on every target including .NET Framework. | [Migrating](https://github.com/sirphilliptubell/stringlets/blob/main/docs/migrating.md#parsing-numbers-and-guids) |
| `StringletDictionary<TValue>` | A dictionary you look up by slice or span without allocating, on every target. | [Collections](https://github.com/sirphilliptubell/stringlets/blob/main/docs/collections.md#stringletdictionary) |
| Lookups in string-keyed collections | `dict.TryGetValue(slice, ...)` on `Dictionary<string, T>`, `HashSet<string>`, frozen and concurrent collections. | [Collections](https://github.com/sirphilliptubell/stringlets/blob/main/docs/collections.md#looking-up-string-keyed-collections) |
| `StringletPool` | One shared string per distinct value, for parsers that keep what they read. | [Collections](https://github.com/sirphilliptubell/stringlets/blob/main/docs/collections.md#string-pooling-stringletpool) |
| `StringletBuilder`, `ValueStringletBuilder` | `StringBuilder`'s API, referencing long slices instead of copying them twice. | [Builders](https://github.com/sirphilliptubell/stringlets/blob/main/docs/builders.md) |
| `Casing` | Change case in the same copy that makes the string or fills the builder. | [Builders](https://github.com/sirphilliptubell/stringlets/blob/main/docs/builders.md#changing-case-casing) |
| UTF-8 output | Encode a view or a builder to UTF-8 without making a string first. | [Builders](https://github.com/sirphilliptubell/stringlets/blob/main/docs/builders.md#utf-8-output) |
| `Stringlet.ReadLines` | Read a file or `TextReader` line by line, as views over shared blocks. | [Text I/O](https://github.com/sirphilliptubell/stringlets/blob/main/docs/text-io.md#reading-lines) |
| Regular expressions | Matches and splits as views over the source. | [Text I/O](https://github.com/sirphilliptubell/stringlets/blob/main/docs/text-io.md#regular-expressions) |
| Analyzers and code fixes | Fix the ambiguous-overload error and remove needless `ToString()` calls. | [Analyzers](https://github.com/sirphilliptubell/stringlets/blob/main/docs/analyzers.md) |

What differs between targets is in [Platform notes](https://github.com/sirphilliptubell/stringlets/blob/main/docs/platform-notes.md).

## Performance

The gain comes from not copying: a slice costs no allocation, so code that slices a lot runs faster and leaves the
garbage collector less to do. The more of the work is slicing, and the fewer pieces are turned back into strings, the
bigger the gain; the workloads at the top are typical.

Everything else aims for parity. Each member is meant to be as fast as the `string` or span method it mirrors, apart
from the small fixed cost of calling it through a view (a nanosecond or two on a short operation). Do not expect a
single `IndexOf` or `Equals` to be faster than `string`'s.

A few things are slower than the plain alternative, and are worth using for other reasons:

- **`StringletPool`** takes about 25 ns per lookup, where creating a short string takes about 10 ns. It saves memory
  when the strings are kept, not time.
- **`ToString(Casing)`** on short ASCII text is slower than `string.ToUpperInvariant()` when you already have a string.
  It wins when the alternative is two copies.
- **`StringletBuilder`** costs 1–2 ns more per append than `StringBuilder` for very short pieces. It is up to twice as
  fast for long slices, and allocates about half as much unless the `StringBuilder` is reused.
- **`Dictionary<Stringlet, T>`** is slower than `Dictionary<string, T>` on long keys. `StringletDictionary<TValue>` is
  faster than both.

The numbers behind all of this are in [Benchmarks](https://github.com/sirphilliptubell/stringlets/blob/main/docs/benchmarks.md).

## Embedding Stringlet in your library

If you publish a library and want Stringlet inside it without giving your users a package dependency or showing
`Stringlet` in your API, the **Stringlets.Embedded** package compiles the source into your assembly as `internal`
types. See [Embedding Stringlet in your library](https://github.com/sirphilliptubell/stringlets/blob/main/docs/embedding.md).

## License

MIT. The benchmark text *Moby-Dick* (Herman Melville, 1851) is in the public domain.
