# Design

## Context

- `MemoryMarshal.TryGetString(ReadOnlyMemory<char>, out string, out int start, out int length)` reports whether the
  memory is a region of a string. It is on net6.0+ in the BCL, and on netstandard2.0 in the `System.Memory` package the
  library already references, so no polyfill or dependency is needed.
- `StringletBuilder.Append(ReadOnlyMemory<char>)` (`src/Stringlet/StringletBuilder.Append.cs:115`) already uses it to
  reference instead of copy.
- `Stringlet.AsMemory()` (`src/Stringlet/Stringlet.cs:192`) returns `default` for the null state and
  `_value.AsMemory(_start, _length)` otherwise.
- All constructors from non-string sources (`char[]`, `ReadOnlySpan<char>`, `char`+count) copy, and their docs say "over
  a new string".
- `Stringlet` already has static `Create` overloads (`Create<TState>(int, TState, SpanAction)` and the interpolated
  handler form), mirroring `string.Create`.

## Goals / Non-Goals

**Goals:**
- One obvious, allocation-free way to get a Stringlet from string-backed memory, and one call that always works.

**Non-Goals:**
- Wrapping `char[]` or `MemoryManager<char>` memory without a copy. Stringlet's storage is a string, and changing that
  would touch every member.
- Preserving the null state through `ReadOnlyMemory<char>`, which has none.

## Decisions

### D1. Static `TryCreate` + `Create`, not a constructor

`Stringlet.TryCreate(ReadOnlyMemory<char>, out Stringlet)` makes the zero-copy case explicit and checkable;
`Stringlet.Create(ReadOnlyMemory<char>)` is the convenience that falls back to copying.

Alternatives:
- *`new Stringlet(ReadOnlyMemory<char>)`*: a constructor whose copying depends on the argument's backing would break
  the documented rule that non-string constructors copy, and hide the difference that matters to callers.
- *`Create` only*: callers that need to know (for example, to decide whether to `Detach` or pool) would have to compare
  `OriginalString` after the fact.
- *An extension `memory.AsStringlet()`*: reads well, but extension methods on BCL types are harder to discover from
  `Stringlet.` and would be the library's first on `ReadOnlyMemory<char>`.

`Create(ReadOnlyMemory<char>)` sits beside the existing `Create` overloads without ambiguity: `char[]` converts
implicitly to `ReadOnlyMemory<char>` (so `Stringlet.Create(chars)` copies, as expected) and `string` does not.

### D2. Empty memory succeeds; `default` gives `Stringlet.Empty`

Empty memory needs no copy whatever backs it, so `TryCreate` returns true. When it is a region of a string,
`TryGetString` succeeds and the result keeps that string and start, like any empty slice. Otherwise (array-backed,
manager-backed, or `default`) the result is `Stringlet.Empty`, not the null state: `ReadOnlyMemory<char>` has no null,
and its `Span` is empty, matching the span constructor's "empty in, `string.Empty` out".

Consequence: `default(Stringlet).AsMemory()` comes back as empty. Documented in the XML docs.

Alternative: return false for anything not string-backed, including empty. Rejected: it makes callers copy (allocate
nothing, but take the slow branch) for a case with nothing to copy, and `Create` would produce the same `Empty` anyway.

### D3. Implementation shape

In `Stringlet.cs`, next to the constructors:
- `TryCreate`: `TryGetString` → `CreateUnchecked(text, start, length)` (bounds are already guaranteed by
  `TryGetString`); else `value.IsEmpty` → `Empty`; else `default` and false.
- `Create`: `TryCreate(value, out r) ? r : new Stringlet(value.Span)`.
- `StringletBuilder.Append(ReadOnlyMemory<char>)` stays as is. It needs the raw `(text, start, length)` for
  `AppendReference`, which applies its own short-piece copy threshold, so routing it through a Stringlet adds nothing.

## Risks / Trade-offs

- [A kept view retains its whole source string] → Same as any slice; the XML docs point to `Detach()`, as the other
  slicing members do.
- [Callers expect the null state back from `default(Stringlet).AsMemory()`] → Documented on both members and covered
  by a scenario in the spec.
- [Embedded copies] → No change expected: embedding turns the types `internal` and the new members add no types or
  dependencies. The embedded and generator tests in 3.1 confirm it.
