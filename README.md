# Stringlet

**A zero-copy string view with the `System.String` API.** `Stringlet` is a 16-byte `readonly struct` holding a string
reference, a start index and a length. `Substring`, `Split`, `Trim` and friends return new views over the *same*
string instead of copying characters, so changing `string` to `Stringlet` in text-heavy code mostly still compiles
and allocates far less.

Unlike `ReadOnlySpan<char>`, a `Stringlet` can live in fields, collections, dictionary keys, async methods and LINQ.

```
dotnet add package Stringlets
```

Targets `netstandard2.0`, `net6.0`, `net8.0`, `net10.0` and `net11.0`.

## Contents

- [Quick start](#quick-start)
- [Migrating from `string`](#migrating-from-string)
  - [Members that create new text](#members-that-create-new-text)
  - [Additions beyond `System.String`](#additions-beyond-systemstring)
  - [.NET 11 members on every target](#net-11-members-on-every-target)
- [Null semantics](#null-semantics)
- [Equality, hashing and dictionaries](#equality-hashing-and-dictionaries)
- [Memory retention and `Detach`](#memory-retention-and-detach)
- [Interop](#interop)
- [Analyzer](#analyzer)
- [Embedding Stringlet in your library](#embedding-stringlet-in-your-library)
- [netstandard2.0 notes](#netstandard20-notes)
- [Benchmarks](#benchmarks)
- [License](#license)

## Quick start

This example parses an HTTP request line the way you would with `string`, but every piece is a view into
the original text, so nothing is copied until `ToString()` is called:

```csharp
string request = "GET /api/orders/42?expand=items&currency=EUR HTTP/1.1";
Stringlet line = request;  // implicit conversion, no copy

// Same method names as string, but each returns a Stringlet view, not a new string.
var method = line.Substring(0, line.IndexOf(' '));       // Stringlet "GET"
var target = line.Substring(method.Length + 1,
                            line.LastIndexOf(' ') - method.Length - 1);

// Slicing a slice still points into `request`.
int q = target.IndexOf('?');
var path = target.Substring(0, q);                        // Stringlet "/api/orders/42"
var query = target.Substring(q + 1);                      // Stringlet "expand=items&currency=EUR"
var orderId = path.Substring(path.LastIndexOf('/') + 1); // Stringlet "42"

// Compare against strings in place (ordinal).
Console.WriteLine(method == "GET");          // True
Console.WriteLine(path.StartsWith("/api/")); // True

// Converts to ReadOnlySpan<char>, so span APIs take it directly.
Console.WriteLine(int.Parse(orderId) + 1);   // 43

// EnumerateSplit: yields slices one at a time, no array.
foreach (var pair in query.EnumerateSplit('&'))           // each pair is a Stringlet
{
    int eq = pair.IndexOf('=');
    if (pair.Substring(0, eq) == "currency")
        Console.WriteLine(pair.Substring(eq + 1)); // EUR
}

// Nothing was copied: same string object, "42" starts at index 16.
Console.WriteLine(ReferenceEquals(orderId.OriginalString, request)); // True
Console.WriteLine(orderId.Start);                                    // 16

// ToString() is the only copy, and only of the slice's 2 characters.
string id = orderId.ToString();
```

The `Stringlets` namespace is imported automatically (C# 10+). To turn that off, set
`<StringletImplicitUsing>false</StringletImplicitUsing>` in your project.

## Migrating from `string`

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

What changes when you switch:

| You wrote | With Stringlet |
|---|---|
| `string s = stringlet;` | Conversion to `string` is explicit, because it may allocate: `(string)s` or `s.ToString()`. |
| `s ?? "default"` | `Stringlet` is a struct; use `s.IsNull ? "default" : s`. |
| `switch (s) { case "a": ... }` | Switch on the span: `switch (s.AsSpan()) { case "a": ... }`. |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Ambiguous between the `object` and `ReadOnlySpan<char>` overloads; write `s.AsSpan()`. The bundled code fix does it for you (see [Analyzer](#analyzer)). |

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

### Members that create new text

Members that must produce new characters (`Replace`, `ToUpper`, `Insert`, `PadLeft`, `Concat`, `Join`, `Format`...)
return a `Stringlet` over a newly created string, and return the original view unchanged when there is nothing to
do (for example `Replace` with no match), so no-op calls never allocate.

### Additions beyond `System.String`

| Member | Purpose |
|---|---|
| `OriginalString`, `Start`, `IsWholeString` | Inspect the underlying string and where the view sits in it. |
| `IsNull` | `default(Stringlet)` is a distinct null state, like a null `string`. |
| `Slice(start, length)`, ranges `s[1..^1]` | Zero-copy slicing. |
| `AsSpan()`, `AsMemory()` | Hand the characters to span-based APIs. |
| `EnumerateSplit(...)`, `EnumerateLines()` | Allocation-free streaming versions of `Split` and line splitting. |
| `Detach()`, `Detach(threshold)` | Copy a small view out of a large string so the large one can be collected. |

### .NET 11 members on every target

The `String` members added in .NET 11 are available on all targets where their parameter types exist:
`ToUpperOrdinal()`/`ToLowerOrdinal()` and the `char` + `StringComparison` overloads of `IndexOf`, `LastIndexOf`,
`StartsWith` and `EndsWith` everywhere, and the `Rune` overloads (`Contains`, `IndexOf`, `Split`, `Trim`, `Replace`...) on
net6.0 and later. They behave as on .NET 11, including ordinal casing tables on older runtimes.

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

## Equality, hashing and dictionaries

Equality (`==`, `Equals`) is ordinal on content, so views over different strings with the same characters are equal.
`GetHashCode()` returns exactly `string.GetHashCode()` for the same characters on every runtime, so a Stringlet and
a string with the same text land in the same hash bucket. `StringletComparer` offers the familiar `Ordinal`,
`OrdinalIgnoreCase` and culture comparers.

```csharp
var counts = new Dictionary<Stringlet, int>(StringletComparer.OrdinalIgnoreCase);
foreach (Stringlet word in "the cat and The hat".Split(' ')) counts[word] = counts.GetValueOrDefault(word) + 1;
Console.WriteLine(counts["THE"]); // 2
```

On .NET 9 and later the comparers also support alternate lookup, so you can look up a `Dictionary<Stringlet, T>`
with a `string` or `ReadOnlySpan<char>` key without creating a Stringlet.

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

In the debugger a Stringlet shows how much of its source it uses. For `needle` above that is
`"needle" (6 of 1,000,006 chars from source)`, a quick hint that it may be worth detaching. Numbers use
your current culture's digit grouping.

## Interop

Stringlet converts implicitly to `ReadOnlySpan<char>`, and implements `IFormattable` (and `ISpanFormattable` on
net6.0+), so interpolation like `$"{s}"` writes the characters without creating a string. A `System.Text.Json`
converter is included on net6.0+ (a null Stringlet serializes as `null`).

| BCL call (net6.0+) | Works as |
|---|---|
| `int.Parse(s)`, `double.Parse(s)`, `Guid.Parse(s)`, `Path.GetFileName(s)`, other span-only APIs | Directly, through the span overload |
| `sb.Append(s)`, `writer.Write(s)`, `Console.Write(s)`, `string.Concat(s, t)` | Compile error (ambiguous); use `s.AsSpan()` |
| `sb.Append($"{s}")`, `$"..."` anywhere | Directly, without allocating for the hole |

On .NET Framework these BCL methods have no span overloads; pass `s.ToString()`.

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

## Analyzer

The package includes a Roslyn analyzer and code fix:

- **Code fix for CS0121:** on an ambiguous call like the one above, the light bulb offers
  *Pass the Stringlet as a span (.AsSpan())*.
- **`STRINGLET001` (warning):** a Stringlet is boxed into an `object` parameter even though the method has a
  `ReadOnlySpan<char>` overload at that position (for example when the span overload has extra optional parameters).
  The same fix applies.

## Embedding Stringlet in your library

If you publish a library, you may want Stringlet's zero-copy slicing inside it without your users getting an extra
package dependency or seeing `Stringlet` in your API. The **Stringlets.Embedded** package does that: it compiles the
Stringlet source into *your* assembly as `internal` types, at build time.

### Step by step

Using a small CSV library, `MyCsv`, as the example:

1. **Add the package.** `dotnet add package Stringlets.Embedded` writes the reference below. Keep `PrivateAssets="all"`
   if you type it by hand: without it, packages built from your project would depend on Stringlets.Embedded (the build
   warns with STRINGLET104).

   ```xml
   <PackageReference Include="Stringlets.Embedded" Version="x.y.z" PrivateAssets="all" />
   ```

2. **On netstandard2.0 or .NET Framework, reference `System.Memory` yourself** (and `System.ValueTuple` on .NET
   Framework 4.6.x). The embedded code needs spans from it, and because *you* reference it, your package lists it as a
   dependency so your users get it too. Stringlets.Embedded deliberately doesn't pull it in for you, because a hidden
   reference would leave your users without it at run time.
3. **Use C# 13 or later.** netstandard2.0 and .NET Framework projects default to C# 7.3; set `<LangVersion>13</LangVersion>`
   (or `latest`). Any .NET 8 SDK or Visual Studio 17.8 or later can compile it, whatever you target.
4. **Choose the namespace (recommended).** By default the types go into your project's root namespace, which already
   avoids clashes. Setting it explicitly is better, to a namespace your library owns that says what it is, such as
   `MyCsv.Internal`:
   - it can't collide with a `Stringlet` type of your own, or with another library that also embeds Stringlet and shares
     internals with yours (`InternalsVisibleTo`);
   - it keeps the embedded copy visibly apart from the public `Stringlets` package if one of your projects uses that too;
   - it makes the origin of the type obvious to anyone reading your code, and stays put if you rename your root namespace.

   The namespace is imported for you with a global using, so your code just writes `Stringlet`.
5. **Use it internally,** and keep `string`, `ReadOnlySpan<char>` or `ReadOnlyMemory<char>` in your public API.
6. **Pack as usual.** Your package depends only on what you referenced (here `System.Memory`), and its public API
   contains only your own types.

The resulting project file:

<!-- embedded-sample: MyCsv/MyCsv.csproj -->
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <LangVersion>13</LangVersion>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <RootNamespace>MyCsv</RootNamespace>
    <StringletNamespace>MyCsv.Internal</StringletNamespace>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Stringlets.Embedded" Version="x.y.z" PrivateAssets="all" />
    <PackageReference Include="System.Memory" Version="4.6.3" />
  </ItemGroup>

</Project>
```

And the code, which uses `Stringlet` without exposing it:

<!-- embedded-sample: MyCsv/CsvParser.cs -->
```cs
using System.Collections.Generic;

namespace MyCsv;

/// <summary>A tiny CSV parser whose public API only uses string; Stringlet stays an internal detail.</summary>
public static class CsvParser
{
    public static string[] ParseLine(string line)
    {
        var fields = new List<string>();
        foreach (Stringlet field in new Stringlet(line).EnumerateSplit(','))
        {
            fields.Add(field.Trim().ToString());
        }

        return fields.ToArray();
    }
}
```

This exact library is built, packed and used by a test application in the repository's integration tests, which also
check that the application can't see `MyCsv.Internal.Stringlet` and can use the public `Stringlets` package alongside it.

### Settings

| MSBuild property | Default | Meaning |
|---|---|---|
| `StringletNamespace` | the project's `RootNamespace` (else `Stringlets`) | Namespace of the embedded types. |
| `StringletAccessibility` | `internal` | `internal`, or `public` to make the embedded types part of your public API. |
| `StringletEmbedPolyfills` | `true` | `false` skips the attribute polyfills the embedded code needs on older targets, if you supply your own (for example via PolySharp). Polyfills your target or your own code already has are skipped automatically. |
| `StringletImplicitUsing` | `true` | `false` turns off the global using for the embedded namespace. |

### Build messages

| Code | Meaning |
|---|---|
| STRINGLET100 | `StringletAccessibility` isn't `internal` or `public`. |
| STRINGLET101 | `StringletNamespace` isn't a valid namespace. |
| STRINGLET102 | The project's C# version is older than 13. |
| STRINGLET103 | A required package is missing: `System.Memory`, or `System.ValueTuple` on .NET Framework 4.6.x. |
| STRINGLET104 (warning) | The package reference lacks `PrivateAssets="all"`. |

When one of the errors applies, no Stringlet source is added, so you see that one message rather than many.

### Good to know

- The embedded copy behaves exactly like the package: the repository runs the whole test suite against it on
  .NET Framework 4.8, .NET 8 and .NET 10. The analyzer and `.AsSpan()` code fix come along and work under your namespace.
- It adds about 70 KB to your assembly. Trimming removes unused members in apps that trim.
- Use either `Stringlets` or `Stringlets.Embedded` in a given project, not both.
- Supported targets: netstandard2.0 and 2.1, .NET Framework 4.6.2 and later, .NET 6 and later.

### Alternative: merge the compiled DLL

If you'd rather not compile source into your project, reference the `Stringlets` package with `PrivateAssets="all"` and
merge `Stringlets.dll` into your assembly after build with [ILRepack](https://github.com/gluck/il-repack) and its
`/internalize` option, which makes the merged types internal. This is a third-party post-build step: it can't rename the
namespace, and you need to check that debugging symbols and SourceLink still work for your setup.

## netstandard2.0 notes

- Ordinal operations never allocate on any target.
- On netstandard2.0, culture-sensitive and `OrdinalIgnoreCase` operations on a partial view, and all string `LastIndexOf`
  overloads, create a temporary string and call the runtime's own `string` method. This keeps results identical to
  the running runtime, .NET Framework included.
- `GetHashCode()` still equals `string.GetHashCode()`. On .NET Core runtimes it binds the runtime's span hash. On .NET
  Framework it uses a port of the framework's default (non-randomized) hash, checked against the runtime at startup,
  and falls back to hashing a temporary string if the check fails (for example with randomized string hashing enabled).

## Benchmarks

The same code with only the type names changed (`string` → `Stringlet`), plus a third column written with Stringlet's
streaming enumerators. The two "identical code" files are kept in sync by a test.

**Word frequency over *Moby-Dick*** (1.2 MB, split into lines and words, trimmed, counted case-insensitively)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 40.1 ms | 15.12 MB |
| `Stringlet` (same code) | 24.6 ms (0.61×) | 6.42 MB (0.42×) |
| `Stringlet` with `EnumerateSplit` | 17.3 ms (0.43×) | 2.40 MB (0.16×) |

**CSV totals by city** (100k rows, `Split` per row, `decimal.Parse` of one field)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 52.8 ms | 36.69 MB |
| `Stringlet` (same code) | 24.4 ms (0.46×) | 11.45 MB (0.31×) |
| `Stringlet` with `EnumerateSplit` | 15.7 ms (0.30×) | 1.4 KB |

**Log filtering** (200k lines, count `[ERROR]` lines per component)

| Code | Time | Allocated |
|---|---:|---:|
| `string` | 75.4 ms | 39.21 MB |
| `Stringlet` (same code) | 10.0 ms (0.13×) | 3.05 MB (0.08×) |
| `Stringlet` with `EnumerateLines` | 7.0 ms (0.09×) | 544 B |

The remaining `Stringlet` allocations are the arrays `Split` returns and the dictionaries themselves.

<details><summary>Environment</summary>

BenchmarkDotNet 0.15.8, Windows 11, AMD Ryzen 7 2700X, .NET 10.0.16 (x64 RyuJIT). Source:
[`benchmarks/Stringlet.Benchmarks`](benchmarks/Stringlet.Benchmarks).

</details>

Run them yourself:

```
cd benchmarks/Stringlet.Benchmarks
dotnet run -c Release -f net10.0 -- --filter "*"
```

BenchmarkDotNet 0.15.8 does not yet recognize .NET 11; on `-f net11.0` add `--inProcess`.

## License

MIT. The benchmark text *Moby-Dick* (Herman Melville, 1851) is in the public domain.
