# Design

## Context

- **How strings are created today.** `Stringlet.ToString()` returns the source string as-is when the view covers all
  of it, and otherwise calls `Substring`.
- **Hashing.** `Stringlet.GetHashCode()` matches `string.GetHashCode()`, through `StringletHashing`:
  - On net6+ builds it calls `string.GetHashCode(ReadOnlySpan<char>)`.
  - The netstandard2.0 build, when it runs on .NET Framework, uses a port of the Framework's non-randomized hash. If it
    can't verify that port, it falls back to hashing a materialized string, which allocates.
- **Set lookups.** `StringletCollectionExtensions` already holds the `Contains` lookups for `HashSet<string>` (all
  targets), `FrozenSet<string>` (net8+) and `IReadOnlySet<string>` (net6+). Each uses the same steps:
  1. A key that covers its whole string, or the null state, is looked up as that string.
  2. Otherwise, on net9+ builds, it uses a `ReadOnlySpan<char>` alternate lookup.
  3. Otherwise it looks up `ToString()`.

An investigation benchmark (.NET 10, 10,000 slices of 6–24 characters, after warm-up) measured:

| Method | 50 distinct | 5,000 distinct |
|---|---:|---:|
| `ToString()` each time | 98 μs, 520 KB | 107 μs, 540 KB |
| CommunityToolkit `StringPool` | 446 μs, 0 B | 1,977 μs, 319 KB |
| `HashSet<string>` alternate lookup | 240 μs, 0 B | 270 μs, 0 B |
| Prototype open-addressing pool | 224 μs, 0 B | 274 μs, 0 B |
| Same prototype with an FNV hash | 234 μs, 0 B | 260 μs, 0 B |

## Goals / Non-Goals

**Goals:**
- Hits as fast as a .NET 9+ `HashSet<string>` alternate lookup, and allocation-free on every target.
- Identical results to a `HashSet<string>` with the matching comparer.
- `TryGetValue` on sets built the same way as `Contains`.

**Non-Goals:**
- Beating `ToString()` on raw speed. It can't: allocating a short string costs about 10 ns, a lookup about 23 ns.
- Thread safety, eviction or a size limit.
- Culture-sensitive comparison.
- A UTF-8 byte overload.

## Decisions

### D1. A single-threaded pool with no size limit
`StringletPool` behaves like `HashSet<string>` or `System.Xml.NameTable`: no locks and no eviction.
- **Thread-safe with locks per bucket (the toolkit's approach):** rejected. A lock on every call costs more than the
  lookup itself, and callers who share a pool across threads can wrap it.
- **A fixed size with eviction:** rejected. It thrashes as soon as the distinct values outnumber the slots (18× slower
  at 5,000 distinct). It also makes "same text gives the same instance" only usually true.
- The README points to CommunityToolkit's `StringPool` for the bounded, thread-safe case.

### D2. Open addressing with the stored hash
- **Layout:** an `Entry[]` of `{ int Hash; string? Value }`, with a power-of-two capacity, linear probing, and a
  resize at 75% load. A null `Value` marks an empty slot.
- **Lookup:** compare the stored hash first, then the characters.
- **Removal:** there is no per-item remove, so tombstones aren't needed. `Clear()` empties the array.
- **Alternative rejected:** a `HashSet<string>` inside. It has no span lookup before .NET 9, so it would allocate on
  every hit on older targets, which is the case the pool exists for.

### D3. The pool's own hash is not `Stringlet.GetHashCode`
The pool only needs a hash that is consistent with its own equality inside one instance. It doesn't need to match
`string.GetHashCode()`, so it doesn't use `StringletHashing`, whose netstandard2.0 fallback can allocate.
- **net6+ builds:** `string.GetHashCode(span)` for Ordinal and `string.GetHashCode(span,
  StringComparison.OrdinalIgnoreCase)` for OrdinalIgnoreCase. These are randomized Marvin hashes and agree with the
  runtime's equality by construction.
- **netstandard2.0 build:** if the running runtime has the span `GetHashCode` methods, call them through delegates.
  Otherwise, as on .NET Framework, use a seeded multiply-xor hash over each character, with a random seed per pool.
  - For OrdinalIgnoreCase, each character is first mapped with `char.ToUpperInvariant`, which is how .NET Framework
    defines ordinal-ignore-case equality.
  - A per-pool seed makes collisions hard to predict from outside. It is not as strong as Marvin, which is acceptable
    on that runtime; see Risks.
- **Equality:** `MemoryExtensions.SequenceEqual` for Ordinal. For OrdinalIgnoreCase,
  `MemoryExtensions.Equals(a, b, StringComparison.OrdinalIgnoreCase)`, which netstandard2.0 has through System.Memory.

### D4. API surface
```csharp
public sealed class StringletPool
{
    public StringletPool();
    public StringletPool(StringComparison comparisonType);              // Ordinal or OrdinalIgnoreCase
    public StringletPool(int capacity, StringComparison comparisonType = StringComparison.Ordinal);
    public int Count { get; }
    public string GetOrAdd(Stringlet value);
    public string GetOrAdd(string? value);
    public string GetOrAdd(ReadOnlySpan<char> value);
    public bool TryGetValue(Stringlet value, [MaybeNullWhen(false)] out string actualValue);
    public void Clear();
}
```
- **Why a `string` overload:** a string converts implicitly to both `Stringlet` and `ReadOnlySpan<char>`, and with C#
  14's first-class spans that conversion is a standard one. Without a `string` overload, `GetOrAdd("x")` could be
  ambiguous (CS0121). The `string` overload is also the natural "intern this instance" call.
- **No `TryGetValue(ReadOnlySpan<char>)`:** it isn't needed for interning, and leaving it out keeps the surface small.
  It can be added later without breaking anything.
- **No `IEnumerable<string>`:** iterating a pool is rarely useful, and it could be added later.

### D5. Whole strings are stored as-is; slices are always copied
- **Whole strings:** a `string`, or a Stringlet with `IsWholeString`, is stored as that instance, like `string.Intern`.
  That saves one allocation per new value.
- **Slices:** never stored as their source string. Storing the source would keep the whole source alive for as long as
  the pool exists, for example a 1 MB file read to pool a 3-character header.

### D6. Empty values are never stored
Empty values, the null state and a null string return `string.Empty` and leave `Count` unchanged. This follows the
library rule that instance members treat the null state as empty, and it saves a slot.

### D7. `TryGetValue` on sets copies the shape of `Contains`
The steps are the same as `Contains`:
1. A whole-string or null-state key is passed to `set.TryGetValue` directly.
2. Otherwise, on net9+ builds, `TryGetAlternateLookup<ReadOnlySpan<char>>` and its `TryGetValue`.
3. Otherwise, `set.TryGetValue(item.ToString(), …)`.

Target rules:
- **netstandard2.0:** `HashSet<T>.TryGetValue` doesn't exist there (checked by compiling against it; net48 has it,
  netstandard2.0 doesn't). The only fallback would be an O(n) scan, so no overload is provided.
- **`FrozenSet<string>`:** gets an overload on net8+.
- **`IReadOnlySet<string>`:** has no `TryGetValue`, so it gets none.

### D8. Two capabilities
The pool is a new capability, `string-pooling`. `TryGetValue` modifies `string-collection-lookups`, because it extends
that capability's set lookups and binding rules.

## Risks / Trade-offs

- **[Unbounded growth]** A pool fed untrusted input with many distinct values grows without limit.
  → The XML docs and README say so. Callers can clear the pool, or use a bounded pool from the toolkit.
- **[Weaker hash on .NET Framework]** The seeded multiply-xor hash is only used there, with netstandard2.0. A caller who
  can see the pool's timing could, in theory, build colliding inputs.
  → The seed is per pool, and Framework's own `string.GetHashCode` is not randomized by default either. The
  limitation goes in the design notes, not the API docs.
- **[OrdinalIgnoreCase hash must agree with equality]** If two strings compare equal but hash differently, the pool
  would hand out two instances for them.
  → net6+ builds use the runtime's own pair. The netstandard2.0 path gets a property test over random strings that
  include non-ASCII letters and surrogates, run in the netstandard2.0 test run on net10 and on net48.
- **[Pooling is slower than allocating]** Callers might use it expecting speed.
  → The README leads with the trade-off and the benchmark table.
- **[Binding of the `TryGetValue` extension]** `HashSet<string>.TryGetValue(string, out string)` is an instance method.
  Stringlet only converts explicitly to `string`, so the instance method isn't applicable and the extension binds.
  → A binding test like the existing ones for `Contains`.

## Measured performance

`StringletPoolBenchmarks`, medium job, .NET 10, Ryzen 7 2700X. Times are per token, with every value already pooled:

| Method | 50 distinct | 5,000 distinct | Allocated |
|---|---:|---:|---:|
| `ToString()` | 9.9 ns | 10.0 ns | 52 B |
| `StringletPool.GetOrAdd` | 24.8 ns | 29.1 ns | 0 |
| `HashSet<string>` alternate lookup | 25.0 ns | 26.5 ns | 0 |

The pool is within 10% of the alternate lookup, inside the 15% bar. At 5,000 distinct values, linear probing costs a
little more than `HashSet`'s chaining.

Changing the netstandard2.0 ignore-case hash so it no longer upper-cases makes the HashSet property test fail on net48.
That shows the property reaches the .NET Framework hash path.
