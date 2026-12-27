# Builders, casing and UTF-8 output

Assembling text from slices, changing case while copying, and encoding to UTF-8 without an intermediate string.
Back to the [README](../README.md).

## Building strings: `StringletBuilder`

`StringletBuilder` mirrors `System.Text.StringBuilder`, with `Stringlet` overloads beside the `string` ones. Text
longer than 32 characters is *referenced*, not copied: the builder remembers which source and range it came from.
Shorter text, characters and numbers are copied into pooled chunks. `ToString()` allocates the result once and copies
each piece into it, so a builder of long slices does one copy where `StringBuilder` does two.

```csharp
string log = "2026-12-18 10:30:00 [ERROR] Disk full on /var/data, retrying in 5 seconds";
Stringlet message = new Stringlet(log).Substring(28);

var b = new StringletBuilder();
b.Append("error: ").Append(message).Append(" - ").Append(3).Append(" attempts");
b.Append($" at {new Stringlet(log, 11, 8)}");
Console.WriteLine(b.ToString()); // error: Disk full on /var/data, retrying in 5 seconds - 3 attempts at 10:30:00

b.Replace("Disk", "Volume").Insert(0, "[1] ");
Console.WriteLine(b.Length); // 83
```

Everything `StringBuilder` has is there: `Append` for every type, `AppendLine`, `AppendFormat`, `AppendJoin`,
interpolated appends, `Insert`, `Remove`, `Replace`, the indexer, `Length`, `Capacity`, `CopyTo`, `GetChunks`,
`Equals`, and the .NET 11 rune members and `MoveChunks` on every target. Results, exceptions and parameter names
match `StringBuilder`'s (a model-based test checks this against random edit sequences). On top of that:

- `ToStringlet()` and `ToStringlet(start, length)`. A builder holding a single piece returns a view of the original
  source and allocates nothing.
- `Clear()` keeps the pooled buffers, so a builder you reuse settles at zero allocations apart from `ToString`.
  `Dispose()` hands them back to the pool, and the builder still works after it.
- Edits never touch a referenced source: writing into a referenced range copies that part first.

Not mirrored: `Append(char*, int)`, which would need unsafe code (and make embedding consumers enable it). Pass a span
instead.

**Memory retention.** Like a `Stringlet`, a referenced piece keeps its whole source string alive until the builder
is cleared or disposed, or the piece is removed. `ToString()` gives you an independent string. Memory from
`GetChunks()` is valid only until the builder is next modified.

### `ValueStringletBuilder`

A `ref struct` for hot paths. It builds in a buffer you give it, usually `stackalloc`, and moves to pooled arrays if it
outgrows that. It copies everything it's given. A build that fits the buffer allocates only the result string.

```csharp
Stringlet name = new Stringlet("id=customer-42;").Slice(3, 11);

var v = new ValueStringletBuilder(stackalloc char[128]);
try
{
    v.Append(name);
    v.Append(':');
    v.Append(1234.5);
    v.Append($" [{name.Length} chars]");
    Console.WriteLine(v.ToString()); // customer-42:1234.5 [11 chars]
}
finally
{
    v.Dispose();
}
```

It has the same append, insert, remove and replace members, plus `AsSpan()` and `TryCopyTo`. They return `void`
rather than the builder, because chaining on a copy of a struct would lose writes. Don't declare it with `using`: that
makes the variable read-only. Pass it to helpers by `ref`.

### Searching and comparing a builder

Both builders can search and compare their text without making a string first: `Contains`, `IndexOf`, `LastIndexOf`,
`StartsWith`, `EndsWith` and `Equals(value, comparison)`. These are additions; `StringBuilder` has none of them. They are
ordinal by default, unlike `string.IndexOf(string)`, and take `StringComparison.Ordinal` or `OrdinalIgnoreCase`. `Replace`
also takes a comparison, to replace ignoring case. To remove text, replace it with `""`.

```csharp
var header = new StringletBuilder().Append("Content-Type: ").Append("TEXT/plain");
Console.WriteLine(header.IndexOf("text/plain", StringComparison.OrdinalIgnoreCase)); // 14
Console.WriteLine(header.StartsWith("content-type", StringComparison.OrdinalIgnoreCase)); // True
header.Replace("text/", "", StringComparison.OrdinalIgnoreCase);
Console.WriteLine(header); // Content-Type: plain
```

`StringletBuilder` searches a segment in place when the text it needs lies in one segment. Otherwise it copies the
text into a pooled buffer first, which costs a pass over the text but doesn't allocate. For repeated searches over a
large builder made of many pieces, call `ToString()` once and search the string.

### Which builder?

- **`StringletBuilder`** when you assemble text from slices of larger strings (parsing, templating, rewriting files),
  when the result is long, or when you reuse one builder for many results.
- **`ValueStringletBuilder`** for short results built in one method, such as formatting a key or a log line, where
  even one builder object is too many.
- **`StringBuilder`** is still fine when most of what you append is short text or numbers. For that mix the builders
  perform about the same.

Without reuse, `StringletBuilder` allocates about half of what `StringBuilder` does, and is up to twice as fast for long
slices. For many very short pieces it is on par or slightly slower. See [Benchmarks](benchmarks.md#builders) for the numbers.

## Changing case: `Casing`

`ToUpperInvariant()` and friends return a `Stringlet`. When you want a `string` or want the text in a builder, pass a
`Casing` where the text is copied instead, and the conversion happens in that same copy:

```csharp
Stringlet line = new Stringlet("  Content-Type: text/html  ").Trim();
Stringlet name = line.Substring(0, 12);
Console.WriteLine(name.ToString(Casing.LowerInvariant)); // content-type

Span<char> buffer = stackalloc char[32];
name.CopyTo(buffer, Casing.UpperAscii);
Console.WriteLine(buffer.Slice(0, name.Length).ToString()); // CONTENT-TYPE

var b = new StringletBuilder();
b.Append(name, Casing.LowerInvariant).Append(": ").Append(line.Substring(14), Casing.UpperInvariant);
Console.WriteLine(b.ToString()); // content-type: TEXT/HTML
```

- `ToString(Casing)` allocates the result once. It returns the original string, allocating nothing, when the view
  covers the whole string and is already in that case.
- `CopyTo(Span<char>, Casing)` and `TryCopyTo(Span<char>, Casing)` convert into your buffer and allocate nothing.
- Both builders have `Append(value, Casing)` and `Insert(index, value, Casing)` for `string` and `Stringlet`. The
  text is converted as it is copied in, so no intermediate string is made.

| Value | Converts like |
|---|---|
| `Unchanged` | no conversion (the default) |
| `Upper`, `Lower` | `ToUpper()`/`ToLower()` with the current culture, read at the call |
| `UpperInvariant`, `LowerInvariant` | `ToUpperInvariant()`/`ToLowerInvariant()` |
| `UpperAscii`, `LowerAscii` | ASCII letters only; every other character is copied as is |

`Upper` and `Lower` follow the current culture (in Turkish, `"i"` uppercases to `"İ"`); use the invariant or ASCII
values for identifiers, keys and protocol text. A builder copies text appended with a casing other than `Unchanged`
rather than referencing it, since its characters differ from the source's.

`string.ToUpperInvariant()` stays ahead when you start from a whole string of ASCII text. `ToString(Casing)` beats the
two-step `ToUpperInvariant().ToString()` from a few hundred characters up, and the ASCII casings are several times
faster on text with non-ASCII letters. See [Benchmarks](benchmarks.md#casing) for the numbers.

## UTF-8 output

Turn a Stringlet, or a builder's text, into UTF-8 bytes without making a string first:

```csharp
Stringlet word = new Stringlet("un café noir", 3, 4);
int count = word.GetUtf8ByteCount();                // 5
byte[] bytes = word.ToUtf8Bytes();                  // 63 61 66 C3 A9

Span<byte> buffer = stackalloc byte[64];
if (word.TryEncodeToUtf8(buffer, out int written)) { /* buffer[..written] */ }

System.Text.Unicode.Utf8.TryWrite(buffer, $"[{word}]", out written); // .NET 8+: encoded straight into the bytes
```

- `GetUtf8ByteCount()`, `TryEncodeToUtf8(Span<byte>, out int)`, `EncodeToUtf8(Span<byte>)` and `ToUtf8Bytes()` are
  on `Stringlet`, `StringletBuilder` and `ValueStringletBuilder`, on every target.
- The bytes are always the ones `Encoding.UTF8` produces. An unpaired surrogate (half of an emoji, say, left by a
  slice) becomes U+FFFD, `EF BF BD`. A builder encodes its text as a whole, so a surrogate pair split across two
  appends still encodes as one character.
- `TryEncodeToUtf8` leaves the buffer untouched when it is too short; `EncodeToUtf8` throws `ArgumentException`.
- `ToUtf8Bytes()` allocates only the result, sized exactly. The other members allocate nothing, and a
  `StringletBuilder` never builds its string to encode it.
- On .NET 8 and later, Stringlet implements `IUtf8SpanFormattable`, so `Utf8.TryWrite` and other UTF-8 formatters
  take it directly. As with `ISpanFormattable`, a format string is ignored.

On net6.0 and later, `Encoding.UTF8.GetBytes(s.AsSpan(), buffer)` already works; these members add the same on
netstandard2.0 (where `Encoding` has no span overloads), builders, `Utf8.TryWrite`, and exactly sized arrays.

`ToUtf8Bytes()` is as fast as or faster than encoding `ToString()` and allocates less, and `TryEncodeToUtf8` is within a
few nanoseconds of calling `Encoding.UTF8` on the span. See [Benchmarks](benchmarks.md#utf-8-output) for the numbers.
