# Tasks

## 1. Test infrastructure

- [x] 1.1 Extract the compile-and-run code of `ReadmeSnippetTests` into a shared helper (design D2), and have
  `ReadmeSnippetTests` call it. Verify: the doc snippet tests still pass, with the same count (100).
- [x] 1.2 Add `XmlDocExampleTests`. It loads `Stringlet.xml` from beside `Stringlet.dll` and runs one test case per
  `<example><code>`, named by doc ID (D1). The test fails when the XML file is missing. Verify: passes (zero cases).
  Then add a deliberately wrong example to one member, confirm the test fails and names the member, and remove it.
- [x] 1.3 Add `ExampleCoverageTests` (D3, D4): the counterpart table, the exemption dictionary with stale-entry
  checks, the enumerator rule, and a failure message that lists every missing member. Verify: it fails now and lists
  roughly the members and types counted in the design. Keep that list as the work list for groups 2 and 3.

## 2. Examples on Stringlet

- [x] 2.1 Examples for the `Stringlet` type, and the core and slicing additions (`OriginalString`, `Start`,
  `IsWholeString`, `IsNull`, `Left`, `Right`, `Detach`, `Create`, `TryCreate`), plus the exemptions for span
  mirrors (`AsSpan`, `AsMemory`, `TryCopyTo` and the like). Verify: examples test passes; the coverage list shrinks.
- [x] 2.2 Examples for navigation and search (`Before`, `After`, `BeforeLast`, `AfterLast`, `Between`, `TryBetween`,
  `EnumerateBetween`, `Preceding`, `Following`, `Through`, `Until`, `GapTo` and their `Try` forms,
  `SharesSourceWith`, `GetLineIndex`, `GetLinePosition`, `TrySplitFirst`, `TrySplitLast`, `RemovePrefix`,
  `RemoveSuffix` and their `Try` forms). Verify: examples test passes.
- [x] 2.3 Examples for splitting, lines, parsing, casing and UTF-8 (`EnumerateSplit`, `EnumerateLines`, `ReadLines`,
  `ReadLinesAsync`, `TryParse`, the `Parse*` members, `ToUpperOrdinal`, `ToLowerOrdinal`, `GetUtf8ByteCount`,
  `TryEncodeToUtf8`, `EncodeToUtf8`, `ToUtf8Bytes`) and whatever else on `Stringlet` the coverage test still lists.
  Verify: the coverage test lists nothing on `Stringlet`.

## 3. Examples on the other types

- [x] 3.1 `StringletBuilder` and `ValueStringletBuilder`: the type examples and their additions (`ToStringlet`,
  `GetChunks`, `MoveChunks`, the search members, the UTF-8 members, `AsSpan`, `TryCopyTo` and others the test lists).
  Verify: examples test passes.
- [x] 3.2 `StringletDictionary`, `StringletPool`, `StringletComparer`, `Casing`, `StringletJsonConverter`,
  `StringletCollectionExtensions`, `StringletRegexExtensions`, `StringletStringExtensions`. Verify: the coverage test
  passes.

## 4. Workflow and documentation

- [x] 4.1 Add the `rules.tasks` entry to `openspec/config.yaml` (D6). Verify: `openspec instructions tasks --change
  add-api-doc-examples --json` shows the rule.
- [x] 4.2 Mark to-do item 25 as proposed, and mention the examples convention in the contributor-facing docs, if any
  (`docs/adr/README.md` or similar). Verify: the doc snippet tests pass.

## 5. Verification

- [x] 5.1 Run the full Release suite (`dotnet test --solution Stringlet.slnx -c Release`), confirm the build has no new
  warnings, including from the Embedded generator tests, and run `openspec validate add-api-doc-examples --strict`.
  Verify: no failures.

## Workflow follow-up

- Commit, archive with spec sync, and release only when the user asks.
