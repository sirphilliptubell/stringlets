# Embedding Stringlet in your library

Back to the [README](../README.md).

If you publish a library, you may want Stringlet's zero-copy slicing inside it without your users getting an extra
package dependency or seeing `Stringlet` in your API. The **Stringlets.Embedded** package does that: it compiles the
Stringlet source into *your* assembly as `internal` types, at build time.

## Step by step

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

## Settings

| MSBuild property | Default | Meaning |
|---|---|---|
| `StringletNamespace` | the project's `RootNamespace` (else `Stringlets`) | Namespace of the embedded types. |
| `StringletAccessibility` | `internal` | `internal`, or `public` to make the embedded types part of your public API. |
| `StringletEmbedPolyfills` | `true` | `false` skips the attribute polyfills the embedded code needs on older targets, if you supply your own (for example via PolySharp). Polyfills your target or your own code already has are skipped automatically. |
| `StringletImplicitUsing` | `true` | `false` turns off the global using for the embedded namespace. |
| `StringletAllowUnsafe` | `false` | `true` compiles the faster paths that use unsafe code, as the `Stringlets` package does. Your project must also set `AllowUnsafeBlocks` to `true`. |

### Faster paths with unsafe code

By default the embedded code needs no unsafe code, so embedding Stringlet never makes your project allow it. The
`Stringlets` package always builds with the faster paths. To get them embedded too, opt in:

```xml
<PropertyGroup>
  <StringletAllowUnsafe>true</StringletAllowUnsafe>
  <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
</PropertyGroup>
```

This defines the `STRINGLET_UNSAFE` symbol for your project. Behavior is the same either way; the repository runs the
whole test suite against both builds.

**What you gain.** Two unsafe paths today:

- `[SkipLocalsInit]` on the embedded methods whose stack buffers measured faster without zeroing (`Replace` and
  `Split`), on .NET 5 and later. Those buffers are filled before they are read.
- On .NET Framework (netstandard2.0 builds running there), `Join`, `Concat` of two views, `Remove`, `Insert` and
  `Replace(string, string)` copy with `Buffer.MemoryCopy` instead of a portable span copy, which is a managed loop on .NET Framework, the
  ASCII check of `IsNormalized` and `Normalize` reads eight or sixteen characters at a time, and `ToString(Casing)`, invariant and
  ordinal casing convert ASCII text four characters at a time instead of one at a time (casing by a culture
  reads its other characters from tables of the culture's own casing, and ordinal casing converts other characters from the string too), and `GetLinePosition` and `GetLineIndex` count lines from the string, up to eight
  characters at a time, instead of through a portable span, and `IsNullOrWhiteSpace` tests ASCII white space without a
  call per character. `EncodeToUtf8`, `TryEncodeToUtf8`, `ToUtf8Bytes` and `GetUtf8ByteCount` of a view read the string itself, ASCII up to eight characters at a
  time, and so do the builders. `Split` to an array without options finds the separators in the string
  itself, in longer text after counting them in vectors, `EnumerateSplit` does at any length, `Between` and `EnumerateBetween` find their delimiters in it, and `Replace(char, char)` replaces four characters at a time.
  `PadLeft` and `PadRight` copy and fill the new string directly, and
  `Compare` with `OrdinalIgnoreCase` compares ASCII text four characters at a time.
  `IndexOf` and `Contains` for text, and `IndexOfAny` and `LastIndexOfAny` for up to three characters, search the string itself, four characters at a time.
  `CompareOrdinal`, `Compare` with `Ordinal`, `Equals` and `==` compare up to about 256 characters eight at a time.

| Member | .NET Framework 4.8 | .NET 8 | .NET 10 |
|---|---|---|---|
| `EnumerateLines` | 1.3-1.7 times as fast (37 against 49 ns at 8 characters, 813 against 1287 at 256), up to 2.5 times on long lines | no change | no change |
| `ReplaceLineEndings` | about twice as fast at 8 characters (34 against 61 ns), 3.5 times at 32 (136 against 475), 3.2 times at 256 (1012 against 3238) | no change | no change |
| `Join` of four views | about three times as fast (52-60 against 160-164 ns at 8 and 32 characters) | no change | no change |
| `Concat` of two views | about 2.5-3 times as fast (33-42 against 101-107 ns at 8 and 32 characters) | no change | no change |
| `IsNormalized`, `Normalize` of ASCII text | about 8 times as fast at 256 characters (17 and 18 against 150-151 ns) | no change | no change |
| `ToString(Casing)`, invariant or ASCII casing of ASCII text | 4-12 times as fast (32 against 139-141 ns at 8, 144-148 against 1769-1881 at 256) | no change | no change |
| `CopyTo`, `TryCopyTo` and the builders' `Append` with a `Casing` | 2-4 times as fast at 32 characters (89 against 300 ns), 3 times or more at 256 (110-151 against 427-1937), 3-12 ns slower for a single character | no change | no change |
| `ToString(Casing)`, other casing | about 2 times as fast at 8 characters, 8 or more from 256 (80 against 180 ns at 8, 170 against 1925 at 256) | no change | no change |
| `IsNormalized`, `Normalize` in form C, Latin text with accents | 5-20 times as fast (10 against 64 ns at 8, 35 against 283 at 256) | no change | no change |
| `IsNormalized`, `Normalize` in form C, letters with combining marks | 3-19 and 2-8 times as fast (19 and 62 against 83 and 162 ns at 8, 31 and 119-150 against 564-584 and 1063-1085 at 256) | no change | no change |
| `Split` at characters or white-space with a count, or without empty pieces | 2-4 times as fast up to 32 characters (56 against 132 ns at 8); a count also in longer text (33 against 689 at 256 for up to 16 pieces) | no change | no change |
| `Split` at two or three characters without empty pieces | 1.3-2.8 times as fast again as the row above (137 against 211 ns for 32 characters of words, 4380 against 9953 at 2000); up to 1.3 times slower in text without a separator; at one character 1.4-1.9 times from 48 to 191 characters | no change | no change |
| `Split(string, RemoveEmptyEntries)` below 72 characters | 1.3-4.7 times as fast (27 against 122 ns at 8 characters, 92 against 186 at 32) | no change | no change |
| `Split(string[], StringSplitOptions.None)` | 3-8 times as fast (82 against 497 ns for "ab, cd; ", 1174 against 6352 at 256) | no change | no change |
| `Concat` of an array of views, `Join` of a list | 1.5-4 times as fast up to 20 characters a view (`Concat` of five of 3 characters 49 against 149 ns) | no change | no change |
| `Replace` with `OrdinalIgnoreCase`, ASCII text | 2.5-6 times as fast when something matches (149 against 403 ns at 8, 765 against 3386 at 256) | no change | no change |
| `ToUpperInvariant`, `ToLowerInvariant` | about 2.5-5 times as fast (36-48 against 96-101 ns at 8, 128-143 against 457-677 at 256) | no change | no change |
| `ToUpper`, `ToLower` | about 2-3.5 times as fast (54-66 against 126-132 ns at 8, 146-163 against 541-616 at 256); 3-8% slower to upper-case more than about 300 characters of an alphabet past Latin-1 | no change | no change |
| `ToUpperOrdinal`, `ToLowerOrdinal` | about 2.5-5 times as fast (40-42 against 98-110 ns at 8, 191-200 against 971-1097 at 256) | no change | no change |
| `Concat` of three and four views | three to four times as fast (41-51 against 126-173 ns up to 80 characters), and four views no longer allocate an array | no change | no change |
| `Remove`, `Insert` | `Remove` about 3.5 times as fast (24-26 against 91-95 ns at 8 and 32), `Insert` about 3 times (37-45 against 125-129) | no change | no change |
| `Replace(string, string)` | twice as fast at 32 characters (136 against 262 ns), and about half the time at 256 (787 against 1522-1527) | about 5% faster (508-523 against 536-544 ns) | about 5% faster (500-513 against 530-536 ns) |
| `StartsWith` and `EndsWith`, ordinal | about 5-10% faster up to 32 characters, 1.5 times as fast at 256 (21 against 32 ns) | no change | no change |
| `StartsWith` and `EndsWith` with `OrdinalIgnoreCase` | 1.3-1.6 times as fast (24 against 35-39 ns at 8 characters, 87 against 115 at 256), and no copies of non-ASCII text | no change | no change |
| `Equals` and `==` (ordinal) | about 20% faster (8.6 against 11 ns at 8 characters, 25 against 31 at 256), twice as fast from 48 to 128 | no change | no change |
| `Compare` with `Ordinal` | about twice as fast up to 32 characters (16-20 against 31-35 ns), 20% faster at 256 | no change | no change |
| `Compare` and `CompareTo` by culture, part of a string | about 20 ns less (102 against 125 ns at 8 characters, 310 against 399 at 256), and no copies; this doesn't need the symbol | no change | no change |
| `IndexOfAny`, `LastIndexOfAny` for one to three characters | about 1.6 and 2.4 times as fast at 8 characters (11 against 17.5 ns, 12 against 30), 1.8 times at 32 (21-23 against 38-40) | no change | no change |
| `IndexOf` and `Contains` for text, ordinal | about 1.4 times as fast up to 256 characters (22-23 against 31-34 ns at 8, 73 against 100 at 256), and three times at 2000 | no change | no change |
| `IndexOf` and `Contains` with `OrdinalIgnoreCase`, ASCII text | 3.3 times as fast at 8 characters (28 against 93 ns), about 3 times at 32 (37 against 108), twice at 256 (74 against 160) | no change | no change |
| `IndexOf`, `LastIndexOf` and `Contains` with `OrdinalIgnoreCase`, accented text | 3 times as fast at 8 and 32 characters (30 against 85 ns, 40 against 121), 8 times at 256 (66 against 545) | no change | no change |
| `GetHashCode` | level up to 8 characters, about 1.3-1.4 times as fast from 32 (20 against 26 ns at 32, 128 against 178 at 256) | no change | no change |
| `CopyTo` over a span | 20-30% faster (22 against 30 ns at 8 characters, 31 against 44 at 256) | no change | no change |
| `CompareOrdinal` | about the same up to 32 characters, 1.6 times as fast at 256 (37 against 58) | no change | no change |
| `Equals` with `OrdinalIgnoreCase`, accented text | 3 times as fast at 8 and 32 characters (27 against 72 ns, 38 against 126), 4.6 times at 256 (157 against 726) | no change | no change |
| `Compare` with `OrdinalIgnoreCase`, ASCII text | almost twice as fast at 8 characters (22 against 42 ns), 40% faster at 32 (35 against 57), 23% at 256 (165 against 212) | no change | no change |
| `PadLeft`, `PadRight` | about 3 times as fast at 8 and 32 characters (25-31 against 71-89 ns), twice at 256 (50-54 against 112-121) | no change | no change |
| `Replace(char, char)` | twice as fast at 8 characters (9 against 19 ns), about 4 times at 32 and 256 (35-36 against 157-158, 170-194 against 712-719) | no change | no change |
| `GetLinePosition`, `GetLineIndex` | `GetLinePosition` about 2.9 times as fast at 32 characters (22 against 63.5 ns), 2.2 times at 256 (142 against 309-319); `GetLineIndex` about twice as fast (18 against 38-39 ns at 32, 134 against 288 at 256) | no change | no change |
| `IsNullOrWhiteSpace` | twice as fast at 8 characters (11 against 23 ns), about 4 times at 256 (150 against 605-615) | no change | no change |
| `EncodeToUtf8`, `TryEncodeToUtf8` of a view | about twice as fast at 8 characters (29 against 54 ns), 3.5 times at 32 (31 against 109), 7 times at 256 (78 against 569) | no change | no change |
| `ToUtf8Bytes`, `GetUtf8ByteCount` of a view | `ToUtf8Bytes` more than twice as fast at 8 characters (17 against 40 ns), 3.5 times at 32 (22 against 78), almost 4 times at 256 (98-107 against 381); `GetUtf8ByteCount` 3 times at 32 (9 against 28), 5 times at 256 (30 against 148) | no change | no change |
| `ToUtf8Bytes`, `EncodeToUtf8` of a builder | `StringletBuilder` 2-6 times as fast in long text (1578-3016 against 8837-12580 ns for 4000 ASCII characters), 10-20 ns slower for 1 to 4 characters | no change | no change |
| `Split` to an array by a character, two or three characters or a string, below 72 characters (86 for a string) | 4-6 times as fast at 8 characters (19-32 against 91-142 ns), 1.7-3 times at 32 (67-136 against 188-400) | no change | no change |
| `Split` to an array by one to three characters, in longer text | 1.5-2.5 times as fast (about 210 against 370-520 ns for 72 characters of words, 670 against 860-1350 at 256), and 2-6 times without a separator | no change | no change |
| `Split` to an array by a string of two different characters, in longer text | about 2.3 times as fast (180 against 426 ns for 72 characters of words, 495 against 1059 at 256) | no change | no change |
| `Between` and `EnumerateBetween` | 1.4-2 times as fast at 8 characters (16-57 against 31-94 ns, enumerated 63-118 against 90-165), enumerated 1.6-1.9 times at 256 | no change | no change |
| `EnumerateSplit` by a character, two or three characters or a string | about 1.5-2.4 times as fast (63-73 against 96-115 ns at 8 characters, 640-745 against 1050-1792 at 256) | no change | no change |
| `TrySplitLast`, `BeforeLast` and `AfterLast` by a string, below 30 characters | 1.4-1.9 times as fast (23 against 42 ns at 8 characters) | no change | no change |
| `Split` to an array, casing of non-ASCII text | no change except the row above | no measurable change | no measurable change |

These come from quick benchmark runs on one machine (x64 with AVX2, Windows), two rounds each. Later releases may add
more paths behind the same setting; each is kept only if a benchmark shows it faster than the safe path, and it is
listed here.

**What it costs.** `AllowUnsafeBlocks` applies to your whole project, not just the embedded code:

- Your own code may then use `unsafe` blocks and pointers too, and the compiler won't stop someone adding them. If
  your team relies on the build to keep unsafe code out, you lose that check.
- The assembly is compiled as unverifiable code. That matters only where verifiable code is required, such as
  partial-trust hosts on .NET Framework.
- Some organizations' build or security policies forbid `AllowUnsafeBlocks`, or ask for a review when it is set.

The embedded unsafe paths themselves stay memory-safe: they read only what they have written, and a view that one
thread reads while another reassigns it still can't read outside its string (`AsSpan()` keeps its bounds check).
`[SkipLocalsInit]` goes on embedded code only, never on your own code.

If you don't need the last few percent, leave the setting off. If you can take a package dependency, the `Stringlets`
package has these paths without any setting in your project.

## Build messages

| Code | Meaning |
|---|---|
| STRINGLET100 | `StringletAccessibility` isn't `internal` or `public`. |
| STRINGLET101 | `StringletNamespace` isn't a valid namespace. |
| STRINGLET102 | The project's C# version is older than 13. |
| STRINGLET103 | A required package is missing: `System.Memory`, or `System.ValueTuple` on .NET Framework 4.6.x. |
| STRINGLET104 (warning) | The package reference lacks `PrivateAssets="all"`. |
| STRINGLET105 | `StringletAllowUnsafe` is `true`, but `AllowUnsafeBlocks` isn't. |

When one of the errors applies, no Stringlet source is added (STRINGLET105 stops the build before it compiles), so
you see that one message rather than many.

## Good to know

- The embedded copy behaves exactly like the package: the repository runs the whole test suite against it on
  .NET Framework 4.8, .NET 8 and .NET 10. The analyzer and `.AsSpan()` code fix come along and work under your namespace.
- It adds about 70 KB to your assembly. Trimming removes unused members in apps that trim.
- Use either `Stringlets` or `Stringlets.Embedded` in a given project, not both.
- Supported targets: netstandard2.0 and 2.1, .NET Framework 4.6.2 and later, .NET 6 and later.

## Alternative: merge the compiled DLL

If you'd rather not compile source into your project, reference the `Stringlets` package with `PrivateAssets="all"` and
merge `Stringlets.dll` into your assembly after build with [ILRepack](https://github.com/gluck/il-repack) and its
`/internalize` option, which makes the merged types internal. This is a third-party post-build step: it can't rename the
namespace, and you need to check that debugging symbols and SourceLink still work for your setup.
