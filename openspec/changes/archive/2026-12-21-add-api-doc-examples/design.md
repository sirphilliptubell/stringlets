# Design

## Context

- `Stringlet.csproj` sets `GenerateDocumentationFile`. `tests/Stringlet.Analyzers.Tests` (net10.0) references the
  net10.0 build of `Stringlet`, so `Stringlet.xml` is copied next to `Stringlet.dll` in its output.
- `ReadmeSnippetTests` already compiles and runs every ` ```csharp ` block in `README.md` and `docs/*.md`:
  - It wraps the block in a `Snippet.Run()` method with fixed `using`s.
  - It shadows `Console`.
  - It rewrites `Console.WriteLine(x); // v` into a check.
  - It compiles with the Roslyn harness against `Stringlet.dll`.
- A rough count from the PublicAPI files, by name against `string` and `StringBuilder`:
  - About 45 member groups on `Stringlet`, such as `After`, `Before`, `Between`, `Detach`, `Following`, `GapTo`,
    `GetLineIndex`, `Left`, the nine `Parse*` members, `ReadLines`, `RemovePrefix`, `TrySplitFirst` and the UTF-8
    members.
  - About 15 on each builder.
  - About 15 public types that need an example on the type: `Stringlet`, both builders, `StringletDictionary`,
    `StringletPool`, `StringletComparer`, `Casing`, `StringletJsonConverter` and the extension classes. Enumerator and
    enumerable types are exempt (D4).

## Goals / Non-Goals

**Goals:**
- One true example for each addition, checked by the build's tests.
- A coverage check that needs no upkeep when members are added.

**Non-Goals:**
- Examples on members that mirror `string` or `StringBuilder`, unless the Stringlet version behaves differently. A
  later change can add those by hand, and the coverage test doesn't require them.
- An example on every overload.
- Generated API reference pages (DocFX or similar).
- Examples in `Stringlet.Analyzers` or `Stringlets.Embedded`'s own code.

## Decisions

### D1. Read the examples from the built XML documentation file

The examples test loads `Stringlet.xml` from beside `typeof(Stringlet).Assembly.Location`. It takes every `member`
element with an `example/code` child and uses the member's doc ID (`M:Stringlets.Stringlet.Left(System.Int32)`) to
name it in failures. The XML file already resolves `&lt;` and `<see>`, and it holds exactly the members of the
net10.0 build.

*Alternative:* parse `///` comments from the source with Roslyn. This sees members under every `#if`, but needs a
syntax-tree walk and `&lt;` unescaping, and it duplicates what the compiler already produced. A net10.0-only member
set is enough, because no addition exists only on netstandard2.0.

### D2. One harness for doc snippets and examples

Move the wrapping, claim rewriting, compiling and running out of `ReadmeSnippetTests` into a shared helper, such as
`SnippetRunner.RunAsync(name, code)`. `ReadmeSnippetTests` keeps its data source and calls the helper. The new
`XmlDocExampleTests` gets one test case per example from `[MethodDataSource]`, so a failure names the member, as the
snippet tests name the file and index. The comment convention is the same, so authors learn one form.

### D3. Find additions by reflection on the running .NET (net10.0)

`ExampleCoverageTests`:
1. Walk the public types of `Stringlet.dll` in namespace `Stringlets`.
2. Map each mirrored type to its counterpart, using a small table in the test:
   - `Stringlet` mirrors `string` plus `MemoryExtensions`.
   - `StringletBuilder` and `ValueStringletBuilder` mirror `StringBuilder`.
   - `StringletDictionary<T>` mirrors `Dictionary<string, T>`.
3. On a mirrored type, a public method or property is an addition when the counterpart has no public member with that
   name. Constructors, operators, `ToString`, `Equals` and `GetHashCode` are never additions.
4. Every public type needs an example on the type itself. On a type with no counterpart in the table, such as
   `StringletPool` or `Casing`, that is the only example required.
5. Each addition passes when any `member` element whose doc ID starts with that type and member name has an
   `<example>`, or when it is in the exemption list.

Comparing names is coarse on purpose. A same-named member with different behavior, such as the builders' ordinal
`IndexOf`, is still a mirror under this rule. Where the difference matters, an author adds an example by hand.

*Alternative:* a hand-kept list of additions. This drifts as soon as someone forgets to update it, which is the
problem the test exists to prevent.

### D4. Exemptions live in the test as a dictionary

The exemption list maps a member key (`Stringlet.AsSpan`) to the member it mirrors (`MemoryExtensions.AsSpan`).
Enumerator and enumerable types are exempt by rule: a public type whose name ends in `Enumerator` or `Enumerable`,
or that implements `IEnumerator<T>`. Every key in the exemption list must resolve to a public member, or the test
fails, so stale entries don't build up.

### D5. Example style

```csharp
/// <example>
/// <code>
/// Stringlet line = "key=value";
/// Console.WriteLine(line.Before('=')); // key
/// </code>
/// </example>
```

- At most about four lines, one input, results through `Console.WriteLine(...); // value`.
- Use `"...".AsStringlet()` or an implicit conversion, whichever reads better.
- `Try*` members show the `bool` and the `out` value.
- `Parse*` members each show one value. `TryParse` shows one numeric type and a GUID.
- Async members (`ReadLinesAsync`) show the call without running I/O: they read from a `StringReader`.
- Each `<code>` sits after `<summary>` and the other tags, so tooltips that ignore `<example>` lose nothing.

### D6. Workflow rule

Add to `openspec/config.yaml`:

```yaml
rules:
  tasks:
    - When a change adds a public member or type, include a task to add its <example> (see the api-doc-examples spec).
```

The instructions output passes this rule to every future tasks artifact.

## Risks / Trade-offs

- **Visual Studio's Quick Info doesn't show `<example>`; Rider, VS Code with C# Dev Kit and generated reference pages
  do.** The examples still reach the IntelliSense XML and go-to-definition in decompiled metadata. The summary stays
  the primary text.
- **Volume.** About 90 examples is a lot of hand writing in one change. The tasks split it by file so it can stop and
  resume. The coverage test lists what remains at any point.
- **The comparison depends on net10.0's APIs.** A member that `string` gains in .NET 11 would start to count as a
  mirror on net11.0. The test runs on net10.0 only, so the set is stable until the test project's target changes.
  Moving that target is when to review the list.
- **Larger XML file in the package.** Text only, a few tens of kilobytes. Acceptable.
