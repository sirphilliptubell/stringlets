# Proposal

## Why

Code that slices text with Stringlet usually looks the slices up next, often in a `Dictionary<string, T>` or
`HashSet<string>` that it doesn't own, such as a keyword table, a config object or another library's API. Today that
means `dict[slice.ToString()]`, which allocates a string per lookup just to throw it away. A `Dictionary<Stringlet, T>`
avoids this, but only when the caller controls the collection's type.

On .NET 10 and later, `GetAlternateLookup<ReadOnlySpan<char>>()` can already do the lookup without allocating, but it
is long to write and easy to miss. Below .NET 10 (which includes .NET 9 apps, since they get the net8.0 build) there
is no allocation-free path at all.

## What Changes

- New extension methods, in namespace `Stringlets`, that take a `Stringlet` key:
  - `TryGetValue`, `ContainsKey` and both `GetValueOrDefault` overloads on `Dictionary<string, TValue>`,
    `ConcurrentDictionary<string, TValue>`, `FrozenDictionary<string, TValue>` (net8.0 and later builds) and
    `IReadOnlyDictionary<string, TValue>`.
  - `Contains` on `HashSet<string>`, `FrozenSet<string>` (net8.0 and later builds) and `IReadOnlySet<string>`
    (net6.0 and later builds).
- Results always equal looking up `key.ToString()` with the collection's own comparer. Lookups don't allocate when:
  - The build is .NET 10 or later and the collection's comparer supports span lookup (the default, ordinal and
    culture comparers do).
  - The Stringlet covers its whole string, on any target.
- In every other case, the methods fall back to `ToString()`, so the result is still correct.
- The `IReadOnlyDictionary` and `IReadOnlySet` overloads check the runtime type, so a `Dictionary`, `HashSet`,
  `ConcurrentDictionary` or frozen collection held through the interface still gets the allocation-free path.
- These overloads also cover `ImmutableDictionary`, `SortedDictionary`, `ReadOnlyDictionary` and `SortedSet`, through
  the fallback.
- New benchmarks, and a README section on looking up string-keyed collections.

## Capabilities

### New Capabilities
- `string-collection-lookups`: looking up string-keyed dictionaries and string sets by a Stringlet key, with results
  identical to a string lookup and no allocation where the runtime allows it.

### Modified Capabilities
<!-- none -->

## Impact

- **New public API:** one static extension class, and the PublicAPI.Unshipped.txt files for each target framework.
- **Dependencies:** none added. Frozen collections are only used in net8.0 and later builds, where they are part of
  the framework. `System.Collections.Immutable` is not referenced; immutable collections are reached through
  `IReadOnlyDictionary` and `IReadOnlySet`.
- **Generator:** the `Stringlets.Embedded` source generator test that lists public types gains the new class.
- **Docs:** README and benchmarks.
