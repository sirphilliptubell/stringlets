# Design

## Context

See proposal.md for why. What exists today:

- `Stringlet.GetHashCode()` equals `string.GetHashCode()` on every runtime. On .NET Core that is the randomized
  Marvin hash, which is slow on long keys. On .NET Framework it is a port of the framework's non-randomized hash,
  checked against the runtime at startup (`Internal/StringletHashing.cs`).
- `Dictionary<string, T>` with the default, `Ordinal` or `OrdinalIgnoreCase` comparer starts with an internal
  non-randomized comparer. Inside its insert loop it counts the entries walked in one chain. Past
  `HashHelpers.HashCollisionThreshold` (100) it swaps in the randomized comparer and rehashes every entry. .NET
  Framework 4.5+ does the same. A custom comparer such as `StringletComparer` never gets this switch.
- `StringletPool` already has its own open-addressing table, and its comparison and hash code depends on the target.
  On net6+ it uses the BCL span hash and comparison. In the netstandard2.0 build it uses the runtime's span hash when
  reflection binds one (.NET Core runtimes, `StringletHashing.HasRuntimeSpanHashes`). Otherwise (.NET Framework) it
  uses `char.ToUpperInvariant` per char for ignore-case and a seeded multiply-xor hash.
- `Stringlet.Detach(int retainedThreshold)` copies only when the view keeps more than `retainedThreshold` unused
  characters alive. It throws `ArgumentOutOfRangeException` for a negative threshold.
- ADR 0001 allows only Microsoft package dependencies. ADR 0002 requires matching the BCL's speed and allocations.

## Goals / Non-Goals

**Goals:**

- Lookups by slice at the speed of a held `GetAlternateLookup` on `Dictionary<string, T>` on .NET 10, and
  faster than `Dictionary<Stringlet, T>` on long keys.
- Flooding resistance equal to `Dictionary<string, T>`'s on every target, .NET Framework included.
- Results identical to `Dictionary<string, TValue>` with the matching comparer on the same runtime.

**Non-Goals:**

- Culture-sensitive comparison, and custom `IEqualityComparer<Stringlet>`. `Dictionary<Stringlet, T>` remains the
  answer for those.
- Thread safety (same as `Dictionary`), the non-generic `IDictionary`, serialization, and `GetAlternateLookup`.
- Changing `Stringlet.GetHashCode()`, `StringletComparer` or `Dictionary<Stringlet, T>`. Their hash must keep
  matching `string.GetHashCode()`.
- Replacing `StringletPool`'s netstandard2.0 multiply-xor hash. It has the same weakness on .NET Framework and could
  reuse D4's SipHash, but that is a separate change. It is listed in to-do.md.

## Decisions

### D1. Port dotnet/runtime's `Dictionary<TKey, TValue>`, specialised to Stringlet keys

The table is a port of the runtime's chained `Dictionary` (MIT, credited in the file header like the Guid parser).
That means the buckets and entries arrays, the free list, prime sizes with `FastMod` on 64-bit, `_version` checks in
enumerators, the "concurrent operations not supported" guard when a chain walk exceeds the entry count, and the
collision count in the insert loop. The port is specialised to the key type and two hash modes instead of generic
over a comparer, so the hash and equality calls inline. Lookups return an entry index instead of a `ref TValue`, which
avoids `Unsafe.NullRef` on netstandard2.0.

Alternatives considered:

- Wrapping `Dictionary<Stringlet, T>` with a switching comparer. This was rejected because the switch needs the chain
  length, which only the insert loop sees.
- Extending `StringletPool`'s open-addressing table. This was rejected because removal, enumeration order and
  version checks would all be new code, whereas a port inherits the runtime's tested behaviour.

### D2. Fast hash: the runtime's non-randomized string hash, adapted to slices

The fast hash is a port of `string.GetNonRandomizedHashCode` and `GetNonRandomizedHashCodeOrdinalIgnoreCase`. These
are two djb2-style lanes over pairs of chars, and the ignore-case version ORs ASCII chars with `0x0020`. The runtime
version reads the string's terminating `'\0'` when the length is odd. A slice has no terminator, so the last odd char
is read alone. The value only has to be consistent inside this dictionary, not equal to the runtime's.

For ignore-case keys that contain non-ASCII characters, the fast hash defers to a hash that is consistent with the
dictionary's equality by construction:

- **Where OrdinalIgnoreCase is the runtime's** (net6+, and .NET Core runtimes under the netstandard2.0 build), it
  uses the runtime's own `string.GetHashCode(span, StringComparison.OrdinalIgnoreCase)`. That agrees with the
  runtime's equality by contract. It is sound because ordinal ignore-case never makes an all-ASCII key equal to one
  with a non-ASCII character, and the differential tests check this with `ı`, `İ`, `ſ` and Kelvin `K`. Such keys pay
  for the randomized hash even in fast mode.
- **On .NET Framework**, equality compares `char.ToUpperInvariant` of each char, as `StringletPool` does, and the fast
  and randomized hashes run over those same upper-cased chars.

(Amended during implementation. The first draft had the slow path upper-case with the `OrdinalCasing` port and hash
the result. But that port carries .NET 11's casing data, which may differ from an older runtime's for a few
characters. Equal keys would then hash differently, and lookups would miss.)

### D3. Randomized hash: the runtime's on .NET Core, SipHash on .NET Framework

After the switch, the hash depends on the target:

- On net6+ it is `string.GetHashCode(span)` or `string.GetHashCode(span, StringComparison.OrdinalIgnoreCase)`, the
  BCL's per-process randomized Marvin. No port is needed.
- Under netstandard2.0 on a .NET Core runtime it is the same hash, bound by reflection as `StringletHashing` already
  does.
- Under netstandard2.0 on .NET Framework it is SipHash-1-3 (see D4) over the UTF-16 chars, and ignore-case keys are
  upper-cased first as in D2.

Alternatives considered:

- **Port Marvin.** This was rejected because of patent uncertainty. A community comment in dotnet/runtime#68616
  links US20130262421, and the .NET patent promise excludes modified Covered Code. The repository owner decided
  against it on 2026-12-20.
- **`Microsoft.Bcl.HashCode` (xxHash32, random seed).** This was rejected because seeded hashes of this family have
  known collisions that work whatever the seed.
- **The .NET Framework's own `RandomizedStringEqualityComparer`.** This was rejected because it is internal, and
  reflection into it is fragile.

### D4. SipHash-1-3, written from the public-domain reference

The code is written from the SipHash paper and reference implementation (Aumasson and Bernstein, CC0), with a
128-bit key from `RandomNumberGenerator` drawn once per process in a static initializer. The 64-bit result is
truncated to `int`. SipHash-1-3 is Rust's default hasher. Being slower than Marvin is acceptable because it only runs
after an attack is detected. The round counts are parameters of one implementation, so the tests check it in its 2-4
configuration against the reference's published 64-bit test vectors. 1-3 then differs only in those counts.

Alternative considered: HalfSipHash, which is 32-bit. This was rejected because its 64-bit key is weaker, and 64-bit
arithmetic is cheap on the 64-bit .NET Framework processes this targets.

### D5. Switch rule identical to the runtime's

The insert loop counts chain entries walked. When the count exceeds 100 and the dictionary is still in fast mode, it
sets the randomized mode and rehashes in place (`Resize(forceNewHashCodes: true)`), exactly as the runtime does.
Lookups never trigger it. Tests reach the switch through an internal test-only seam that substitutes a constant fast
hash. That forces real chain growth, because crafting full-width collisions for the real hash is impractical in a
test.

### D6. API shape

- Constructors: `()`, `(StringComparison comparisonType)`, `(int capacity, StringComparison comparisonType =
  Ordinal)`, and `(int capacity, StringComparison comparisonType, int retainedThreshold)`. The order mirrors
  `StringletPool`, and the threshold comes last because it is rarely used. Validation: capacity must not be negative,
  the comparison must be Ordinal or OrdinalIgnoreCase, and the threshold must not be negative. A
  `ComparisonType` property reports the comparison.
- `TryGetKey(Stringlet key, out Stringlet actualKey)` is not named `TryGetValue` because with `TValue = Stringlet` the
  overloads would be ambiguous.
- The span overloads (`TryGetValue(ReadOnlySpan<char>, …)`, `ContainsKey(ReadOnlySpan<char>)`) share the lookup
  code. A null-state key throws `ArgumentNullException`, like a null string key.
- Detaching (D7) happens only in the insert path, after the lookup misses, so replacing a value never copies.

### D7. Detach on insert

`TryInsert` finds no match, then stores `retainedThreshold >= 0 ? key.Detach(retainedThreshold) : key`, with -1
internally meaning off. The hash already computed is reused, since detaching does not change the text.

## Risks / Trade-offs

- **The port is large (about 1,000 lines) and the code is new to this repository.**
  - Mitigation: differential CsCheck tests run random operation sequences (add, set, TryAdd, remove, lookup,
    enumerate, clear, TrimExcess) against `Dictionary<string, TValue>` on net48, net8, net10, net11 and the
    netstandard2.0 build. The key alphabets include ASCII case pairs, `ı`, `İ`, `ſ`, `K` (Kelvin) and surrogate
    pairs.
- **Ignore-case hash consistency depends on choosing the same casing as equality.**
  - Mitigation: the differential tests above include cross-boundary pairs. A mismatch shows up as a missed lookup.
- **On .NET Framework the fast hash is weaker than Marvin, so flooding protection rests on the switch.**
  - Mitigation: the switch is the runtime's own rule, and a dedicated test exercises the switch on every target.
- **ADR 0002 parity is not guaranteed in advance.**
  - Mitigation: the benchmarks compare against a held alternate lookup. A gap is investigated, or documented with its
    cause.

## Migration Plan

This change only adds API, so no migration is needed. Existing `Dictionary<Stringlet, T>` users can switch when they
want to. The README's lookup-choice table will point .NET 8, .NET Framework and netstandard2.0 users to the new type.
