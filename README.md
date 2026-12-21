# Stringlet

**A zero-copy string view with the `System.String` API.** `Stringlet` is a 16-byte `readonly struct` holding a string
reference, a start index and a length. `Substring`, `Split`, `Trim` and friends return new views over the *same*
string instead of copying characters, so changing `string` to `Stringlet` in text-heavy code mostly still compiles
and allocates far less.

Unlike `ReadOnlySpan<char>`, a `Stringlet` can live in fields, collections, dictionary keys, async methods and LINQ.

```
dotnet add package Stringlets
```

Targets `netstandard2.0`, `net6.0`, `net8.0`, `net10.0` and `net11.0`.

## Contents

- [Quick start](#quick-start)
- [Migrating from `string`](#migrating-from-string)
  - [Members that create new text](#members-that-create-new-text)
  - [Additions beyond `System.String`](#additions-beyond-systemstring)
  - [Slices relative to the source](#slices-relative-to-the-source)
  - [.NET 11 members on every target](#net-11-members-on-every-target)
- [Null semantics](#null-semantics)
- [Equality, hashing and dictionaries](#equality-hashing-and-dictionaries)
  - [`StringletDictionary`](#stringletdictionary)
  - [Looking up string-keyed collections](#looking-up-string-keyed-collections)
- [Memory retention and `Detach`](#memory-retention-and-detach)
- [String pooling: `StringletPool`](#string-pooling-stringletpool)
- [Reading lines](#reading-lines)
- [Building strings: `StringletBuilder`](#building-strings-stringletbuilder)
  - [`ValueStringletBuilder`](#valuestringletbuilder)
  - [Which builder?](#which-builder)
- [Changing case: `Casing`](#changing-case-casing)
- [UTF-8 output](#utf-8-output)
- [Regular expressions](#regular-expressions)
- [Interop](#interop)
  - [From `ReadOnlyMemory<char>`](#from-readonlymemorychar)
  - [Parsing numbers and GUIDs](#parsing-numbers-and-guids)
- [Analyzer](#analyzer)
- [Embedding Stringlet in your library](#embedding-stringlet-in-your-library)
- [netstandard2.0 notes](#netstandard20-notes)
- [Benchmarks](#benchmarks)
- [License](#license)

## Quick start

This example parses an HTTP request line. Every piece is a view into the original text, so nothing is copied until
`ToString()` is called:

```csharp
string request = "GET /api/orders/42?expand=items&currency=EUR HTTP/1.1";
Stringlet line = request;  // implicit conversion, no copy

// Split once at the first or last separator: both sides are Stringlet views, not new strings.
line.TrySplitFirst(' ', out var method, out var rest);   // "GET", then the rest of the line
rest.TrySplitLast(' ', out var target, out var version); // "/api/orders/42?expand=items&currency=EUR", "HTTP/1.1"

// Splitting a view still points into `request`.
target.TrySplitFirst('?', out var path, out var query);  // "/api/orders/42", "expand=items&currency=EUR"
path.TrySplitLast('/', out _, out var orderId);          // "42"

// Compare against strings in place (ordinal).
Console.WriteLine(method == "GET");          // True
Console.WriteLine(version == "HTTP/1.1");    // True
Console.WriteLine(path.StartsWith("/api/")); // True

// Converts to ReadOnlySpan<char>, so span APIs take it directly.
Console.WriteLine(int.Parse(orderId) + 1);   // 43

// EnumerateSplit: yields slices one at a time, no array.
foreach (var pair in query.EnumerateSplit('&'))
{
    if (pair.TrySplitFirst('=', out var key, out var value) && key == "currency")
        Console.WriteLine(value); // EUR
}

// The familiar string members work too, and also return views.
Console.WriteLine(line.Substring(0, line.IndexOf(' ')) == method); // True

// Nothing was copied: same string object, "42" starts at index 16.
Console.WriteLine(ReferenceEquals(orderId.OriginalString, request)); // True
Console.WriteLine(orderId.Start);                                    // 16

// ToString() is the only copy, and only of the slice's 2 characters.
string id = orderId.ToString();
```

The `Stringlets` namespace is imported automatically (C# 10+). To turn that off, set
`<StringletImplicitUsing>false</StringletImplicitUsing>` in your project.

## Migrating from `string`

Stringlet mirrors every public member of `System.String` (as of .NET 11, see below), with `Stringlet` wherever
`string` appears, so most code only needs its type names changed:

```csharp
Stringlet line = "  id=42; name=Ishmael  ";
foreach (Stringlet field in line.Trim().Split(';'))
{
    Stringlet[] pair = field.Trim().Split('=');
    if (pair[0] == "name") Console.WriteLine(pair[1].ToUpperInvariant());
}
```

Behavior matches `string` exactly on the same runtime and culture, including culture-sensitive defaults such as
`StartsWith(string)`, `IndexOf(string)`, `CompareTo` and `ToUpper()`. Results are differential-tested against `string`
on .NET Framework 4.8, .NET 8, 10 and 11.

What changes when you switch:

| You wrote | With Stringlet |
|---|---|
| `string s = stringlet;` | Conversion to `string` is explicit, because it may allocate: `(string)s` or `s.ToString()`. |
| `s ?? "default"` | `Stringlet` is a struct; use `s.IsNull ? "default" : s`. |
| `switch (s) { case "a": ... }` | Switch on the span: `switch (s.AsSpan()) { case "a": ... }`. |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Ambiguous between the `object` and `ReadOnlySpan<char>` overloads; write `s.AsSpan()`. The bundled code fix does it for you (see [Analyzer](#analyzer)). |

```csharp
Stringlet command = new Stringlet("> start engine", 2, 5);
switch (command.AsSpan())
{
    case "start": Console.WriteLine("starting"); break;
    case "stop": Console.WriteLine("stopping"); break;
}

Stringlet maybe = default;
Stringlet value = maybe.IsNull ? "fallback" : maybe;
string materialized = (string)value;
```

### Members that create new text

Members that must produce new characters (`Replace`, `ToUpper`, `Insert`, `PadLeft`, `Concat`, `Join`, `Format`...)
return a `Stringlet` over a newly created string, and return the original view unchanged when there is nothing to
do (for example `Replace` with no match), so no-op calls never allocate.

### Additions beyond `System.String`

| Member | Purpose |
|---|---|
| `OriginalString`, `Start`, `IsWholeString` | Inspect the underlying string and where the view sits in it. |
| `IsNull` | `default(Stringlet)` is a distinct null state, like a null `string`. |
| `Slice(start, length)`, ranges `s[1..^1]` | Zero-copy slicing. |
| `AsSpan()`, `AsMemory()` | Hand the characters to span-based APIs. |
| `EnumerateSplit(...)`, `EnumerateLines()` | Allocation-free streaming versions of `Split` and line splitting. |
| `Detach()`, `Detach(threshold)` | Copy a small view out of a large string so the large one can be collected. |
| `TrySplitFirst(sep, out before, out after)`, `TrySplitLast(...)` | Split once at the first or last separator, without index arithmetic. Ordinal by default. |
| `RemovePrefix(p)`, `RemoveSuffix(s)`, `TryRemovePrefix(p, out rest)`, `TryRemoveSuffix(...)` | Remove one prefix or suffix when it is there. Ordinal by default. |
| `Before(sep)`, `After(sep)`, `BeforeLast(sep)`, `AfterLast(sep)` | The text before or after the first or last separator, as one value you can chain. Ordinal by default ([Slices relative to the source](#slices-relative-to-the-source)). |
| `Preceding`, `Following` | The source string's text before and after this view ([Slices relative to the source](#slices-relative-to-the-source)). |
| `a.Through(b)`, `a.Until(b)`, `a.Between(b)`, `TryThrough(...)`, `SharesSourceWith(b)` | The range from one slice to another of the same string ([Slices relative to the source](#slices-relative-to-the-source)). |
| `Stringlet.ReadLines(...)`, `ReadLinesAsync(...)` | Read a file or `TextReader` line by line, as views over shared blocks ([Reading lines](#reading-lines)). |
| `Stringlet.TryCreate(memory, out s)`, `Stringlet.Create(memory)` | Turn a `ReadOnlyMemory<char>` back into a view without copying when it is a region of a string ([Interop](#interop)). |
| `StringletDictionary<TValue>` | A dictionary keyed by Stringlet: slice and span lookups without allocating on every target, the speed and hash-flooding protection of `Dictionary<string, T>`, and optional detaching of added keys ([`StringletDictionary`](#stringletdictionary)). |
| `s.TryParse(out int n)`, `s.ParseInt32()`, … `s.TryParse(out Guid g)`, `s.ParseGuid()` | Parse integers (decimal or hex) and GUIDs with invariant culture, without allocating, on every target including .NET Framework ([Parsing numbers and GUIDs](#parsing-numbers-and-guids)). |

### Slices relative to the source

`Before`, `After`, `BeforeLast` and `AfterLast` return one side of a separator, so they chain where `TrySplitFirst`
needs two `out` variables. They return what `TrySplitFirst` and `TrySplitLast` return as `before` and `after`: when the
separator is missing, `Before` gives the whole view and `After` an empty one. Like `TrySplitFirst`, they accept only
`Ordinal` (the default) and `OrdinalIgnoreCase`.

```csharp
Stringlet a = "The quick Brown fox";
Stringlet b = a.Substring(4);                                           // "quick Brown fox"
Console.WriteLine(b.Before("brown", StringComparison.OrdinalIgnoreCase).Trim()); // quick
Console.WriteLine(b.Before("brown") == b);                              // True (ordinal: no match)
Console.WriteLine(((Stringlet)"archive.tar.gz").AfterLast('.'));       // gz
```

A Stringlet also knows where it sits in its source string, which `Substring` forgets. `Preceding` and `Following`
are the source's text before and after the view, and for two slices of the same string, `a.Through(b)` runs from the
start of `a` to the end of `b`, `a.Until(b)` to the start of `b`, and `a.Between(b)` from the end of `a` to the start
of `b`. None of them copy.

```csharp
Stringlet text = "The quick brown fox jumps";
Stringlet quick = text.Slice(4, 5), fox = text.Slice(16, 3);
Console.WriteLine($"[{quick.Preceding}]");     // [The ]
Console.WriteLine(quick.Following.Length);     // 16
Console.WriteLine(quick.Through(fox));         // quick brown fox
Console.WriteLine(quick.Between(fox).Trim());  // brown
Console.WriteLine(quick.Following.Through(fox).Length); // 10
```

These members depend on where a Stringlet came from, not only on its text, so two equal Stringlets can give different
results:

- **Copies have no surroundings.** `Detach()`, a [`StringletPool`](#string-pooling-stringletpool) and a
  [`StringletDictionary`](#stringletdictionary) that detaches keys make new strings, whose `Preceding` and
  `Following` are empty.
- **The range methods need the same string object.** Slices of different strings, even with equal text, throw
  `ArgumentException`; slices in the wrong order throw `ArgumentOutOfRangeException`. Lines from
  [`ReadLines`](#reading-lines) can come from different block strings, so when you can't be sure, use `TryThrough`,
  `TryUntil` and `TryBetween`, which return `false` instead, or check `SharesSourceWith` first:

```csharp
Stringlet first = "id=42", second = new string("id=42".ToCharArray());
Console.WriteLine(first.SharesSourceWith(second));            // False
Console.WriteLine(first.TryThrough(second, out Stringlet _)); // False
Console.WriteLine(first.Slice(0, 2).TryBetween(first.Slice(3), out Stringlet eq) && eq == "="); // True
```

### .NET 11 members on every target

The `String` members added in .NET 11 are available on all targets where their parameter types exist:
`ToUpperOrdinal()`/`ToLowerOrdinal()` and the `char` + `StringComparison` overloads of `IndexOf`, `LastIndexOf`,
`StartsWith` and `EndsWith` everywhere, and the `Rune` overloads (`Contains`, `IndexOf`, `Split`, `Trim`, `Replace`...) on
net6.0 and later. They behave as on .NET 11, including ordinal casing tables on older runtimes.

## Null semantics

`default(Stringlet)` (or `Stringlet s = null;`) is the null state. `s == null` and `s.IsNull` are true, `(string)s`
returns `null`, and `ToString()` returns `""`. Instance members never throw on it; they behave as on an empty view.

```csharp
Stringlet none = null;
Console.WriteLine(none.IsNull);              // True
Console.WriteLine(none == null);             // True
Console.WriteLine(none.Length);              // 0
Console.WriteLine((string)none is null);     // True
Console.WriteLine(Stringlet.IsNullOrEmpty(none)); // True
```

## Equality, hashing and dictionaries

Equality (`==`, `Equals`) is ordinal on content, so views over different strings with the same characters are equal.
`GetHashCode()` returns exactly `string.GetHashCode()` for the same characters on every runtime, so a Stringlet and
a string with the same text land in the same hash bucket. `StringletComparer` offers the familiar `Ordinal`,
`OrdinalIgnoreCase` and culture comparers.

```csharp
var counts = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase);
foreach (Stringlet word in "the cat and The hat".Split(' ')) counts[word] = counts.GetValueOrDefault(word) + 1;
Console.WriteLine(counts["THE"]); // 2
```

On .NET 10 and later the comparers also support alternate lookup, so you can look up a `Dictionary<Stringlet, T>`
with a `string` or `ReadOnlySpan<char>` key without creating a Stringlet.

`Dictionary<Stringlet, T>` hashes every key with `Stringlet.GetHashCode()`. On .NET Core that is the randomized
string hash, which is slower than the hash `Dictionary<string, T>` uses on long keys. On .NET Framework it is the
framework's non-randomized hash, without the protection `Dictionary<string, T>` has against keys chosen to collide.
For a dictionary you look up by slices, prefer `StringletDictionary<TValue>`.

### `StringletDictionary`

`StringletDictionary<TValue>` is a dictionary keyed by Stringlet, built for looking up slices:

```csharp
var keywords = new StringletDictionary<int>(StringComparison.OrdinalIgnoreCase) { ["select"] = 1, ["from"] = 2 };
Stringlet query = "SELECT name FROM users";
int found = 0;
foreach (Stringlet word in query.EnumerateSplit(' '))
{
    if (keywords.TryGetValue(word, out int id)) found += id;
}
Console.WriteLine(found); // 3
```

- **Results:** the same as a `Dictionary<string, TValue>` with `StringComparer.Ordinal` (the default) or
  `StringComparer.OrdinalIgnoreCase`, the two comparisons it supports. A null-state key throws
  `ArgumentNullException`, as a null string key does.
- **No allocation:** lookups by Stringlet or `ReadOnlySpan<char>`, `ContainsKey`, `Remove`, updating a value and
  `foreach` allocate nothing, on every target.
- **Hashing:** like `Dictionary<string, T>`, it starts with a fast non-randomized hash. If one chain of colliding keys
  grows past 100 entries, a sign that someone chose the keys to collide (hash flooding), it rehashes every key with a
  randomized hash, seeded per process, for the rest of its life. That is the runtime's own randomized string hash on
  .NET Core, and SipHash-1-3 on .NET Framework.
- **Memory:** keys keep their source strings alive. Pass a `retainedThreshold` and each key the dictionary adds is
  stored as `key.Detach(retainedThreshold)`. Lookups and value updates never copy, and `TryGetKey` returns the key as
  stored.
- **Threading:** not thread-safe, like `Dictionary`. As in modern .NET, setting a value or removing a key while
  enumerating is allowed; adding a key is not.

```csharp
string file = new string('x', 1_000_000) + "needle";
var index = new StringletDictionary<int>(0, StringComparison.Ordinal, retainedThreshold: 1_000);
index.Add(new Stringlet(file, 1_000_000, 6), 1);  // stores a copy of "needle", not a view of the 1 MB string
index.TryGetKey("needle", out Stringlet stored);
Console.WriteLine(stored.IsWholeString); // True
```

### Looking up string-keyed collections

When the collection is keyed by `string` (a keyword table, a config object, another library's API), extension methods
in namespace `Stringlets` look it up by a Stringlet directly, without `ToString()`:

```csharp
var keywords = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["select"] = 1, ["from"] = 2 };
Stringlet query = "SELECT name FROM users";

foreach (Stringlet word in query.Split(' '))
{
    if (keywords.TryGetValue(word, out int id)) Console.WriteLine($"{word}: {id}"); // SELECT: 1, FROM: 2
}
```

- **Dictionaries:** `TryGetValue`, `ContainsKey` and both `GetValueOrDefault` overloads, on `Dictionary<string, T>`,
  `ConcurrentDictionary<string, T>`, `FrozenDictionary<string, T>` (net8.0 and later builds) and
  `IReadOnlyDictionary<string, T>`.
- **Sets:** `Contains`, on `HashSet<string>`, `FrozenSet<string>` (net8.0 and later builds) and `IReadOnlySet<string>`
  (net6.0 and later builds). `TryGetValue(item, out string actualValue)` returns the set's own instance, on
  `HashSet<string>` (net6.0 and later builds; netstandard2.0 has no `HashSet<T>.TryGetValue`) and `FrozenSet<string>`
  (net8.0 and later builds). To get one shared string per distinct token, see
  [String pooling](#string-pooling-stringletpool).
- **Results:** always the same as looking up `(string)key` with the collection's own comparer. The null state is
  looked up as a null string, so dictionaries throw `ArgumentNullException` for it.
- **Other collections:** the interface overloads also cover `SortedDictionary`, `ReadOnlyDictionary`, `SortedSet` and
  the immutable collections. A `Dictionary`, `HashSet`, `ConcurrentDictionary` or frozen collection held through the
  interface is looked up as fast as through its own type.

When a lookup allocates:

| Key | .NET 10 and later | Earlier targets (including .NET 9 apps) |
|---|---|---|
| Stringlet covering its whole string | No allocation | No allocation |
| Slice, collection with the default, ordinal or culture comparer | No allocation | Converted with `ToString()` |
| Slice, collection with a custom comparer, or a sorted or immutable collection | Converted with `ToString()` | Converted with `ToString()` |

If you control the collection and need slice lookups without allocation on every target, use
[`StringletDictionary<TValue>`](#stringletdictionary) instead.

Which to use depends on the framework your app runs on, because span lookup into a string-keyed collection
(`GetAlternateLookup`) first appeared in .NET 9, and this package's extension methods use it only in its .NET 10 build
(a .NET 9 app gets the .NET 8 build):

| App runs on | Looking up slices without allocating |
|---|---|
| .NET 10 and later | The extension methods. In a hot loop over one collection, hold `GetAlternateLookup<ReadOnlySpan<char>>()` yourself (fastest). |
| .NET 9 | Hold `dict.GetAlternateLookup<ReadOnlySpan<char>>()` yourself and look up `slice.AsSpan()`; the extension methods convert slices with `ToString()` here. |
| .NET 8 and earlier, .NET Framework, other netstandard2.0 runtimes | `StringletDictionary<TValue>`. A string-keyed collection cannot be searched by a slice on these runtimes, so its lookups need `ToString()`. |

```csharp
var keywords = new Dictionary<string, int> { ["select"] = 1, ["from"] = 2 };
var lookup = keywords.GetAlternateLookup<ReadOnlySpan<char>>(); // .NET 9 and later
Stringlet query = "select name from users";
int found = 0;
foreach (Stringlet word in query.EnumerateSplit(' '))
{
    if (lookup.TryGetValue(word.AsSpan(), out int id)) found += id;
}
Console.WriteLine(found); // 3
```

Time per lookup in a 100-key dictionary on .NET 10, with slice keys of 8 and 32 chars, half of them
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

## Memory retention and `Detach`

A view keeps its whole source string alive. A 10-character `Stringlet` cut from a 50 MB file keeps all 50 MB in
memory for as long as the view lives. When you store small views long-term, detach them:

```csharp
string file = new string('x', 1_000_000) + "needle";
Stringlet needle = new Stringlet(file).Substring(1_000_000);

Stringlet small = needle.Detach();             // copies "needle"; the 1 MB string can now be collected
Stringlet maybe = needle.Detach(100_000);      // copies only if it keeps more than 100k unused characters alive
Console.WriteLine(small.IsWholeString);        // True
```

To store keys in a dictionary, `StringletDictionary<TValue>` can detach them for you as it adds them; see
[`StringletDictionary`](#stringletdictionary).

In the debugger a Stringlet shows how much of its source it uses. For `needle` above that is
`"needle" (6 of 1,000,006 chars from source)`, a quick hint that it may be worth detaching. Numbers use
your current culture's digit grouping.

## String pooling: `StringletPool`

A parser that keeps what it reads, such as CSV headers, JSON property names or log levels stored in records, holds a
new copy of the same text for every `ToString()`. `StringletPool` hands out one shared string per distinct value
instead:

```csharp
var pool = new StringletPool();
Stringlet log = "INFO started; WARN disk low; INFO done";

var levels = new List<string>();
foreach (Stringlet entry in log.Split("; "))
{
    levels.Add(pool.GetOrAdd(entry.Slice(0, 4)));
}

Console.WriteLine(string.Join(",", levels));             // INFO,WARN,INFO
Console.WriteLine(ReferenceEquals(levels[0], levels[2])); // True
Console.WriteLine(pool.Count);                           // 2
```

- **`GetOrAdd`** takes a Stringlet, a `string` or a `ReadOnlySpan<char>`, and returns the pooled string, adding one if
  none is there. **`TryGetValue`** looks up without adding. There are also `Count` and `Clear()`.
- **What gets stored:** a string, or a Stringlet that covers its whole string, is stored as that instance, like
  `string.Intern`. A slice is stored as a new string holding only its characters, so the pool never keeps a large
  source string alive.
- **Comparison:** ordinal by default. `new StringletPool(StringComparison.OrdinalIgnoreCase)` keeps the first spelling
  it saw: `"Content-Type"` then `"content-type"` both return `"Content-Type"`.
- **Empty values** and the null state return `string.Empty` and aren't stored.
- **Allocation:** a lookup that finds its value never allocates, on every target.
- **Limits:** the pool has no size limit and is not thread-safe. Clear or replace a pool fed untrusted input, and lock
  around a pool shared across threads. For a fixed-size, thread-safe pool, use CommunityToolkit's
  [`StringPool`](https://learn.microsoft.com/dotnet/communitytoolkit/high-performance/stringpool) with `s.AsSpan()`.

**Pooling is slower than allocating.** Creating a short string costs about 10 ns, and finding one in a table costs
more. Use a pool when the strings are kept: the heap then holds one copy per distinct value, and the garbage collector
has less to promote and scan. For strings used once and dropped, `ToString()` is faster.

Time per token on .NET 10, for 10,000 slices of 6–24 characters with every value already pooled:

| Method | 50 distinct | 5,000 distinct | Allocated |
|---|---:|---:|---:|
| `token.ToString()` | 9.9 ns | 10.0 ns | 52 B |
| `pool.GetOrAdd(token)` | 24.8 ns | 29.1 ns | 0 |
| `HashSet<string>` with a span alternate lookup (.NET 9 and later only) | 25.0 ns | 26.5 ns | 0 |

## Reading lines

Read a file or a `TextReader` line by line, getting each line as a Stringlet. Text is read in blocks of about 32,000
characters, each block becomes one string, and every line is a view into its block, instead of a new string per line
as with `File.ReadLines`:

```csharp
string path = System.IO.Path.GetTempFileName();
System.IO.File.WriteAllText(path, "INFO started\nERROR disk full\nINFO done\n");

int errors = 0;
foreach (Stringlet line in Stringlet.ReadLines(path))
{
    if (line.StartsWith("ERROR ", StringComparison.Ordinal)) errors++;
}
Console.WriteLine(errors); // 1

var reader = new System.IO.StringReader("a\r\nb\n\nc");
Console.WriteLine(Stringlet.ReadLines(reader).Count()); // 4
System.IO.File.Delete(path);
```

- **Lines are the ones `File.ReadLines` and `TextReader.ReadLine()` give:** they end at CR, LF or CRLF, and a
  terminator at the end of the text doesn't add an empty line. `EnumerateLines()`, which splits text already in memory,
  also ends lines at NEL, LS, PS and FF, and yields a final empty line after a trailing terminator.
- **Overloads:** `ReadLines(path)` and `ReadLines(path, encoding)` open the file when enumeration starts (detecting
  the encoding from a byte order mark, UTF-8 otherwise, as `File.ReadLines` does) and close it when enumeration ends;
  each enumeration reads the file again. `ReadLines(reader)` and `ReadLines(reader, blockSize)` read a reader you own:
  it isn't disposed, and the result can be enumerated once.
- **Async:** `ReadLinesAsync` has the same four overloads with a `CancellationToken`, returning
  `IAsyncEnumerable<Stringlet>`. It is in the net6.0 and later builds only; on netstandard2.0 it would need an extra
  package dependency.
- **Memory retention:** a line you keep holds its whole block alive, about 64 KB. Lines you store for a long time
  should be [detached](#memory-retention-and-detach) or [pooled](#string-pooling-stringletpool). A smaller
  `blockSize` keeps less alive per line, at the cost of more, smaller strings. The default keeps each block off the
  large object heap; only a line longer than the block makes a bigger one.
- **Lines from different blocks:** two lines can be views over different block strings, so combining them with
  [`Through`, `Until` or `Between`](#slices-relative-to-the-source) needs the `Try` forms or a `SharesSourceWith`
  check.

Reading every line of a UTF-8 file and summing the line lengths, on .NET 10; time, then allocated:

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
characters measured the same as the default. Same environment as [Benchmarks](#benchmarks), `LineReadingBenchmarks`
in the benchmark project.

## Building strings: `StringletBuilder`

`StringletBuilder` mirrors `System.Text.StringBuilder`, with `Stringlet` overloads beside the `string` ones. Text of
32 characters or more is *referenced*, not copied: the builder remembers which source and range it came from.
Shorter text, characters and numbers are copied into pooled chunks. `ToString()` allocates the result once and copies
each piece into it, so a builder of long slices does one copy where `StringBuilder` does two.

```csharp
string log = "2026-12-18 10:30:00 [ERROR] Disk full on /var/data, retrying in 5 seconds";
Stringlet message = new Stringlet(log).Substring(28);

var b = new StringletBuilder();
b.Append("error: ").Append(message).Append(" - ").Append(3).Append(" attempts");
b.Append($" at {new Stringlet(log, 11, 8)}");
Console.WriteLine(b.ToString()); // error: Disk full on /var/data, retrying in 5 seconds - 3 attempts at 10:30:00

b.Replace("Disk", "Volume").Insert(0, "[1] ");
Console.WriteLine(b.Length); // 83
```

Everything `StringBuilder` has is there: `Append` for every type, `AppendLine`, `AppendFormat`, `AppendJoin`,
interpolated appends, `Insert`, `Remove`, `Replace`, the indexer, `Length`, `Capacity`, `CopyTo`, `GetChunks`,
`Equals`, and the .NET 11 rune members and `MoveChunks` on every target. Results, exceptions and parameter names
match `StringBuilder`'s (a model-based test checks this against random edit sequences). On top of that:

- `ToStringlet()` and `ToStringlet(start, length)`. A builder holding a single piece returns a view of the original
  source and allocates nothing.
- `Clear()` keeps the pooled buffers, so a builder you reuse settles at zero allocations apart from `ToString`.
  `Dispose()` hands them back to the pool, and the builder still works after it.
- Edits never touch a referenced source: writing into a referenced range copies that part first.

Not mirrored: `Append(char*, int)`, which would need unsafe code (and make embedding consumers enable it). Pass a span
instead.

**Memory retention.** Like a `Stringlet`, a referenced piece keeps its whole source string alive until the builder
is cleared or disposed, or the piece is removed. `ToString()` gives you an independent string. Memory from
`GetChunks()` is valid only until the builder is next modified.

### `ValueStringletBuilder`

A `ref struct` for hot paths. It builds in a buffer you give it, usually `stackalloc`, and moves to pooled arrays if it
outgrows that. It copies everything it's given. A build that fits the buffer allocates only the result string.

```csharp
Stringlet name = new Stringlet("id=customer-42;").Slice(3, 11);

var v = new ValueStringletBuilder(stackalloc char[128]);
try
{
    v.Append(name);
    v.Append(':');
    v.Append(1234.5);
    v.Append($" [{name.Length} chars]");
    Console.WriteLine(v.ToString()); // customer-42:1234.5 [11 chars]
}
finally
{
    v.Dispose();
}
```

It has the same append, insert, remove and replace members, plus `AsSpan()` and `TryCopyTo`. They return `void`
rather than the builder, because chaining on a copy of a struct would lose writes. Don't declare it with `using`: that
makes the variable read-only. Pass it to helpers by `ref`.

### Which builder?

- **`StringletBuilder`** when you assemble text from slices of larger strings (parsing, templating, rewriting files),
  when the result is long, or when you reuse one builder for many results.
- **`ValueStringletBuilder`** for short results built in one method, such as formatting a key or a log line, where
  even one builder object is too many.
- **`StringBuilder`** is still fine when most of what you append is short text or numbers. For that mix the builders
  perform about the same.

**Benchmarks** (append every piece, then `ToString`; "reused" clears and refills one builder; time, then allocated)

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
still open for writing. That's the gap in the "10,000 words" row once `StringBuilder` is reused. Same environment as
[Benchmarks](#benchmarks), `BuilderBenchmarks` and `BuilderFormattingBenchmarks` in the benchmark project.

## Changing case: `Casing`

`ToUpperInvariant()` and friends return a `Stringlet`. When you want a `string` or want the text in a builder, pass a
`Casing` where the text is copied instead, and the conversion happens in that same copy:

```csharp
Stringlet line = new Stringlet("  Content-Type: text/html  ").Trim();
Stringlet name = line.Substring(0, 12);
Console.WriteLine(name.ToString(Casing.LowerInvariant)); // content-type

Span<char> buffer = stackalloc char[32];
name.CopyTo(buffer, Casing.UpperAscii);
Console.WriteLine(buffer.Slice(0, name.Length).ToString()); // CONTENT-TYPE

var b = new StringletBuilder();
b.Append(name, Casing.LowerInvariant).Append(": ").Append(line.Substring(14), Casing.UpperInvariant);
Console.WriteLine(b.ToString()); // content-type: TEXT/HTML
```

- `ToString(Casing)` allocates the result once. It returns the original string, allocating nothing, when the view
  covers the whole string and is already in that case.
- `CopyTo(Span<char>, Casing)` and `TryCopyTo(Span<char>, Casing)` convert into your buffer and allocate nothing.
- Both builders have `Append(value, Casing)` and `Insert(index, value, Casing)` for `string` and `Stringlet`. The
  text is converted as it is copied in, so no intermediate string is made.

| Value | Converts like |
|---|---|
| `Unchanged` | no conversion (the default) |
| `Upper`, `Lower` | `ToUpper()`/`ToLower()` with the current culture, read at the call |
| `UpperInvariant`, `LowerInvariant` | `ToUpperInvariant()`/`ToLowerInvariant()` |
| `UpperAscii`, `LowerAscii` | ASCII letters only; every other character is copied as is |

`Upper` and `Lower` follow the current culture (in Turkish, `"i"` uppercases to `"İ"`); use the invariant or ASCII
values for identifiers, keys and protocol text. A builder copies text appended with a casing other than `Unchanged`
rather than referencing it, since its characters differ from the source's.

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

Same environment as [Benchmarks](#benchmarks), `CasingBenchmarks` and `BuilderCasingBenchmarks` in the benchmark
project.

## UTF-8 output

Turn a Stringlet, or a builder's text, into UTF-8 bytes without making a string first:

```csharp
Stringlet word = new Stringlet("un café noir", 3, 4);
int count = word.GetUtf8ByteCount();                // 5
byte[] bytes = word.ToUtf8Bytes();                  // 63 61 66 C3 A9

Span<byte> buffer = stackalloc byte[64];
if (word.TryEncodeToUtf8(buffer, out int written)) { /* buffer[..written] */ }

System.Text.Unicode.Utf8.TryWrite(buffer, $"[{word}]", out written); // .NET 8+: encoded straight into the bytes
```

- `GetUtf8ByteCount()`, `TryEncodeToUtf8(Span<byte>, out int)`, `EncodeToUtf8(Span<byte>)` and `ToUtf8Bytes()` are
  on `Stringlet`, `StringletBuilder` and `ValueStringletBuilder`, on every target.
- The bytes are always the ones `Encoding.UTF8` produces. An unpaired surrogate (half of an emoji, say, left by a
  slice) becomes U+FFFD, `EF BF BD`. A builder encodes its text as a whole, so a surrogate pair split across two
  appends still encodes as one character.
- `TryEncodeToUtf8` leaves the buffer untouched when it is too short; `EncodeToUtf8` throws `ArgumentException`.
- `ToUtf8Bytes()` allocates only the result, sized exactly. The other members allocate nothing, and a
  `StringletBuilder` never builds its string to encode it.
- On .NET 8 and later, Stringlet implements `IUtf8SpanFormattable`, so `Utf8.TryWrite` and other UTF-8 formatters
  take it directly. As with `ISpanFormattable`, a format string is ignored.

On net6.0 and later, `Encoding.UTF8.GetBytes(s.AsSpan(), buffer)` already works; these members add the same on
netstandard2.0 (where `Encoding` has no span overloads), builders, `Utf8.TryWrite`, and exactly sized arrays.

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
`TryEncodeToUtf8` matches it without allocating. Same environment as [Benchmarks](#benchmarks), `Utf8Benchmarks` and
`BuilderUtf8Benchmarks` in the benchmark project.

## Regular expressions

Find matches or split by a regex, getting each result as a view over the same source string:

```csharp
var word = new Regex(@"\w+");
var comma = new Regex(@"\s*,\s*");
Stringlet line = new Stringlet("tags: red , green,blue;", 6, 16);

foreach (Stringlet tag in line.EnumerateSplit(comma)) Console.WriteLine(tag); // red, then green, then blue
Console.WriteLine(line.EnumerateMatches(word).Count()); // 3
Console.WriteLine(word.IsMatch(line));                  // True
Console.WriteLine(word.Count(line));                    // 3
```

- `EnumerateMatches(regex)` yields the matches in the order `Regex.Matches` gives them. `EnumerateSplit(regex[, count])`
  and `Split(regex[, count])` yield the text between matches, the same pieces as .NET 9's `Regex.EnumerateSplits`.
  Unlike `Regex.Split`, they don't insert captured groups.
- The view is the whole input: `^`, `\A`, `\b` and lookbehinds see nothing outside it, exactly as if you had called
  `ToString()` first. Every `RegexOptions` value works, including `RightToLeft`. A null-state view is searched as empty.
- Both return structs implementing `IEnumerable<Stringlet>`, like `EnumerateSplit` with separators. `foreach` doesn't
  allocate, and LINQ, fields and async methods work too.
- `regex.IsMatch(s)` and `regex.Count(s)` work on every target. On net8.0 and later they bind to the runtime's span
  overloads.
- On net8.0 and later nothing is allocated per match. On netstandard2.0 and net6.0 the runtime has no span regex API,
  so each match allocates a `Match`, but the text is still never copied.
- There are no overloads taking a pattern string. `Regex` caches parsed patterns only for its own static methods, so
  keep a `Regex` in a `static readonly` field, or use `[GeneratedRegex]`.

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
yield views you can keep. Same environment as [Benchmarks](#benchmarks), `RegexBenchmarks` in the benchmark project.

## Interop

Stringlet converts implicitly to `ReadOnlySpan<char>`, and implements `IFormattable` (and `ISpanFormattable` on
net6.0+, `IUtf8SpanFormattable` on net8.0+; see [UTF-8 output](#utf-8-output)), so interpolation like `$"{s}"` writes
the characters without creating a string. A `System.Text.Json` converter is included on net6.0+ (a null Stringlet
serializes as `null`).

| BCL call (net6.0+) | Works as |
|---|---|
| `int.Parse(s)`, `double.Parse(s)`, `Guid.Parse(s)`, `Path.GetFileName(s)`, other span-only APIs | Directly, through the span overload |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Compile error (ambiguous); use `s.AsSpan()` |
| `sb.Append($"{s}")`, `$"..."` anywhere | Directly, without allocating for the hole |

On .NET Framework these BCL methods have no span overloads. For parsing, use Stringlet's own
[`TryParse` and `Parse*` members](#parsing-numbers-and-guids), which work on every target; for the rest, pass
`s.ToString()`.

```csharp
Stringlet number = new Stringlet("id:1234", 3, 4);
int id = int.Parse(number, CultureInfo.InvariantCulture);
var sb = new StringBuilder();
sb.Append(number.AsSpan());
sb.Append($" ({number})");
```

The compiler rejects the ambiguous form rather than silently picking the `object` overload, which would copy the
characters through `ToString()`:

```cs
sb.Append(number); // error CS0121: ambiguous between Append(object) and Append(ReadOnlySpan<char>)
```

### From `ReadOnlyMemory<char>`

When a `ReadOnlyMemory<char>` is a region of a string (from `string.AsMemory()`, `Stringlet.AsMemory()` and many
parsers), `Stringlet.TryCreate` gives a view over that same region without copying. It also succeeds for empty memory,
and returns false for other memory, such as memory over a `char[]`. `Stringlet.Create` always works: it is zero-copy
when `TryCreate` is, and copies the characters into a new string otherwise. Memory has no null state, so a null
Stringlet comes back as empty.

```csharp
string line = "GET /index.html HTTP/1.1";
ReadOnlyMemory<char> path = line.AsMemory(4, 11);
Stringlet.TryCreate(path, out Stringlet view);
Console.WriteLine(view); // /index.html
Console.WriteLine(view.Start); // 4 (same string, no copy)
Console.WriteLine(Stringlet.TryCreate(new[] { 'a', 'b' }.AsMemory(), out _)); // False
Console.WriteLine(Stringlet.Create(new[] { 'a', 'b' }.AsMemory())); // ab (copied)
```

A `Microsoft.Extensions.Primitives.StringSegment` converts without a package dependency:
`seg.HasValue ? new Stringlet(seg.Buffer, seg.Offset, seg.Length) : default`. A default segment has a null `Buffer`,
which the constructor rejects; the check maps it to the null state instead.

### Parsing numbers and GUIDs

`int.Parse(s)` works on net6.0 and later, but netstandard2.0 and .NET Framework have no span overloads, so code that
targets them has to write `int.Parse(s.ToString())`. Stringlet's own members parse the view in place, with the same
call on every target:

```csharp
Stringlet line = "id=42;mask=FF;key=c9a646d3-9c61-4cb7-bfcd-ee2522c8f633";
line.TrySplitFirst(';', out Stringlet id, out Stringlet rest);
Console.WriteLine(id.RemovePrefix("id=").TryParse(out int n)); // True
Console.WriteLine(n); // 42
rest.TrySplitFirst(';', out Stringlet mask, out Stringlet key);
Console.WriteLine(mask.RemovePrefix("mask=").ParseByte(NumberStyles.HexNumber)); // 255
Console.WriteLine(key.RemovePrefix("key=").ParseGuid()); // c9a646d3-9c61-4cb7-bfcd-ee2522c8f633
```

- `TryParse(out T)` and `Parse<Type>()` (`ParseByte`, `ParseSByte`, `ParseInt16`, `ParseUInt16`, `ParseInt32`,
  `ParseUInt32`, `ParseInt64`, `ParseUInt64`, `ParseGuid`) for the eight integer types and `Guid`.
- Invariant culture. The integer members take `NumberStyles.Integer` (the default: optional surrounding white space and
  a leading `+` or `-`) or `NumberStyles.HexNumber` (hex digits without sign or `0x`, read as two's complement, so
  `"FF"` as `sbyte` is -1); any other style throws `ArgumentException`. `Guid` takes what `Guid.Parse` takes.
- Results and exception types are the BCL's, edge cases included. On net6.0+ the members call the BCL; on
  netstandard2.0 a port of the runtime's parsing gives modern .NET's results (see [netstandard2.0
  notes](#netstandard20-notes)).
- No allocation, successful or not (a failing `Parse*` allocates only its exception).
- The `TryParse` overloads differ only by the result type, so write it: `out int n`, not `out var n`.
- Floating point, `decimal`, cultures and other `NumberStyles` flags are not covered: use the BCL (with `s.ToString()`
  on .NET Framework).

Parsing a slice on .NET 10 (same environment as [Benchmarks](#benchmarks), `ParsingBenchmarks` in the benchmark
project). "Portable" is the parser the netstandard2.0 build uses, measured here on .NET 10; .NET 10's own `Guid` parser
is vectorized, so there the portable one is slower than `ToString()` plus parsing, but it still allocates nothing.

| Input | `int.Parse(s.ToString())` | BCL span overload | `s.TryParse(...)` | Portable (netstandard2.0) |
|---|---|---|---|---|
| `int`, 2 digits | 17.2 ns, 32 B | 7.6 ns | 8.2 ns | 5.4 ns |
| `int`, 11 characters | 24.8 ns, 48 B | 15.8 ns | 15.6 ns | 15.0 ns |
| `ulong`, 16 hex digits | 30.1 ns, 56 B | 16.6 ns | 16.1 ns | 28.0 ns |
| `Guid`, D format | 36.1 ns, 96 B | 23.7 ns | 25.9 ns | 40.9 ns |

## Analyzer

The package includes Roslyn analyzers and code fixes:

- **Code fix for CS0121:** on an ambiguous call like the one above, the light bulb offers
  *Pass the Stringlet as a span (.AsSpan())*.
- **`STRINGLET001` (warning):** a Stringlet is boxed into an `object` parameter even though the method has a
  `ReadOnlySpan<char>` overload at that position (for example when the span overload has extra optional parameters).
  The same fix applies.
- **`STRINGLET002` (suggestion):** `s.ToString()` or `(string)s` copies the text only to pass it somewhere that takes
  the Stringlet or its span. It is reported for an argument when the call still compiles with `s` or `s.AsSpan()` in
  its place and then binds to a `Stringlet` or `ReadOnlySpan<char>` parameter. It is also reported for an interpolation
  hole when the string is built by a handler that formats a Stringlet directly. That covers every target for the
  builders' `Append($"...")`, and .NET 6 and later for a plain `$"..."` string. The fix removes the copy:

  ```cs
  sb.Append(s.ToString());              // fix: sb.Append(s.AsSpan());
  int id = int.Parse(s.ToString());     // fix: int.Parse(s);
  map.TryGetValue((string)s, out v);    // fix: map.TryGetValue(s, out v);
  string line = $"id={s.ToString()}";   // fix: $"id={s}"
  ```

  The fix assumes the `string` overload and the span or Stringlet overload do the same thing, which holds for .NET's
  own APIs. One edge case differs: `(string)s` on a Stringlet with no string behind it gives `null`, while the fixed
  call receives an empty span or that same empty Stringlet.
- **`STRINGLET003` (suggestion):** a format specifier on a Stringlet hole, such as `$"{s:U}"`, is ignored. A Stringlet
  always formats as its characters, just as `string` does. The fix removes the specifier and keeps any alignment
  (`$"{s,-10:x}"` becomes `$"{s,-10}"`). To change the text, call a method such as `ToUpperInvariant()`.

`STRINGLET002` and `STRINGLET003` are Info severity, so they show as suggestions in the IDE and never fail a build. To
turn one off, add a line like this to `.editorconfig`:

```ini
dotnet_diagnostic.STRINGLET002.severity = none
```

To apply every fix across a project or solution from the command line, run `dotnet format`. `--severity info` is needed
because it otherwise only fixes warnings and errors. Add `--verify-no-changes` in CI to fail when anything is left to fix:

```
dotnet format analyzers MySolution.sln --diagnostics STRINGLET001 STRINGLET002 STRINGLET003 --severity info
```

The CS0121 fix is not applied this way, since `dotnet format` does not fix compiler errors.

## Embedding Stringlet in your library

If you publish a library, you may want Stringlet's zero-copy slicing inside it without your users getting an extra
package dependency or seeing `Stringlet` in your API. The **Stringlets.Embedded** package does that: it compiles the
Stringlet source into *your* assembly as `internal` types, at build time.

### Step by step

Using a small CSV library, `MyCsv`, as the example:

1. **Add the package.** `dotnet add package Stringlets.Embedded` writes the reference below. Keep `PrivateAssets="all"`
   if you type it by hand: without it, packages built from your project would depend on Stringlets.Embedded (the build
   warns with STRINGLET104).

   ```xml
   <PackageReference Include="Stringlets.Embedded" Version="x.y.z" PrivateAssets="all" />
   ```

2. **On netstandard2.0 or .NET Framework, reference `System.Memory` yourself** (and `System.ValueTuple` on .NET
   Framework 4.6.x). The embedded code needs spans from it, and because *you* reference it, your package lists it as a
   dependency so your users get it too. Stringlets.Embedded deliberately doesn't pull it in for you, because a hidden
   reference would leave your users without it at run time.
3. **Use C# 13 or later.** netstandard2.0 and .NET Framework projects default to C# 7.3; set `<LangVersion>13</LangVersion>`
   (or `latest`). Any .NET 8 SDK or Visual Studio 17.8 or later can compile it, whatever you target.
4. **Choose the namespace (recommended).** By default the types go into your project's root namespace, which already
   avoids clashes. Setting it explicitly is better, to a namespace your library owns that says what it is, such as
   `MyCsv.Internal`:
   - it can't collide with a `Stringlet` type of your own, or with another library that also embeds Stringlet and shares
     internals with yours (`InternalsVisibleTo`);
   - it keeps the embedded copy visibly apart from the public `Stringlets` package if one of your projects uses that too;
   - it makes the origin of the type obvious to anyone reading your code, and stays put if you rename your root namespace.

   The namespace is imported for you with a global using, so your code just writes `Stringlet`.
5. **Use it internally,** and keep `string`, `ReadOnlySpan<char>` or `ReadOnlyMemory<char>` in your public API.
6. **Pack as usual.** Your package depends only on what you referenced (here `System.Memory`), and its public API
   contains only your own types.

The resulting project file:

<!-- embedded-sample: MyCsv/MyCsv.csproj -->
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <LangVersion>13</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <RootNamespace>MyCsv</RootNamespace>
    <StringletNamespace>MyCsv.Internal</StringletNamespace>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Stringlets.Embedded" Version="x.y.z" PrivateAssets="all" />
    <PackageReference Include="System.Memory" Version="4.6.3" />
  </ItemGroup>

</Project>
```

And the code, which uses `Stringlet` without exposing it:

<!-- embedded-sample: MyCsv/CsvParser.cs -->
```cs
using System.Collections.Generic;

namespace MyCsv;

/// <summary>A tiny CSV parser whose public API only uses string; Stringlet stays an internal detail.</summary>
public static class CsvParser
{
    public static string[] ParseLine(string line)
    {
        var fields = new List<string>();
        foreach (Stringlet field in new Stringlet(line).EnumerateSplit(','))
        {
            fields.Add(field.Trim().ToString());
        }

        return fields.ToArray();
    }
}
```

This exact library is built, packed and used by a test application in the repository's integration tests, which also
check that the application can't see `MyCsv.Internal.Stringlet` and can use the public `Stringlets` package alongside it.

### Settings

| MSBuild property | Default | Meaning |
|---|---|---|
| `StringletNamespace` | the project's `RootNamespace` (else `Stringlets`) | Namespace of the embedded types. |
| `StringletAccessibility` | `internal` | `internal`, or `public` to make the embedded types part of your public API. |
| `StringletEmbedPolyfills` | `true` | `false` skips the attribute polyfills the embedded code needs on older targets, if you supply your own (for example via PolySharp). Polyfills your target or your own code already has are skipped automatically. |
| `StringletImplicitUsing` | `true` | `false` turns off the global using for the embedded namespace. |

### Build messages

| Code | Meaning |
|---|---|
| STRINGLET100 | `StringletAccessibility` isn't `internal` or `public`. |
| STRINGLET101 | `StringletNamespace` isn't a valid namespace. |
| STRINGLET102 | The project's C# version is older than 13. |
| STRINGLET103 | A required package is missing: `System.Memory`, or `System.ValueTuple` on .NET Framework 4.6.x. |
| STRINGLET104 (warning) | The package reference lacks `PrivateAssets="all"`. |

When one of the errors applies, no Stringlet source is added, so you see that one message rather than many.

### Good to know

- The embedded copy behaves exactly like the package: the repository runs the whole test suite against it on
  .NET Framework 4.8, .NET 8 and .NET 10. The analyzer and `.AsSpan()` code fix come along and work under your namespace.
- It adds about 70 KB to your assembly. Trimming removes unused members in apps that trim.
- Use either `Stringlets` or `Stringlets.Embedded` in a given project, not both.
- Supported targets: netstandard2.0 and 2.1, .NET Framework 4.6.2 and later, .NET 6 and later.

### Alternative: merge the compiled DLL

If you'd rather not compile source into your project, reference the `Stringlets` package with `PrivateAssets="all"` and
merge `Stringlets.dll` into your assembly after build with [ILRepack](https://github.com/gluck/il-repack) and its
`/internalize` option, which makes the merged types internal. This is a third-party post-build step: it can't rename the
namespace, and you need to check that debugging symbols and SourceLink still work for your setup.

## netstandard2.0 notes

- Parsing (`TryParse`, `Parse*`) uses a port of modern .NET's integer and `Guid` parsing, so a netstandard2.0 library
  gets the same results on every runtime. On .NET Framework this differs from the framework's own `Guid.TryParse` in
  one case: for an X-format GUID (`{0x…,…}`) whose byte parts contain an invalid character or more than 8 digits,
  .NET Framework throws, while Stringlet returns false. No integer differences were found.

- Ordinal operations never allocate on any target.
- On netstandard2.0, culture-sensitive and `OrdinalIgnoreCase` operations on a partial view, and all string `LastIndexOf`
  overloads, create a temporary string and call the runtime's own `string` method. This keeps results identical to
  the running runtime, .NET Framework included.
- `GetHashCode()` still equals `string.GetHashCode()`. On .NET Core runtimes it binds the runtime's span hash. On .NET
  Framework it uses a port of the framework's default (non-randomized) hash, checked against the runtime at startup,
  and falls back to hashing a temporary string if the check fails (for example with randomized string hashing enabled).

## Benchmarks

The same code with only the type names changed (`string` → `Stringlet`), plus a third column written with Stringlet's
streaming enumerators. The two "identical code" files are kept in sync by a test.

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

<details><summary>Environment</summary>

BenchmarkDotNet 0.15.8, Windows 11, AMD Ryzen 7 2700X, .NET 10.0.16 (x64 RyuJIT). Source:
[`benchmarks/Stringlet.Benchmarks`](benchmarks/Stringlet.Benchmarks).

</details>

Run them yourself:

```
cd benchmarks/Stringlet.Benchmarks
dotnet run -c Release -f net10.0 -- --filter "*"
```

BenchmarkDotNet 0.15.8 does not yet recognize .NET 11; on `-f net11.0` add `--inProcess`.

## License

MIT. The benchmark text *Moby-Dick* (Herman Melville, 1851) is in the public domain.
