# Reading lines and regular expressions

Reading text line by line as views, and matching or splitting with a `Regex`. Back to the [README](../README.md).

## Reading lines

Read a file or a `TextReader` line by line, getting each line as a Stringlet. Text is read in blocks of about 32,000
characters, each block becomes one string, and every line is a view into its block, instead of a new string per line
as with `File.ReadLines`:

```csharp
string path = System.IO.Path.GetTempFileName();
System.IO.File.WriteAllText(path, "INFO started\nERROR disk full\nINFO done\n");

int errors = 0;
foreach (Stringlet line in Stringlet.ReadLines(path))
{
    if (line.StartsWith("ERROR ", StringComparison.Ordinal)) errors++;
}
Console.WriteLine(errors); // 1

var reader = new System.IO.StringReader("a\r\nb\n\nc");
Console.WriteLine(Stringlet.ReadLines(reader).Count()); // 4
System.IO.File.Delete(path);
```

- **Lines are the ones `File.ReadLines` and `TextReader.ReadLine()` give:** they end at CR, LF or CRLF, and a
  terminator at the end of the text doesn't add an empty line. `EnumerateLines()`, which splits text already in memory,
  also ends lines at NEL, LS, PS and FF, and yields a final empty line after a trailing terminator.
- **Overloads:** `ReadLines(path)` and `ReadLines(path, encoding)` open the file when enumeration starts (detecting
  the encoding from a byte order mark, UTF-8 otherwise, as `File.ReadLines` does) and close it when enumeration ends;
  each enumeration reads the file again. `ReadLines(reader)` and `ReadLines(reader, blockSize)` read a reader you own:
  it isn't disposed, and the result can be enumerated once.
- **Async:** `ReadLinesAsync` has the same four overloads with a `CancellationToken`, returning
  `IAsyncEnumerable<Stringlet>`. It is in the net6.0 and later builds only; on netstandard2.0 it would need an extra
  package dependency.
- **Memory retention:** a line you keep holds its whole block alive: about 32,000 characters, which is 64 KB. Lines you store for a long time
  should be [detached](migrating.md#memory-retention-and-detach) or [pooled](collections.md#string-pooling-stringletpool). A smaller
  `blockSize` keeps less alive per line, at the cost of more, smaller strings. The default keeps each block off the
  large object heap; only a line longer than the block makes a bigger one.
- **Lines from different blocks:** two lines can be views over different block strings, so combining them with
  [`Through`, `Until` or `GapTo`](migrating.md#slices-relative-to-the-source) needs the `Try` forms or a `SharesSourceWith`
  check. For the same reason, [`GetLineIndex()`](migrating.md#slices-relative-to-the-source) on such a line counts lines
  within its block, not the file; count lines as you enumerate them instead.

`Stringlet.ReadLines` is 12–14% faster than `File.ReadLines` and allocates 12–15% less.
See [Benchmarks](benchmarks.md#reading-lines) for the numbers.

## Regular expressions

Find matches or split by a regex, getting each result as a view over the same source string:

```csharp
var word = new Regex(@"\w+");
var comma = new Regex(@"\s*,\s*");
Stringlet line = new Stringlet("tags: red , green,blue;", 6, 16);

foreach (Stringlet tag in line.EnumerateSplit(comma)) Console.WriteLine(tag); // red, then green, then blue
Console.WriteLine(line.EnumerateMatches(word).Count()); // 3
Console.WriteLine(word.IsMatch(line));                  // True
Console.WriteLine(word.Count(line));                    // 3
```

- `EnumerateMatches(regex)` yields the matches in the order `Regex.Matches` gives them. `EnumerateSplit(regex[, count])`
  and `Split(regex[, count])` yield the text between matches, the same pieces as .NET 9's `Regex.EnumerateSplits`.
  Unlike `Regex.Split`, they don't insert captured groups.
- The view is the whole input: `^`, `\A`, `\b` and lookbehinds see nothing outside it, exactly as if you had called
  `ToString()` first. Every `RegexOptions` value works, including `RightToLeft`. A null-state view is searched as empty.
- Both return structs implementing `IEnumerable<Stringlet>`, like `EnumerateSplit` with separators. `foreach` doesn't
  allocate, and LINQ, fields and async methods work too.
- `regex.IsMatch(s)` and `regex.Count(s)` work on every target. On net8.0 and later they bind to the runtime's span
  overloads.
- On net8.0 and later nothing is allocated per match. On netstandard2.0 and net6.0 the runtime has no span regex API,
  so each match allocates a `Match`, but the text is still never copied.
- There are no overloads taking a pattern string. `Regex` caches parsed patterns only for its own static methods, so
  keep a `Regex` in a `static readonly` field, or use `[GeneratedRegex]`.

Matching takes about half the time of `regex.Matches(s.ToString())` and allocates nothing on net8.0 and later; it costs
5–7% more than the runtime's own span enumerators, which yield positions you cannot keep.
See [Benchmarks](benchmarks.md#regular-expressions) for the numbers.
