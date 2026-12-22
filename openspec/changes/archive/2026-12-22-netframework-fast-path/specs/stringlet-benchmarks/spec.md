# Spec Delta

## ADDED Requirements

### Requirement: Per-character operations on .NET Framework stay close to string
On .NET Framework, using the netstandard2.0 build, `Stringlet.GetHashCode()`, ordinal equality with a `string`,
`Trim()` and `StringletDictionary<TValue>` lookups by slice SHALL each take at most 1.5 times as long as the same
operation on `string` (`GetHashCode`, `string.Equals`, `Trim`, `Dictionary<string, T>` lookup by a held `string`), over
the same tokens. Results SHALL NOT change.

#### Scenario: Hashing words of prose
- **WHEN** every word of the Moby-Dick input is hashed as a slice on .NET Framework 4.8, and again as a `string`
- **THEN** the slice hashes take at most 1.5 times as long as the `string` hashes, and equal them

#### Scenario: Dictionary lookups by slice
- **WHEN** every line of a source-code input is looked up by slice in a `StringletDictionary<int>` on .NET Framework
  4.8, and by a held `string` in a `Dictionary<string, int>` with the same keys
- **THEN** the slice lookups take at most 1.5 times as long, and find the same keys

#### Scenario: Trimming short tokens
- **WHEN** `Trim()` is called on every word slice of the Moby-Dick input on .NET Framework 4.8, and on the same words
  as strings
- **THEN** the slice trims take at most 1.5 times as long, and return the same characters

### Requirement: .NET Framework per-character benchmarks are published
The repository SHALL benchmark the operations named in "Per-character operations on .NET Framework stay close to
string" on .NET Framework 4.8 and on .NET 10, over words of the Moby-Dick input and lines of a committed source-code
input, next to their `string` counterparts. `docs/benchmarks.md` SHALL publish the results.

#### Scenario: Reader checks .NET Framework cost
- **WHEN** a reader looks up how slice hashing and dictionary lookups compare with `string` on .NET Framework
- **THEN** `docs/benchmarks.md` has a table with both runtimes, both inputs, and the `string` counterpart of each row
