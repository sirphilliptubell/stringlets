# Equality, dictionaries and pooling

Using Stringlets as keys, looking up string-keyed collections by a slice, and sharing one string per distinct value.
Back to the [README](../README.md).

## Equality and hashing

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

## `StringletDictionary`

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

## Looking up string-keyed collections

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

On .NET 10 the extension methods are as fast as or faster than looking up `slice.ToString()` and allocate nothing, and
`StringletDictionary<TValue>` is the fastest option measured. See [Benchmarks](benchmarks.md#dictionary-lookups) for the numbers.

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

A lookup that finds its value takes about 25–29 ns and allocates nothing. See [Benchmarks](benchmarks.md#string-pooling) for the numbers.
