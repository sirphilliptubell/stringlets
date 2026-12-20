# Proposal

## Why

Parsers that keep what they read, such as CSV headers, JSON keys or log levels stored in records, end up holding
thousands of copies of the same few strings, because each `s.ToString()` makes a new one. A pool that returns one shared
string per distinct value keeps one copy instead. The library has no such pool today, and the alternatives fall short:
- **.NET 9+ `HashSet<string>` alternate lookup** works, but doesn't exist on netstandard2.0, net6 or net8.
- **CommunityToolkit's `StringPool`** is a separate dependency. In our measurements it was 4.5× slower than
  `ToString()` with 50 distinct values, and 18× slower with 5,000 distinct values, which its fixed size can't hold.

Separately, the string-set lookups offer `Contains` but not `TryGetValue`, so a caller can't get the set's own instance
for a slice.

## What Changes

- **New `StringletPool` class.** `pool.GetOrAdd(value)` returns the pool's string with those characters, adding one if
  none is there.
  - Overloads take a `Stringlet`, a `string` and a `ReadOnlySpan<char>`. `TryGetValue(Stringlet, out string)` looks
    up without adding. There are also `Count` and `Clear()`.
  - Works on every target. A hit never allocates.
  - When a Stringlet covers its whole string, that string itself is stored rather than copied.
  - Compares ordinally by default, or with `StringComparison.OrdinalIgnoreCase`, in which case it keeps the first
    spelling it saw.
  - Has no size limit and is not thread-safe, like `HashSet<string>` and `System.Xml.NameTable`.
  - Pooling is slower than allocating, about 2.4× in our measurements. It pays off in memory and GC work when the
    strings are kept, and the README says so.
- **New `TryGetValue(this HashSet<string>, Stringlet, out string actualValue)`** on net6+, and
  **`TryGetValue(this FrozenSet<string>, Stringlet, out string actualValue)`** on net8+.
  - They mirror the sets' own `TryGetValue` and follow the same rules as the existing `Contains` extensions, including
    allocation, comparers and the null state.
  - netstandard2.0 doesn't have `HashSet<T>.TryGetValue`, so there is no overload there.
  - `IReadOnlySet<string>` has no `TryGetValue` to mirror, so it gets no overload.

Out of scope:
- A size-limited or thread-safe pool; the README points to CommunityToolkit's `StringPool` for that.
- Culture-sensitive pooling.
- Pooling UTF-8 bytes.
- Analyzers.

## Capabilities

### New Capabilities
- `string-pooling`: returning one shared string per distinct character sequence for Stringlets, strings and spans,
  with ordinal or ordinal-ignore-case comparison.

### Modified Capabilities
- `string-collection-lookups`: string sets gain a `TryGetValue` taking a `Stringlet` (HashSet on net6+, FrozenSet on
  net8+). The set-lookup, binding and documentation requirements are updated to cover it.

## Impact

- **New code:** `src/Stringlet/StringletPool.cs`, and two methods in `src/Stringlet/StringletCollectionExtensions.cs`.
- **Public API:** new entries in each target's `PublicAPI.Unshipped.txt`, and a new public type in the
  `Stringlets.Embedded` generator's expected-type list.
- **Tests:** new pool tests, including property tests against a `HashSet<string>` and allocation tests. New lookup tests
  sit next to the existing `Contains` tests.
- **Benchmarks:** the pool against `ToString()` and against `HashSet<string>` alternate lookup.
- **README:** a "String pooling" section, and `TryGetValue` added to the collection-lookup section.
- **No new dependencies.** Not breaking.
