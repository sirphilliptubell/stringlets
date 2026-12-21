# string-collection-lookups Specification

## Purpose

Lets callers look up string-keyed dictionaries and string sets with a Stringlet key, getting the same result as a
lookup with the equivalent string, without allocating a string where the runtime allows it.

## Requirements

### Requirement: Stringlet-keyed dictionary lookups
The library SHALL provide `TryGetValue`, `ContainsKey` and both `GetValueOrDefault` overloads taking a `Stringlet` key
on `Dictionary<string, TValue>`, `ConcurrentDictionary<string, TValue>`, `IReadOnlyDictionary<string, TValue>` and,
where it exists, `FrozenDictionary<string, TValue>`.

#### Scenario: Dictionary lookup by slice
- **WHEN** a `Dictionary<string, int>` holds `"cat" → 1` and `TryGetValue` is called with a Stringlet over `"cat"`
  sliced from `"the cat sat"`
- **THEN** it returns true and the value 1

#### Scenario: Missing key
- **WHEN** `GetValueOrDefault(key, 42)` is called with a Stringlet whose text is not a key
- **THEN** it returns 42

### Requirement: Stringlet-keyed set lookups
The library SHALL provide `Contains` taking a `Stringlet` on `HashSet<string>` and, where they exist, `FrozenSet<string>`
and `IReadOnlySet<string>`. It SHALL also provide `TryGetValue` taking a `Stringlet` on `HashSet<string>` in net6.0
and later builds and on `FrozenSet<string>` where it exists, returning the instance the set holds.

#### Scenario: Set lookup by slice
- **WHEN** a `HashSet<string>` holds `"sat"` and `Contains` is called with a Stringlet over `"sat"` sliced from
  `"the cat sat"`
- **THEN** it returns true

#### Scenario: Set instance by slice
- **WHEN** a `HashSet<string>` holds the string instance `s` equal to `"sat"`, and `TryGetValue` is called with a
  Stringlet over `"sat"` sliced from `"the cat sat"`
- **THEN** it returns true and `actualValue` is `s` itself

#### Scenario: Comparer chooses the instance
- **WHEN** a `HashSet<string>` with `StringComparer.OrdinalIgnoreCase` holds `"Sat"` and `TryGetValue` is called with
  a Stringlet over `"SAT"`
- **THEN** it returns true and `actualValue` is the `"Sat"` instance

#### Scenario: Missing item
- **WHEN** `TryGetValue` is called with a Stringlet whose text the set does not hold
- **THEN** it returns false and `actualValue` is null

### Requirement: Results match a string lookup
For every collection and comparer, each method SHALL return the same result as the matching lookup with
`key.ToString()`. This SHALL hold for the default comparer, `StringComparer.Ordinal`, `StringComparer.OrdinalIgnoreCase`,
culture-sensitive comparers, and custom comparers.

#### Scenario: Comparer is honored
- **WHEN** a dictionary uses `StringComparer.OrdinalIgnoreCase` and holds `"Cat"`
- **THEN** a lookup with a Stringlet over `"CAT"` finds it

#### Scenario: Custom comparer
- **WHEN** a dictionary uses a custom `IEqualityComparer<string>` that does not support span lookup
- **THEN** each lookup returns the same result as looking up `key.ToString()`

#### Scenario: Interface-typed collections
- **WHEN** a `SortedDictionary<string, int>`, `ReadOnlyDictionary<string, int>` or `ImmutableDictionary<string, int>`
  is looked up through `IReadOnlyDictionary<string, int>`
- **THEN** the results match looking up `key.ToString()`

### Requirement: Null-state keys behave like a null string
When the key is the null state, each method SHALL behave exactly as the matching lookup with a null string: it SHALL
throw the same exception or return the same result. String-keyed dictionaries reject null keys, so the dictionary
methods throw `ArgumentNullException`; sets that allow null answer as they would for null. Each method SHALL throw
`ArgumentNullException` when the collection is null.

#### Scenario: Null key in a dictionary
- **WHEN** `ContainsKey(default(Stringlet))` is called on a `Dictionary<string, int>`
- **THEN** it throws `ArgumentNullException`

#### Scenario: Null item in a set
- **WHEN** a `HashSet<string>` contains `null` and `Contains(default(Stringlet))` is called on it
- **THEN** it returns true

#### Scenario: Null collection
- **WHEN** `TryGetValue` is called on a null `Dictionary<string, int>` reference
- **THEN** it throws `ArgumentNullException`

#### Scenario: Empty key is not null
- **WHEN** a dictionary holds the key `""` and is looked up with an empty, non-null Stringlet
- **THEN** the key is found

### Requirement: Lookups without allocation
A lookup SHALL NOT allocate when the key is a Stringlet covering its whole string. In .NET 10 and later builds, a
lookup SHALL also NOT allocate when the key is a slice and the collection's comparer supports `ReadOnlySpan<char>`
alternate lookup. This applies whether the collection is used through its own type or through `IReadOnlyDictionary`
or `IReadOnlySet`.

#### Scenario: Slice lookup on .NET 10
- **WHEN** a `Dictionary<string, int>` with the default comparer is looked up with a slice, in a .NET 10 build
- **THEN** no managed memory is allocated

#### Scenario: Through the interface
- **WHEN** a `Dictionary<string, int>` held as `IReadOnlyDictionary<string, int>` is looked up with a slice, in a
  .NET 10 build
- **THEN** no managed memory is allocated

#### Scenario: Whole string on an older target
- **WHEN** a `Dictionary<string, int>` is looked up with a Stringlet that covers its whole string, in a netstandard2.0
  or net8.0 build
- **THEN** no managed memory is allocated

### Requirement: Calls bind to the Stringlet lookup
A call such as `dict.TryGetValue(stringlet, out v)`, `dict.ContainsKey(stringlet)`, `set.Contains(stringlet)` or
`set.TryGetValue(stringlet, out s)` on a supported collection SHALL compile and bind to the Stringlet lookup. It SHALL
NOT bind to an instance method through a conversion, to `Enumerable.Contains`, or to
`CollectionExtensions.GetValueOrDefault`. A call on a type that implements `IReadOnlyDictionary<string, TValue>` or
`IReadOnlySet<string>` SHALL NOT be ambiguous.

#### Scenario: HashSet Contains
- **WHEN** `set.Contains(stringlet)` is compiled with `using System.Linq;` and `using Stringlets;` in scope
- **THEN** it binds to the Stringlet lookup, not to `Enumerable.Contains`

#### Scenario: HashSet TryGetValue
- **WHEN** `set.TryGetValue(stringlet, out string actual)` is compiled on a `HashSet<string>` in a net6.0 or later build
- **THEN** it binds to the Stringlet lookup

#### Scenario: Class with both interfaces
- **WHEN** `ContainsKey(stringlet)` is called on a variable typed as `SortedDictionary<string, int>`
- **THEN** it compiles and binds to the `IReadOnlyDictionary` overload

### Requirement: Lookup benchmarks and documentation
The repository SHALL include benchmarks of Stringlet lookups against `ToString()` lookups and against
`Dictionary<Stringlet, TValue>`. `docs/collections.md` SHALL explain looking up string-keyed collections by Stringlet, including
`TryGetValue` on sets and the targets it exists on, where allocation is avoided, and when to use
`Dictionary<Stringlet, TValue>` instead. `docs/benchmarks.md` SHALL publish the benchmark results.

#### Scenario: Results published
- **WHEN** a reader opens the lookup section of `docs/collections.md`
- **THEN** they find the extension methods, the allocation rules by target, and a link to the table of benchmark
  results in `docs/benchmarks.md`

#### Scenario: Set TryGetValue documented
- **WHEN** a reader opens the lookup section of `docs/collections.md`
- **THEN** they find `TryGetValue` on sets, the targets that have it, and a pointer to the pooling section
