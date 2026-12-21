# Design

## Context

- A Stringlet is `(_value, _start, _length)`; `Preceding` is `_value[0.._start]`. The navigation members live in
  `src/Stringlet/Stringlet.Navigation.cs`.
- `Stringlet.ReadLines` and `TextReader.ReadLine` treat `\r\n`, `\r` and `\n` as terminators (spec `line-reading`,
  "Line terminators"); `EnumerateLines` additionally breaks at NEL, LS, PS and FF, following .NET's
  `string.ReplaceLineEndings`.

## Goals / Non-Goals

**Goals:**
- Line numbers that agree with line readers, computed without allocating.

**Non-Goals:**
- One-based numbers: every index in the API is zero-based; the docs show adding 1.
- Columns in text elements or with tab expansion: the column counts UTF-16 characters, like every other index.
- A cached line table for repeated calls: callers that need many positions can build one; a per-view method stays
  stateless.
- Positions relative to the view's end (`GetEndLinePosition`): can be added later.

## Decisions

### D1. Line breaks follow `ReadLine`, not `EnumerateLines`
User decision: `\r\n`, `\r` and `\n`. Line numbers then match `File.ReadLines`, editors and compilers, which is what
error messages are compared against. `EnumerateLines`' wider set (NEL, LS, PS, FF) is rare in files and would make the
numbers disagree with every editor on a form feed.

### D2. One backward-aware forward scan
Scan `_value.AsSpan(0, _start)` with `IndexOfAny('\r', '\n')` (vectorized on .NET Core; a span loop on netstandard2.0),
counting breaks and remembering where the last one ended. A `\r` followed by `\n` counts once; the `\n` check reads one
character past the `\r`, which is only inside the scanned range when it is before `_start`, so a view starting
between `\r` and `\n` counts nothing for that pair (spec scenario "Start between \r and \n"). `GetLineIndex()` is the
same scan without tracking the column.
- **Rejected: scanning backward to the previous break for the column and forward for the count**: two passes for no
  saving.

### D3. Tuple element names
`(int LineIndex, int ColumnIndex)`: PascalCase, as .NET's guidelines ask for tuple elements in public APIs, with the
names the user chose. A named struct (`LinePosition`) was considered; a tuple deconstructs directly
(`var (line, column) = token.GetLinePosition();`) and needs no new public type.

### D4. Methods, not properties
Each call is O(`Start`): a property that scans megabytes would surprise. The `Get` prefix signals work, as
`GetHashCode` does.

## Risks / Trade-offs

- [Quadratic cost if called per token in a large file] → XML docs and `docs/migrating.md` say to call it when
  reporting; a parser needing every position should track lines as it goes.
- [Lines from `ReadLines` are numbered within their block] → documented; such code already knows its line number from
  the enumeration.
