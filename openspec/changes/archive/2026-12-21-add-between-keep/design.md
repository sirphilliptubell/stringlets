# Design

## Context

`Stringlet.Between.cs` routes every form through two internal searches:
- `TryBetweenFrom(int start, char left, char right, out result, out next)`.
- `TryBetweenFrom(int start, Stringlet left, Stringlet right, StringComparison, out result, out next)`.

Each finds `left`, then `right` after it. It returns the inner view and `next`, the position after the right
delimiter, which `BetweenEnumerator` resumes from. `Stringlet.csproj` suppresses RS0026/RS0027 (overloads with
optional parameters).

## Goals / Non-Goals

**Goals:** keep either delimiter, or both, in every Between form, with no allocation and no breaking change.

**Non-Goals:**
- Keeping the separator in `Before`/`After` (could reuse `Keep` later).
- Balanced or nested delimiters.

## Decisions

### D1. Overloads, not an optional parameter on the existing methods

Changing `Between(char, char)` to `Between(char, char, Keep keep = Keep.None)` gives the same call syntax. But it
removes the 0.13 signature, so a library compiled against 0.13 would throw `MissingMethodException`. A new overload
with a required `Keep` keeps the old one and reads the same at the call site. `TryBetween` needs an overload anyway,
because an optional parameter can't follow `out`.

### D2. Name and shape

- **Name:** the user chose `Keep`. It's short, reads as an instruction (`Keep.Left`), and is unlikely to clash with
  types in consumers' code under the package's implicit `using Stringlets`.
- **Values:** `Left` and `Right` match the parameter names `left` and `right`. `Start`/`End` were considered, but
  `Start` already means the view's index in its source.
- **Backing:** `byte`, as requested; the enum has two flags.

### D3. Widen after the search

The searches also return the matched delimiters' bounds: the left delimiter's start, and the right delimiter's end,
which is `next`. The public overloads then pick the result's start and end from `Keep`. Searching and the enumerator's
resume point don't change, so `Keep` can't alter which occurrences are found. A `char` delimiter is one character
long. A `Stringlet` delimiter's matched length equals its own length under `Ordinal` and `OrdinalIgnoreCase`, the
only comparisons allowed.

### D4. Validation

`if ((uint)keep > (uint)Keep.Both) throw ArgumentOutOfRangeException("keep")`. The other arguments are checked
first, in the existing order, so a call that would already throw keeps its exception.

## Risks / Trade-offs

- **Nine more overloads** on a type that already has many. They are grouped next to their `Keep.None` forms and share
  one doc comment pattern.
