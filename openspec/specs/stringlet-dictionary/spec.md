# stringlet-dictionary Specification

## Purpose

Gives code a dictionary keyed by Stringlet that looks up slices without allocating on every target, is as fast as a
string-keyed dictionary, and resists hash flooding the way `Dictionary<string, T>` does.

## Requirements

### Requirement: Stringlet-keyed dictionary
The library SHALL provide `StringletDictionary<TValue>`, a dictionary keyed by Stringlet that implements `IDictionary<Stringlet, TValue>` and `IReadOnlyDictionary<Stringlet, TValue>` and offers the indexer, `Add`, `TryAdd`, `TryGetValue`, `ContainsKey`, `ContainsValue`, `Remove` (with and without the removed value), `Clear`, `Count`, `Keys`, `Values`, `EnsureCapacity`, `TrimExcess` and a non-allocating struct enumerator, on every target.

#### Scenario: Add and look up a slice
- **WHEN** `"select"` is added with value 1 and the slice `"select"` of `"select name"` is looked up with `TryGetValue`
- **THEN** it returns true with value 1

#### Scenario: Adding a duplicate
- **WHEN** `Add` is called with a key the dictionary already holds
- **THEN** it throws `ArgumentException`, and `TryAdd` returns false and leaves the value unchanged

#### Scenario: Missing key through the indexer
- **WHEN** the indexer is read with a key the dictionary does not hold
- **THEN** it throws `KeyNotFoundException`

#### Scenario: Modified during enumeration
- **WHEN** a key is added while the dictionary is being enumerated
- **THEN** the next `MoveNext` throws `InvalidOperationException`

### Requirement: Same results as a string dictionary
For every sequence of operations, `StringletDictionary<TValue>` SHALL give the same results, exceptions, counts and set of entries as a `Dictionary<string, TValue>` with the matching comparer (`StringComparer.Ordinal` or `StringComparer.OrdinalIgnoreCase`) given each key as a string, on the same runtime.

#### Scenario: Random operation sequences
- **WHEN** a random sequence of adds, sets, lookups and removals with slice keys is applied to both dictionaries
- **THEN** every call returns the same result and both end with the same entries

### Requirement: Comparison
The dictionary SHALL compare keys ordinally by default, and with OrdinalIgnoreCase when constructed with `StringComparison.OrdinalIgnoreCase`. Any other `StringComparison` value SHALL throw `ArgumentException`.

#### Scenario: Ignore case
- **WHEN** a dictionary built with `StringComparison.OrdinalIgnoreCase` holds `"Select"` and is looked up with `"SELECT"`
- **THEN** the lookup finds it

#### Scenario: Unsupported comparison
- **WHEN** the dictionary is constructed with `StringComparison.InvariantCulture`
- **THEN** it throws `ArgumentException`

### Requirement: Null-state and empty keys
A null-state key SHALL throw `ArgumentNullException` from every member that takes a key, as a null string does in `Dictionary<string, TValue>`. The empty Stringlet and an empty span SHALL be ordinary keys.

#### Scenario: Null-state key
- **WHEN** `default(Stringlet)` is passed to `Add` or `TryGetValue`
- **THEN** it throws `ArgumentNullException`

#### Scenario: Empty key
- **WHEN** the empty Stringlet is added and an empty span is looked up
- **THEN** the lookup finds it

### Requirement: Resistance to hash flooding
The dictionary SHALL use a fast non-randomized hash until a single chain grows past the collision threshold that `Dictionary<string, T>` uses, and SHALL then rehash all keys, for the rest of its life, with a randomized hash whose seed is chosen at random per process, on every target, .NET Framework included. Results SHALL NOT change when it switches.

#### Scenario: Many keys with one hash
- **WHEN** more keys than the collision threshold that share one non-randomized hash code are added
- **THEN** the dictionary switches to the randomized hash and every key can still be found and removed

#### Scenario: Randomized hash is keyed per process
- **WHEN** the dictionary has switched to the randomized hash
- **THEN** its hash codes depend on a key drawn once per process from a cryptographically secure random source (on
  net6.0 and later, the runtime's own randomized string hash), so they cannot be predicted from the key text

### Requirement: Detaching added keys
The dictionary SHALL accept an optional `retainedThreshold` when constructed. When given, each key it adds SHALL be stored as `key.Detach(retainedThreshold)`. Lookups SHALL NOT copy keys, and setting the value of a key that is already present SHALL keep the stored key. A negative `retainedThreshold` SHALL throw `ArgumentOutOfRangeException`. Without it, keys SHALL be stored as given.

#### Scenario: Small slice of a large string
- **WHEN** a dictionary built with `retainedThreshold` 1000 adds a 10-character slice of a 1 MB string
- **THEN** the stored key no longer references the 1 MB string

#### Scenario: Existing key
- **WHEN** a slice is used to set the value of a key that is already present
- **THEN** no copy is made and the stored key is unchanged

#### Scenario: Off by default
- **WHEN** a dictionary built without `retainedThreshold` adds a slice
- **THEN** the stored key is that same view of its source string

### Requirement: Span lookups and stored keys
The dictionary SHALL offer `TryGetValue(ReadOnlySpan<char>, out TValue)` and `ContainsKey(ReadOnlySpan<char>)`, with the same results as looking up a Stringlet with the same characters, and `TryGetKey(Stringlet, out Stringlet)`, which returns the key as stored in the dictionary.

#### Scenario: Span lookup
- **WHEN** the dictionary holds `"from"` and is looked up with a span of `"from"`
- **THEN** the lookup finds it

#### Scenario: Stored key
- **WHEN** a dictionary built with a `retainedThreshold` adds a slice and `TryGetKey` is called with an equal slice
- **THEN** it returns true and the detached key

### Requirement: No allocation
Lookups, `ContainsKey`, `Remove`, setting the value of an existing key, and enumeration SHALL NOT allocate, on every target. Adding a key SHALL allocate only to grow the table or to detach the key.

#### Scenario: Lookup a slice
- **WHEN** `TryGetValue` is called with a slice, hit or miss
- **THEN** no managed memory is allocated

### Requirement: Dictionary benchmarks and documentation
The repository SHALL benchmark `StringletDictionary<TValue>` lookups with 8- and 32-character slice keys, ordinal and ignoring case, against `Dictionary<string, T>` with `ToString()`, a held `GetAlternateLookup`, and `Dictionary<Stringlet, T>`. `docs/collections.md` SHALL document the type, the detaching option, the flooding protection, and when to choose it over the other options. `docs/benchmarks.md` SHALL publish the benchmark results.

#### Scenario: Documentation guidance
- **WHEN** a reader looks for a way to look up slices without allocating
- **THEN** the lookup-choice table in `docs/collections.md` lists `StringletDictionary<TValue>`, and the lookup table in `docs/benchmarks.md` has its benchmark numbers
