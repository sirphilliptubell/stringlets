# Platform notes

What differs between the package's targets: `netstandard2.0` (used by .NET Framework and by runtimes older than .NET 6),
`net6.0`, `net8.0`, `net10.0` and `net11.0`. Back to the [README](../README.md).

Every member returns what `string` returns on the runtime it is running on, apart from two cases on .NET Framework, a
null culture and malformed X-format GUIDs, [described below](#netstandard20-and-net-framework). What differs is which
members exist and where a call allocates.

## Members that need a newer target

| Member | Available from | Why |
|---|---|---|
| `Rune` overloads (`Contains`, `IndexOf`, `Split`, `Trim`, `Replace`...) | net6.0 | `Rune` does not exist on netstandard2.0. |
| `ReadLinesAsync` | net6.0 | `IAsyncEnumerable` would need an extra package dependency on netstandard2.0. |
| `System.Text.Json` converter | net6.0 | `System.Text.Json` would be an extra package dependency on netstandard2.0. |
| `ISpanFormattable` (allocation-free `$"{s}"`) | net6.0 | The interface first appeared in .NET 6. |
| `IUtf8SpanFormattable` (`Utf8.TryWrite`) | net8.0 | The interface first appeared in .NET 8. |
| Extension methods on `FrozenDictionary` and `FrozenSet` | net8.0 | The frozen collections first appeared in .NET 8. |
| Extension methods on `IReadOnlySet<string>`, `HashSet<string>.TryGetValue` | net6.0 | Neither exists on netstandard2.0. |
| Allocation-free slice lookups in string-keyed collections | net10.0 | See [Looking up string-keyed collections](collections.md#looking-up-string-keyed-collections). |
| Alternate lookup on `StringletComparer` | net10.0 | The same. |

An app picks the newest build that is not newer than its own framework, so a .NET 9 app gets the net8.0 build.

Everything else is on every target, including the members `String` gained in .NET 11
([.NET 11 members on every target](migrating.md#net-11-members-on-every-target)).

## netstandard2.0 and .NET Framework

Results are the running runtime's, .NET Framework included, except for a null culture and `Guid` parsing (both below).
Where the netstandard2.0 build can't compute that answer in place, it copies the view into a temporary string and calls
the runtime's own `string` method:

- **Ordinal operations never allocate,** as on every target. The exceptions are `LastIndexOf(string)` with an empty
  value or an index at the end of the view, and `CompareOrdinal` with indices, where .NET Framework and .NET Core
  answer differently and the running runtime decides.
- **`OrdinalIgnoreCase` operations on ASCII text don't allocate:** `Equals`, `Compare`, `StartsWith`, `EndsWith`,
  `IndexOf`, `LastIndexOf`, `Contains`, a `Replace` that finds nothing, `StringletComparer.OrdinalIgnoreCase`, and the
  split-once and affix helpers. Every runtime folds ASCII the same way. With a character outside ASCII where it is
  compared or searched, they copy: runtimes differ there, and some characters (`ı`, `ſ`, the Kelvin sign) fold to ASCII
  letters on some runtimes only. `GetHashCode(StringComparison.OrdinalIgnoreCase)` always copies, since it must equal
  the runtime's own hash. Timings: [Benchmarks](benchmarks.md#net-framework-ignoring-case).
- **Culture-sensitive operations on a partial view** always copy: they need the runtime's `CompareInfo`, which has no
  span API on .NET Framework.
- **A null culture means the current culture** in `ToUpper`, `ToLower` and `Compare`, as on modern .NET. .NET Framework's
  own `string` methods throw `ArgumentNullException` instead.
- **BCL methods have no span overloads** on .NET Framework, so `int.Parse(s)` and similar calls don't compile there.
  Use Stringlet's own [`TryParse` and `Parse*` members](migrating.md#parsing-numbers-and-guids) for integers and GUIDs,
  and `s.ToString()` for the rest.
- **Regular expressions** allocate a `Match` per match on netstandard2.0 and net6.0, because the runtime has no span
  regex API there. The text is still never copied.
- **Per-character work reads the view's string, not a span.** System.Memory's portable span indexer costs about twice
  the string indexer on .NET Framework, so hashing, ordinal equality, trimming, `StringletDictionary` and
  `StringletPool` lookups by slice, and `ToString(Casing)` read the string directly. Span overloads still read the
  span. Timings: [Benchmarks](benchmarks.md#net-framework-hashing-equality-trimming-and-lookups).
- **`GetHashCode()` still equals `string.GetHashCode()`.** On .NET Core runtimes it binds the runtime's span hash. On
  .NET Framework it uses a port of the framework's default (non-randomized) hash, checked against the runtime at
  startup, and falls back to hashing a temporary string if the check fails (for example with randomized string hashing
  enabled).
- **Parsing** (`TryParse`, `Parse*`) uses a port of modern .NET's integer and `Guid` parsing, so a netstandard2.0
  library gets the same results on every runtime. On .NET Framework this differs from the framework's own
  `Guid.TryParse` in one case: for an X-format GUID (`{0x…,…}`) whose byte parts contain an invalid character or more
  than 8 digits, .NET Framework throws, while Stringlet returns false. No integer differences were found.
