# Analyzers and code fixes

Back to the [README](../README.md).

The package includes Roslyn analyzers and code fixes:

- **Code fix for CS0121:** on an ambiguous call such as `sb.Append(s)` (see [Interop](migrating.md#interop)), the light bulb
  offers
  *Pass the Stringlet as a span (.AsSpan())*.
- **`STRINGLET001` (warning):** a Stringlet is boxed into an `object` parameter even though the method has a
  `ReadOnlySpan<char>` overload at that position (for example when the span overload has extra optional parameters).
  The same fix applies.
- **`STRINGLET002` (suggestion):** `s.ToString()` or `(string)s` copies the text only to pass it somewhere that takes
  the Stringlet or its span. It is reported for an argument when the call still compiles with `s` or `s.AsSpan()` in
  its place and then binds to a `Stringlet` or `ReadOnlySpan<char>` parameter. It is also reported for an interpolation
  hole when the string is built by a handler that formats a Stringlet directly. That covers every target for the
  builders' `Append($"...")`, and .NET 6 and later for a plain `$"..."` string. The fix removes the copy:

  ```cs
  sb.Append(s.ToString());              // fix: sb.Append(s.AsSpan());
  int id = int.Parse(s.ToString());     // fix: int.Parse(s);
  map.TryGetValue((string)s, out v);    // fix: map.TryGetValue(s, out v);
  string line = $"id={s.ToString()}";   // fix: $"id={s}"
  ```

  The fix assumes the `string` overload and the span or Stringlet overload do the same thing, which holds for .NET's
  own APIs. One edge case differs: `(string)s` on a Stringlet with no string behind it gives `null`, while the fixed
  call receives an empty span or that same empty Stringlet.
- **`STRINGLET003` (suggestion):** a format specifier on a Stringlet hole, such as `$"{s:U}"`, is ignored. A Stringlet
  always formats as its characters, just as `string` does. The fix removes the specifier and keeps any alignment
  (`$"{s,-10:x}"` becomes `$"{s,-10}"`). To change the text, call a method such as `ToUpperInvariant()`.

`STRINGLET002` and `STRINGLET003` are Info severity, so they show as suggestions in the IDE and never fail a build. To
turn one off, add a line like this to `.editorconfig`:

```ini
dotnet_diagnostic.STRINGLET002.severity = none
```

To apply every fix across a project or solution from the command line, run `dotnet format`. `--severity info` is needed
because it otherwise only fixes warnings and errors. Add `--verify-no-changes` in CI to fail when anything is left to fix:

```
dotnet format analyzers MySolution.sln --diagnostics STRINGLET001 STRINGLET002 STRINGLET003 --severity info
```

The CS0121 fix is not applied this way, since `dotnet format` does not fix compiler errors.
