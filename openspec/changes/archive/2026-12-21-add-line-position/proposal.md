# Proposal

## Why

Parsers and validators built on Stringlet report errors about a token, and a useful message says where it is: "line
12, column 5". A Stringlet already knows its offset in the source string, but turning that into a line and column
takes a hand-written scan of `OriginalString` that is easy to get wrong for `\r\n` text.

## What Changes

- `GetLineIndex()` returns the zero-based line this view starts on in its source string: the number of line breaks
  before it. For the slices `a`, `b` and `c` of `"a\nb\nc"` it returns 0, 1 and 2.
- `GetLinePosition()` returns `(int LineIndex, int ColumnIndex)`, both zero-based; the column is the number of UTF-16
  characters between the last line break and the view's start.
- Line breaks are `\r\n`, `\r` and `\n`, with `\r\n` counted once: the same rule as `TextReader.ReadLine` and
  `File.ReadLines`, so the numbers match what line readers report.
- Methods, not properties: each call scans the source text before the view (O(`Start`)). The docs say to call them
  when reporting, not per token.
- Documentation: the additions table and a short example in `docs/migrating.md` (adding 1 for one-based display), and
  the limits: lines from `Stringlet.ReadLines` are numbered within their block, and detached or pooled copies always
  answer line 0.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `source-navigation`: adds the line and column of a view's start in its source string.

## Impact

- **Code:** `src/Stringlet/Stringlet.Navigation.cs`; `PublicAPI.Unshipped.txt` for all five targets. `Stringlets.Embedded`
  picks them up with the source.
- **Tests:** new tests and allocation tests in `tests/Stringlet.Tests`, on all test targets and the netstandard2.0 build.
- **Docs:** `docs/migrating.md`, `docs/text-io.md` (one sentence on `ReadLines` blocks).
- **Dependencies:** none.
