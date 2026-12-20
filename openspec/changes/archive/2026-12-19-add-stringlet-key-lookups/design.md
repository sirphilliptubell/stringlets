# Design

## Context

`StringletComparer` already covers collections keyed by `Stringlet`: on .NET 10 and later it supports alternate lookup
by `string` and `ReadOnlySpan<char>`. This change covers the opposite case: collections keyed by `string`, which the
caller may not control.

On .NET 9 and later, `Dictionary`, `HashSet`, `ConcurrentDictionary`, `FrozenDictionary` and `FrozenSet` offer
`TryGetAlternateLookup<ReadOnlySpan<char>>`. It succeeds when the collection's comparer implements
`IAlternateEqualityComparer<ReadOnlySpan<char>, string>`, which the default, ordinal and culture-aware string
comparers do. Our package has no net9.0 build, so only the net10.0 and net11.0 builds can use it. A .NET 9 app gets
the net8.0 build. The immutable and sorted collections have no alternate lookup on any runtime.

`Stringlet` converts implicitly from `string` and to `ReadOnlySpan<char>`, and explicitly to `string`. Because the
conversion to `string` is explicit, instance methods such as `Dictionary<string, T>.TryGetValue(string, out T)` are
not applicable to a `Stringlet` argument, so extension methods with the same name are found.

## Goals / Non-Goals

**Goals:**
- Read-only lookups by `Stringlet` on string-keyed collections, with the method names callers already use.
- No allocation wherever the runtime makes that possible, and a correct result everywhere else.

**Non-Goals:**
- Mutating methods (`Remove`, `TryAdd`, `TryUpdate`). Adding needs a `string` key anyway, and removal is rare in the
  hot paths this targets. They can follow later without changing these methods.
- An indexer. C# has no extension indexers. `GetValueOrDefault` and `TryGetValue` cover the use.
- `StringletLookup<TValue>`, a cached-lookup struct (see D1). This change measures whether it is needed.
- A net9.0 build of the package (see D6).

## Decisions

### D1: Extension methods, with no cached-lookup type

On .NET 10, each call runs `TryGetAlternateLookup`, which is an interface type check on the comparer plus a small
struct copy, before hashing the key. A `StringletLookup<TValue>` struct would do that check once
(`var lookup = dict.GetStringletLookup();`) and then be reused in a loop. That saves the check per call, but it adds a
public type, and on older targets it has nothing to cache. Callers on .NET 10 who need the last nanoseconds can
already hold `dict.GetAlternateLookup<ReadOnlySpan<char>>()` themselves.

Decision: ship only the extension methods. The benchmarks measure the per-call overhead against a held
`AlternateLookup` on short keys, and the result is recorded below. If the overhead is significant, a follow-up change
can add the struct.

### D2: Interface overloads for the read-only interfaces only

The overloads target `IReadOnlyDictionary<string, TValue>` and `IReadOnlySet<string>`, but not `IDictionary` or
`ISet`. Most collection classes implement both the read-write and read-only interface, so having overloads for both
would make calls on `SortedDictionary`, `ImmutableDictionary` and similar types ambiguous. Calls on the concrete types
we have overloads for pick those, because they are more specific.

Not covered: a variable typed as `IDictionary<string, T>` or `ISet<string>`, and types that implement only those, such
as `ExpandoObject`. Callers can cast or call `ToString()`. `IReadOnlySet` doesn't exist in netstandard2.0, so that
build has no set interface overload.

Alternative considered: overloads for all four interfaces, plus concrete overloads for every BCL class that implements
two of them. Rejected: much more API surface, and third-party classes would still be ambiguous.

### D3: Order of strategies inside each method

1. Throw `ArgumentNullException` for a null collection.
2. If the key covers its whole string, or is the null state, look it up with that string (null for the null state).
   This allocates nothing on any target.
3. In net10.0 and later builds, if `TryGetAlternateLookup<ReadOnlySpan<char>>` succeeds, look up the span.
4. Otherwise, look up `key.ToString()`.

The interface overloads first check for `Dictionary<string, TValue>`, `ConcurrentDictionary<string, TValue>` and the
frozen collections (or `HashSet<string>` and `FrozenSet<string>`), and use their concrete paths. Other types go to
step 4, after step 2.

### D4: A null-state key is looked up as a null string

The null state's explicit conversion to `string` is null, so each method passes null to the collection's own lookup.
`Dictionary`, `ConcurrentDictionary` and the other string-keyed dictionaries then throw `ArgumentNullException`, and
`HashSet<string>`, which may contain null, answers normally. This keeps every method identical to the call with
`(string)key`. The README's rule that "instance members never throw on the null state" is about members of
`Stringlet`. Here the Stringlet is an argument.

The first draft threw `ArgumentNullException` for a null-state key everywhere. That was changed during implementation
because it would have differed from `set.Contains((string)null)` for sets that hold null.

Alternatives considered: treat the null state as `""`, or always return "not found". Rejected: either one silently
behaves differently from the string lookup the caller would otherwise write.

### D5: No new dependencies

`FrozenDictionary` and `FrozenSet` are in the framework from .NET 8, so their overloads are in net8.0 and later builds
only. `System.Collections.Immutable` is never referenced: immutable collections are reached through the read-only
interfaces and the `ToString()` fallback, since they have no alternate lookup anyway.

### D6: No net9.0 build

A .NET 9 app gets the net8.0 build and the `ToString()` fallback for slices. Adding a net9.0 target only for this
would add a build and test leg for a runtime that is out of support. Rejected.

## Risks / Trade-offs

- [A call binds to a different method, for example LINQ's `Enumerable.Contains`, which is O(n) and allocates] →
  Overload-resolution analysis says LINQ's method is not applicable (type inference fails), and binding tests compile
  each call shape with `System.Linq` in scope.
- [The interface overloads add a type check before the fallback] → The check is a few type tests on the collection.
  Benchmarks include an interface-typed case.
- [The `ToString()` fallback on older targets and for custom comparers looks free but is not] → The README states
  the allocation rules per target, and suggests `Dictionary<Stringlet, T>` with `StringletComparer` when the caller
  controls the collection.
- [Culture-aware comparers might not support span lookup on some runtime] → Step 3 checks at run time and falls back,
  so results stay correct. Tests cover culture comparers.

## Measured performance

`StringCollectionLookupBenchmarks`, .NET 10.0.16, Ryzen 7 2700X, 100-key `Dictionary<string, int>`, slice keys, half
hits, time per lookup:

| Lookup | 8, Ordinal | 32, Ordinal | 8, OrdinalIgnoreCase | 32, OrdinalIgnoreCase |
|---|---:|---:|---:|---:|
| `ToString()` then lookup (40–88 B) | 20.6 ns | 30.9 ns | 32.0 ns | 49.3 ns |
| Extension method | 19.0 ns | 23.2 ns | 32.4 ns | 40.9 ns |
| Extension through `IReadOnlyDictionary` | 20.2 ns | 24.8 ns | 31.7 ns | 42.1 ns |
| Held `AlternateLookup<ReadOnlySpan<char>>` | 13.8 ns | 18.6 ns | 25.9 ns | 36.5 ns |
| `Dictionary<Stringlet, int>` | 16.1 ns | 36.4 ns | 24.6 ns | 44.4 ns |

- The extension never allocates and is as fast or faster than `ToString()`; its advantage grows with key length.
- Per-call overhead against a held `AlternateLookup` is 4.5–6.5 ns: 12–37% of the lookup, largest on 8-char ordinal
  keys. That is the `TryGetAlternateLookup` check inside the BCL, which no extension method can skip.
- The interface dispatch adds 1–2 ns.
- `Dictionary<Stringlet, T>` is not automatically faster: `Dictionary<string, T>` uses a non-randomized string hash,
  while `Stringlet.GetHashCode()` matches `string.GetHashCode()` (randomized Marvin).

Verdict on `StringletLookup<TValue>`: the overhead is significant on short keys, so a cached-lookup struct would be
worth up to about a third of the lookup time in hot loops. It stays out of this change, per D1. It is a candidate
follow-up change.
