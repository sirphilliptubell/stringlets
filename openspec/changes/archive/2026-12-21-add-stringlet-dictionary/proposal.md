# Proposal

## Why

The only way to look up slices without allocating on every target is `Dictionary<Stringlet, T>`, and it has two gaps
that `Dictionary<string, T>` does not:

- It is slower on longer keys. On .NET 10 a lookup with a 32-character key takes 36.4 ns, against 30.9 ns for
  `ToString()` plus a `Dictionary<string, int>` lookup and 18.6 ns for a held `GetAlternateLookup`. `Dictionary<string,
  T>` hashes with a fast non-randomized hash and switches to the randomized one only when it sees too many collisions.
  A custom comparer cannot do that, so it pays for the randomized hash on every lookup.
- On .NET Framework it is open to hash flooding. There `Stringlet.GetHashCode()` uses the framework's non-randomized
  string hash, and the dictionary never switches away from it, so whoever controls the keys can force every key into
  one chain and make each operation linear.

## What Changes

- New `StringletDictionary<TValue>`: a dictionary keyed by Stringlet that hashes like `Dictionary<string, T>`. It
  starts with a fast non-randomized hash and, once one chain grows past a collision threshold, switches for good to a
  randomized hash. Lookups, inserts and removals give the same results as a `Dictionary<string, TValue>` with the same
  comparer.
- Ordinal (default) and OrdinalIgnoreCase comparison, chosen by a `StringComparison` constructor argument like
  `StringletPool`. Any other value throws `ArgumentException`.
- An optional `retainedThreshold` constructor argument. When set, a key that is added to the dictionary is stored as
  `key.Detach(retainedThreshold)`, so the table does not keep large source strings alive. It applies only to keys
  that are added. Lookups never copy, and replacing the value of an existing key keeps the stored key. Off by default.
- The usual dictionary members (indexer, `Add`, `TryAdd`, `TryGetValue`, `ContainsKey`, `Remove`, `Clear`, `Count`,
  `Keys`, `Values`, enumeration, `EnsureCapacity`, `TrimExcess`, `ContainsValue`). It implements
  `IDictionary<Stringlet, TValue>` and `IReadOnlyDictionary<Stringlet, TValue>`.
- Additions that a plain dictionary cannot offer: `TryGetValue(ReadOnlySpan<char>, out TValue)` and
  `ContainsKey(ReadOnlySpan<char>)` on every target, and `TryGetKey(Stringlet, out Stringlet)` to get the stored
  (possibly detached) key back.
- No allocation for lookups, `Remove`, or replacing a value. Adding allocates only when the table grows or a key is
  detached.
- Benchmarks against `Dictionary<string, T>` (with `ToString()` and with a held alternate lookup) and
  `Dictionary<Stringlet, T>`, plus README documentation, including the lookup-choice table added in the README.

## Capabilities

### New Capabilities

- `stringlet-dictionary`: a Stringlet-keyed dictionary with string-dictionary results, collision-triggered switching
  from a fast to a randomized hash, optional detaching of added keys, and span lookups.

### Modified Capabilities

None. `Dictionary<Stringlet, T>` with `StringletComparer` and the string-keyed lookup extensions keep their behavior.

## Impact

- New public type `Stringlets.StringletDictionary<TValue>` with nested `KeyCollection`, `ValueCollection` and
  `Enumerator` types. These are entries in each target's `PublicAPI.Unshipped.txt`.
- New internal hashing code. This is a port of the runtime's non-randomized string hash, and on netstandard2.0 a
  SipHash implementation written from the public-domain reference for runtimes that lack a randomized span hash. No
  new package dependencies (ADR 0001).
- The hash table is a port of dotnet/runtime's `Dictionary<TKey, TValue>` (MIT), credited in the source like the Guid
  parser.
- Tests, benchmarks, README.
