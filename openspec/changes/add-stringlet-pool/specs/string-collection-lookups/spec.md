## MODIFIED Requirements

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
`Dictionary<Stringlet, TValue>`. The README SHALL explain looking up string-keyed collections by Stringlet, including
`TryGetValue` on sets and the targets it exists on, where allocation is avoided, and when to use
`Dictionary<Stringlet, TValue>` instead.

#### Scenario: Results published
- **WHEN** a reader opens the README's dictionary section
- **THEN** they find the extension methods, the allocation rules by target, and a table of benchmark results

#### Scenario: Set TryGetValue documented
- **WHEN** a reader opens the README's dictionary section
- **THEN** they find `TryGetValue` on sets, the targets that have it, and a pointer to the pooling section
