# Migrating from `string`

How code changes when a `string` becomes a `Stringlet`, what a Stringlet adds, and how it works with the rest of
.NET. Back to the [README](../README.md).

## What changes

Stringlet mirrors every public member of `System.String` (as of .NET 11, see below), with `Stringlet` wherever
`string` appears, so most code only needs its type names changed:

```csharp
Stringlet line = "  id=42; name=Ishmael  ";
foreach (Stringlet field in line.Trim().Split(';'))
{
    Stringlet[] pair = field.Trim().Split('=');
    if (pair[0] == "name") Console.WriteLine(pair[1].ToUpperInvariant());
}
```

Behavior matches `string` exactly on the same runtime and culture, including culture-sensitive defaults such as
`StartsWith(string)`, `IndexOf(string)`, `CompareTo` and `ToUpper()`. Results are differential-tested against `string`
on .NET Framework 4.8, .NET 8, 10 and 11.

One exception, where `string` is wrong: on .NET 8 in globalization-invariant mode, its `OrdinalIgnoreCase` order stops ignoring
case after the first character outside ASCII (`"éa"` comes after `"éC"`). `Stringlet` often returns the right order there.

What changes when you switch:

| You wrote | With Stringlet |
|---|---|
| `string s = stringlet;` | Conversion to `string` is explicit, because it may allocate: `(string)s` or `s.ToString()`. |
| `s ?? "default"` | `Stringlet` is a struct; use `s.IsNull ? "default" : s`. |
| `switch (s) { case "a": ... }` | Switch on the span: `switch (s.AsSpan()) { case "a": ... }`. |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Ambiguous between the `object` and `ReadOnlySpan<char>` overloads; write `s.AsSpan()`. The bundled code fix does it for you (see [Analyzer](analyzers.md)). |

```csharp
Stringlet command = new Stringlet("> start engine", 2, 5);
switch (command.AsSpan())
{
    case "start": Console.WriteLine("starting"); break;
    case "stop": Console.WriteLine("stopping"); break;
}

Stringlet maybe = default;
Stringlet value = maybe.IsNull ? "fallback" : maybe;
string materialized = (string)value;
```

## Members that create new text

Members that must produce new characters (`Replace`, `ToUpper`, `Insert`, `PadLeft`, `Concat`, `Join`, `Format`...)
return a `Stringlet` over a newly created string, and return the original view unchanged when there is nothing to
do (for example `Replace` with no match), so no-op calls never allocate.

## Null semantics

`default(Stringlet)` (or `Stringlet s = null;`) is the null state. `s == null` and `s.IsNull` are true, `(string)s`
returns `null`, and `ToString()` returns `""`. Instance members never throw on it; they behave as on an empty view.

```csharp
Stringlet none = null;
Console.WriteLine(none.IsNull);              // True
Console.WriteLine(none == null);             // True
Console.WriteLine(none.Length);              // 0
Console.WriteLine((string)none is null);     // True
Console.WriteLine(Stringlet.IsNullOrEmpty(none)); // True
```

## Memory retention and `Detach`

A view keeps its whole source string alive. A 10-character `Stringlet` cut from a 50 MB file keeps all 50 MB in
memory for as long as the view lives. When you store small views long-term, detach them:

```csharp
string file = new string('x', 1_000_000) + "needle";
Stringlet needle = new Stringlet(file).Substring(1_000_000);

Stringlet small = needle.Detach();             // copies "needle"; the 1 MB string can now be collected
Stringlet maybe = needle.Detach(100_000);      // copies only if it keeps more than 100k unused characters alive
Console.WriteLine(small.IsWholeString);        // True
```

To store keys in a dictionary, `StringletDictionary<TValue>` can detach them for you as it adds them; see
[`StringletDictionary`](collections.md#stringletdictionary).

In the debugger a Stringlet shows how much of its source it uses. For `needle` above that is
`"needle" (6 of 1,000,006 chars from source)`, a quick hint that it may be worth detaching. Numbers use
your current culture's digit grouping.

## Additions beyond `System.String`

Everything the package has that `string` does not:

| Member | Purpose |
|---|---|
| `OriginalString`, `Start`, `IsWholeString` | Inspect the underlying string and where the view sits in it. |
| `IsEmpty` | Whether there are no characters, as on a span. Also true for the null state. |
| `IsNull` | `default(Stringlet)` is a distinct null state, like a null `string`. |
| `Slice(start, length)`, ranges `s[1..^1]` | Zero-copy slicing. |
| `Left(count)`, `Right(count)` | The first or last `count` characters, or the whole view when it is shorter. `Slice`, `Substring` and ranges throw past the end instead ([Slices relative to the source](#slices-relative-to-the-source)). |
| `text.AsStringlet()`, `AsStringlet(start)`, `AsStringlet(start, length)` | Start a chain from a `string`, like `AsSpan`. Copies nothing ([Slices relative to the source](#slices-relative-to-the-source)). |
| `AsSpan()`, `AsMemory()` | Hand the characters to span-based APIs. |
| `EnumerateSplit(...)`, `EnumerateLines()` | Allocation-free streaming versions of `Split` and line splitting. |
| `Detach()`, `Detach(threshold)` | Copy a small view out of a large string so the large one can be collected. |
| `TrySplitFirst(sep, out before, out after)`, `TrySplitLast(...)` | Split once at the first or last separator, without index arithmetic. Ordinal by default. |
| `RemovePrefix(p)`, `RemoveSuffix(s)`, `TryRemovePrefix(p, out rest)`, `TryRemoveSuffix(...)` | Remove one prefix or suffix when it is there. Ordinal by default. |
| `Before(sep)`, `After(sep)`, `BeforeLast(sep)`, `AfterLast(sep)`, and `TryBefore(...)` … `TryAfterLast(...)` | The text before or after the first or last separator, as one value you can chain. Ordinal by default ([Slices relative to the source](#slices-relative-to-the-source)). |
| `Between(left, right)`, `TryBetween(...)`, `EnumerateBetween(left, right)` | The text between two delimiters, once or for every occurrence, optionally keeping the delimiters (`Keep.Left`, `Keep.Right`, `Keep.Both`). Ordinal by default ([Slices relative to the source](#slices-relative-to-the-source)). |
| `Preceding`, `Following` | The source string's text before and after this view ([Slices relative to the source](#slices-relative-to-the-source)). |
| `GetLineIndex()`, `GetLinePosition()` | The zero-based line, and column, a view starts at in its source string, for error messages ([Slices relative to the source](#slices-relative-to-the-source)). |
| `a.Through(b)`, `a.Until(b)`, `a.GapTo(b)`, `TryThrough(...)`, `SharesSourceWith(b)` | The range from one slice to another of the same string ([Slices relative to the source](#slices-relative-to-the-source)). |
| `Stringlet.ReadLines(...)`, `ReadLinesAsync(...)` | Read a file or `TextReader` line by line, as views over shared blocks ([Reading lines](text-io.md#reading-lines)). |
| `Stringlet.TryCreate(memory, out s)`, `Stringlet.Create(memory)` | Turn a `ReadOnlyMemory<char>` back into a view without copying when it is a region of a string ([Interop](#interop)). |
| `StringletDictionary<TValue>` | A dictionary keyed by Stringlet: slice and span lookups without allocating on every target, the speed and hash-flooding protection of `Dictionary<string, T>`, and optional detaching of added keys ([`StringletDictionary`](collections.md#stringletdictionary)). |
| `s.TryParse(out int n)`, `s.ParseInt32()`, … `s.TryParse(out Guid g)`, `s.ParseGuid()` | Parse integers (decimal or hex) and GUIDs with invariant culture, without allocating, on every target including .NET Framework ([Parsing numbers and GUIDs](#parsing-numbers-and-guids)). |
| `EnumerateMatches(regex)`, `EnumerateSplit(regex)`, `Split(regex)`, `regex.IsMatch(s)`, `regex.Count(s)` | Regex matches and splits as views over the same source ([Regular expressions](text-io.md#regular-expressions)). |
| `ToString(Casing)`, `CopyTo(span, Casing)`, `TryCopyTo(span, Casing)` | Change case in the same copy that makes the string or fills the buffer ([Changing case](builders.md#changing-case-casing)). |
| `GetUtf8ByteCount()`, `TryEncodeToUtf8(...)`, `EncodeToUtf8(...)`, `ToUtf8Bytes()` | Encode to UTF-8 without making a string first ([UTF-8 output](builders.md#utf-8-output)). |
| `StringletComparer` | `Ordinal`, `OrdinalIgnoreCase` and culture comparers for Stringlet keys ([Equality and hashing](collections.md#equality-and-hashing)). |
| `StringletPool` | One shared string per distinct value ([String pooling](collections.md#string-pooling-stringletpool)). |
| `StringletBuilder`, `ValueStringletBuilder` | `StringBuilder`'s API with `Stringlet` overloads, referencing long slices instead of copying them ([Builders](builders.md)). |
| Builder `Contains`, `IndexOf`, `LastIndexOf`, `StartsWith`, `EndsWith`, `Equals(value, comparison)` | Search and compare a builder's text without making a string, ordinal or ignoring case ([Searching and comparing a builder](builders.md#searching-and-comparing-a-builder)). |
| Builder `Replace(oldValue, newValue, comparison)` | Replace ignoring case, which `StringBuilder.Replace` can't ([Searching and comparing a builder](builders.md#searching-and-comparing-a-builder)). |
| Extension methods on string-keyed collections | Look up a `Dictionary<string, T>` or `HashSet<string>` by a Stringlet ([Looking up string-keyed collections](collections.md#looking-up-string-keyed-collections)). |

## Slices relative to the source

`Before`, `After`, `BeforeLast` and `AfterLast` return one side of a separator, so they chain where `TrySplitFirst`
needs two `out` variables. They return what `TrySplitFirst` and `TrySplitLast` return as `before` and `after`: when the
separator is missing, `Before` gives the whole view and `After` an empty one. Like `TrySplitFirst`, they accept only
`Ordinal` (the default) and `OrdinalIgnoreCase`. `TryBefore`, `TryAfter`, `TryBeforeLast` and `TryAfterLast` return
the same side in an `out` variable, and whether the separator was found.

```csharp
Stringlet a = "The quick Brown fox";
Stringlet b = a.Substring(4);                                           // "quick Brown fox"
Console.WriteLine(b.Before("brown", StringComparison.OrdinalIgnoreCase).Trim()); // quick
Console.WriteLine(b.Before("brown") == b);                              // True (ordinal: no match)
Console.WriteLine(((Stringlet)"archive.tar.gz").AfterLast('.'));       // gz
Console.WriteLine(((Stringlet)"localhost").TryAfter(':', out Stringlet port)); // False
```

`Left(count)` and `Right(count)` take at most `count` characters from either end, where `Slice` and ranges would throw
past the end. `AsStringlet()` on a `string` starts a chain without a cast.

```csharp
string title = "Stringlet: a zero-copy string view";
Console.WriteLine(title.AsStringlet().Left(9));   // Stringlet
Console.WriteLine(title.AsStringlet().Left(100) == title); // True
Console.WriteLine(title.AsStringlet().Right(4));  // view
```

`Between(left, right)` is the text after the first `left` and before the first `right` after it, and
`EnumerateBetween` gives every such text, left to right. When a delimiter is missing, `Between` gives the empty view at
the end and `TryBetween` returns `false`. Delimiters are matched in order, not balanced: `"[a[b]c]".Between('[', ']')`
is `"a[b"`. Pass `Keep.Left`, `Keep.Right` or `Keep.Both` to include the delimiters in the result.

```csharp
Stringlet line = "The quick brown fox jumped";
Console.WriteLine(line.Between("quick ", "ed"));                        // brown fox jump
Console.WriteLine(line.Between("[", "]").Length);                       // 0
Stringlet header = "Content-Type: text/html; Charset=\"utf-8\"";
Console.WriteLine(header.TryBetween("charset=\"", "\"", StringComparison.OrdinalIgnoreCase, out Stringlet cs) ? cs : "none"); // utf-8
Console.WriteLine(string.Join(",", ((Stringlet)"<a><b><c>").EnumerateBetween('<', '>')));  // a,b,c
Console.WriteLine(((Stringlet)"max(a, b)").Between('(', ')', Keep.Both));  // (a, b)
```

A Stringlet also knows where it sits in its source string, which `Substring` forgets. `Preceding` and `Following`
are the source's text before and after the view, and for two slices of the same string, `a.Through(b)` runs from the
start of `a` to the end of `b`, `a.Until(b)` to the start of `b`, and `a.GapTo(b)` from the end of `a` to the start
of `b`. None of them copy.

```csharp
Stringlet text = "The quick brown fox jumps";
Stringlet quick = text.Slice(4, 5), fox = text.Slice(16, 3);
Console.WriteLine($"[{quick.Preceding}]");     // [The ]
Console.WriteLine(quick.Following.Length);     // 16
Console.WriteLine(quick.Through(fox));         // quick brown fox
Console.WriteLine(quick.GapTo(fox).Trim());    // brown
Console.WriteLine(quick.Following.Through(fox).Length); // 10
```

`GetLinePosition()` gives the zero-based line and column a view starts at, counting `\r\n`, `\r` and `\n` as line
breaks, as `File.ReadLines` does; `GetLineIndex()` gives the line alone. Each call reads the text before the view, so
call them when reporting an error, not for every token.

```csharp
string source = "name = ok\nsize = ten\n";
Stringlet value = ((Stringlet)source).Slice(source.IndexOf("ten", StringComparison.Ordinal), 3);
var (line, column) = value.GetLinePosition();
Console.WriteLine($"line {line + 1}, column {column + 1}: not a number: {value}"); // line 2, column 8: not a number: ten
```

These members depend on where a Stringlet came from, not only on its text, so two equal Stringlets can give different
results:

- **Copies have no surroundings.** `Detach()`, a [`StringletPool`](collections.md#string-pooling-stringletpool) and a
  [`StringletDictionary`](collections.md#stringletdictionary) that detaches keys make new strings, whose `Preceding` and
  `Following` are empty and which are always on line 0.
- **The range methods need the same string object.** Slices of different strings, even with equal text, throw
  `ArgumentException`; slices in the wrong order throw `ArgumentOutOfRangeException`. Lines from
  [`ReadLines`](text-io.md#reading-lines) can come from different block strings, so when you can't be sure, use `TryThrough`,
  `TryUntil` and `TryGapTo`, which return `false` instead, or check `SharesSourceWith` first:

```csharp
Stringlet first = "id=42", second = new string("id=42".ToCharArray());
Console.WriteLine(first.SharesSourceWith(second));            // False
Console.WriteLine(first.TryThrough(second, out Stringlet _)); // False
Console.WriteLine(first.Slice(0, 2).TryGapTo(first.Slice(3), out Stringlet eq) && eq == "="); // True
```

## .NET 11 members on every target

The `String` members added in .NET 11 are available on all targets where their parameter types exist:
`ToUpperOrdinal()`/`ToLowerOrdinal()` and the `char` + `StringComparison` overloads of `IndexOf`, `LastIndexOf`,
`StartsWith` and `EndsWith` everywhere, and the `Rune` overloads (`Contains`, `IndexOf`, `Split`, `Trim`, `Replace`...) on
net6.0 and later. They behave as on .NET 11, including ordinal casing tables on older runtimes.

## Interop

Stringlet converts implicitly to `ReadOnlySpan<char>`, and implements `IFormattable` (and `ISpanFormattable` on
net6.0+, `IUtf8SpanFormattable` on net8.0+; see [UTF-8 output](builders.md#utf-8-output)), so interpolation like `$"{s}"` writes
the characters without creating a string. A `System.Text.Json` converter is included on net6.0+ (a null Stringlet
serializes as `null`).

| BCL call (net6.0+) | Works as |
|---|---|
| `int.Parse(s)`, `double.Parse(s)`, `Guid.Parse(s)`, `Path.GetFileName(s)`, other span-only APIs | Directly, through the span overload |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Compile error (ambiguous); use `s.AsSpan()` |
| `sb.Append($"{s}")`, `$"..."` anywhere | Directly, without allocating for the hole |

On .NET Framework these BCL methods have no span overloads. For parsing, use Stringlet's own
[`TryParse` and `Parse*` members](#parsing-numbers-and-guids), which work on every target; for the rest, pass
`s.ToString()`.

```csharp
Stringlet number = new Stringlet("id:1234", 3, 4);
int id = int.Parse(number, CultureInfo.InvariantCulture);
var sb = new StringBuilder();
sb.Append(number.AsSpan());
sb.Append($" ({number})");
```

The compiler rejects the ambiguous form rather than silently picking the `object` overload, which would copy the
characters through `ToString()`:

```cs
sb.Append(number); // error CS0121: ambiguous between Append(object) and Append(ReadOnlySpan<char>)
```

### From `ReadOnlyMemory<char>`

When a `ReadOnlyMemory<char>` is a region of a string (from `string.AsMemory()`, `Stringlet.AsMemory()` and many
parsers), `Stringlet.TryCreate` gives a view over that same region without copying. It also succeeds for empty memory,
and returns false for other memory, such as memory over a `char[]`. `Stringlet.Create` always works: it is zero-copy
when `TryCreate` is, and copies the characters into a new string otherwise. Memory has no null state, so a null
Stringlet comes back as empty.

```csharp
string line = "GET /index.html HTTP/1.1";
ReadOnlyMemory<char> path = line.AsMemory(4, 11);
Stringlet.TryCreate(path, out Stringlet view);
Console.WriteLine(view); // /index.html
Console.WriteLine(view.Start); // 4 (same string, no copy)
Console.WriteLine(Stringlet.TryCreate(new[] { 'a', 'b' }.AsMemory(), out _)); // False
Console.WriteLine(Stringlet.Create(new[] { 'a', 'b' }.AsMemory())); // ab (copied)
```

A `Microsoft.Extensions.Primitives.StringSegment` converts without a package dependency:
`seg.HasValue ? new Stringlet(seg.Buffer, seg.Offset, seg.Length) : default`. A default segment has a null `Buffer`,
which the constructor rejects; the check maps it to the null state instead.

### Parsing numbers and GUIDs

`int.Parse(s)` works on net6.0 and later, but netstandard2.0 and .NET Framework have no span overloads, so code that
targets them has to write `int.Parse(s.ToString())`. Stringlet's own members parse the view in place, with the same
call on every target:

```csharp
Stringlet line = "id=42;mask=FF;key=c9a646d3-9c61-4cb7-bfcd-ee2522c8f633";
line.TrySplitFirst(';', out Stringlet id, out Stringlet rest);
Console.WriteLine(id.RemovePrefix("id=").TryParse(out int n)); // True
Console.WriteLine(n); // 42
rest.TrySplitFirst(';', out Stringlet mask, out Stringlet key);
Console.WriteLine(mask.RemovePrefix("mask=").ParseByte(NumberStyles.HexNumber)); // 255
Console.WriteLine(key.RemovePrefix("key=").ParseGuid()); // c9a646d3-9c61-4cb7-bfcd-ee2522c8f633
```

- `TryParse(out T)` and `Parse<Type>()` (`ParseByte`, `ParseSByte`, `ParseInt16`, `ParseUInt16`, `ParseInt32`,
  `ParseUInt32`, `ParseInt64`, `ParseUInt64`, `ParseGuid`) for the eight integer types and `Guid`.
- Invariant culture. The integer members take `NumberStyles.Integer` (the default: optional surrounding white space and
  a leading `+` or `-`) or `NumberStyles.HexNumber` (hex digits without sign or `0x`, read as two's complement, so
  `"FF"` as `sbyte` is -1); any other style throws `ArgumentException`. `Guid` takes what `Guid.Parse` takes.
- Results and exception types are the BCL's, edge cases included. On net6.0+ the members call the BCL; on
  netstandard2.0 a port of the runtime's parsing gives modern .NET's results (see [netstandard2.0
  notes](platform-notes.md)).
- No allocation, successful or not (a failing `Parse*` allocates only its exception).
- The `TryParse` overloads differ only by the result type, so write it: `out int n`, not `out var n`.
- Floating point, `decimal`, cultures and other `NumberStyles` flags are not covered: use the BCL (with `s.ToString()`
  on .NET Framework).

Parsing costs the same as the BCL span overloads to within a nanosecond or two, and allocates nothing.
See [Benchmarks](benchmarks.md#parsing-numbers-and-guids) for the numbers.
