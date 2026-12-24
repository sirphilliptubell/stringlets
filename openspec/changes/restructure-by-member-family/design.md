# Design

## Context

See proposal.md for the motivation. What shapes the approach:

- `Stringlets.Embedded` embeds `src/Stringlet/**/*.cs` as text, with folders, and its consumers compile all of it. A
  file excluded by a csproj condition would still reach them, so runtime-specific files need `#if`.
- The library has five targets but six ways to run: the netstandard2.0 build also runs on modern .NET, and checks
  `DictionaryHashing.RuntimeHashes` to tell. Unsafe code can be on (the package) or off (Embedded's default).
- `Affected` maps `git diff` lines to members (`ParseDiff`, `CallGraph.MembersAt`), merges the three symbol sets into
  one graph, and never defines `STRINGLET_UNSAFE`. From reading `MembersAt`, a line in such a method can count as
  leading trivia of the next member and be ignored. Task 1.1 confirms this with a failing test.
- Extra calls and struct copies cost measurable time in this library, so the layout must not need any.

## Goals / Non-Goals

**Goals:**
- One family's folder is enough context to work on it, and one runtime's files are enough to tune that runtime.
- A move is provably free of code changes, so it needs no benchmark run.

**Non-Goals:**
- Fewer code paths. The layout organizes the variants; it doesn't remove any.
- Moving `Internal/`, the builders or the collections. Shared helpers stay in `Internal/`.
- Tuned files for net6.0 or net11.0. They must be correct and use the nearest path. When net12 replaces net11, no file
  is renamed.

## Decisions

### D1. Compare members by their code, per target

For each measured target, build a call graph of the source at the base commit (`git show`) and one of the working tree.
A member's fingerprint is its tokens, without trivia, plus the IDs of the members it resolves to. The tokens come from
the tree parsed with that target's symbols, so inactive branches don't count. The resolved IDs catch an unedited member
that now binds to another overload.

- Members are matched by documentation ID. A new ID, or a different fingerprint, is a changed member. A removed member
  shows through its callers, whose resolved IDs change.
- A type's modifiers, attributes and base list form a type fingerprint, gathered over all its partial declarations and
  sorted. When it differs, every member of the type is changed.
- A `.csproj`, `.props` or `.targets` change under `src/Stringlet` still selects everything.
- Graphs are cached per commit, since `check` compares against every commit in the results.

`ParseDiff` and `MembersAt` go away, with their tests rewritten against pairs of source trees.

*Alternatives:* `git diff --color-moved` or rename detection: works on lines, and misses regions split out of a file.
Accepting the new commit as measured by hand: hides real changes made at the same time.

### D2. Results per target

`Selection` keeps members and pairs per target. `run --affected` passes each target its own filters, intersected with
`--targets`; `affected` prints one block per target. The net48 target uses the netstandard2.0 symbols, as now, and every
set gains `STRINGLET_UNSAFE`. Staleness is also judged per target.

### D3. `tools/compare-builds.cs` proves a move

A single-file program, like `tools/generate-ordinal-casing.cs`, that reads two assemblies with
`System.Reflection.Metadata` and compares each method's IL, locals, `InitLocals` (which `[SkipLocalsInit]` clears),
implementation flags (inlining) and exception regions, and each type's instance fields in order.

- Tokens in IL are resolved to names first: moving members renumbers them.
- Compiler-generated names (`<Replace>b__12_0`) contain the method's position in its type, so the position is removed
  before matching.
- A static constructor whose field initializers only changed order is reported separately as "reordered". Partial files
  are compiled in path order, so a move can cause this. It is acceptable only when no initializer reads another field,
  which the person doing the move checks.

It runs on the package build for all five targets, and on `Stringlet.Embedded.Tests` for the embedded copy with unsafe
code off (net48, net8.0, net10.0).

*Alternative:* re-running the benchmarks of the moved members. Slower, and noise hides small differences.

### D4. The layout

```
src/Stringlet/View/<Family>/
  Stringlet.<Family>.cs            public members, docs, thresholds, shared code
  Stringlet.<Family>.<Suffix>.cs   whole members only that runtime group compiles
  ATTEMPTS.md                      attempts on .NET 8, .NET 10 or every runtime
  ATTEMPTS.Framework.md            attempts on .NET Framework only (when there are any)
```

| Suffix | Whole-file condition | Compiled by |
|---|---|---|
| `Framework` | `!NET6_0_OR_GREATER` or `!NETCOREAPP3_0_OR_GREATER` | netstandard2.0 |
| `Net8` | `NET8_0_OR_GREATER && !NET10_0_OR_GREATER` | net8.0 |
| `Net8Plus` | `NET8_0_OR_GREATER` | net8.0, net10.0, net11.0 |
| `Net10` | `NET10_0_OR_GREATER` | net10.0, net11.0 |

- `Framework` allows two conditions because they differ for a project that embeds the source and targets .NET Core 3.1
  or .NET 5. A move keeps the one the code had.
- A suffixed file may add `&& STRINGLET_UNSAFE` to its condition when all of it needs unsafe code.
- A whole member that only one group compiles goes in the suffixed file. A few statements that differ stay inline.
- Public members never go in a suffixed file. Each has one doc comment, in the main file; a one-line member that differs
  by runtime may be written out in each branch of an `#if`.
- A family can have several main files (`Stringlet.Replace.cs`, `Stringlet.ReplaceLineEndings.cs`).
- `Stringlet.Net11.cs` predates this and isn't a suffixed file: it holds APIs .NET 11 introduced. Its members move to
  their families later.

The layout test lives in `Stringlet.Analyzers.Tests`, over `EmbeddedSource.Files`, so it checks what Embedded ships.

*Alternatives:* families only, with every `#if` inline: the hardest files stay hard to read. One implementation class
per runtime behind a shared API: adds calls and struct copies on hot paths. Full source per target: every fix is made
several times.

### D5. Conditions that cut through methods are closed in the move

`Replace(char, char)` ends in one branch of an `#if` whose other branch holds the rest of its body, and
`ReplaceLineEndings(Stringlet)` does the same. Each becomes a complete method with an `#if`/`#else` inside, and the
.NET 10-only `ReplaceFrom` becomes a whole member. Each target should compile the same statements as before, and
`compare-builds` decides. If it reports a difference, the method moves as it is and the cleanup becomes separate work,
measured with quick benchmarks.

### D6. The pilot

| Family | Files | Exercises |
|---|---|---|
| `Replace` | `Stringlet.Replace.cs`, `Stringlet.Replace.Net10.cs`, `Stringlet.ReplaceLineEndings.cs`, `Stringlet.ReplaceLineEndings.Net8Plus.cs` | split methods, two members, the vectorized .NET 8+ pass |
| `InsertRemove` | `Stringlet.InsertRemove.cs`, `Stringlet.InsertRemove.Framework.cs` | the .NET Framework unsafe paths, both logs |

`Replace(Rune, Rune)` joins its family from `Stringlet.Net11.cs`.

The line-ending constants and search tables stay with `IndexOfNewlineChar`, their user, in
`Stringlet.ReplaceLineEndings.cs`; `Stringlet.Split.cs` uses `NewLineChars` from the same partial type.

### D7. Splitting the attempt logs

.NET 8 and .NET 10 share a log because their attempts were made together: of the 58 logged sections, 19 cover both
and no other runtime, 9 cover only one of them, and 8 are about .NET Framework only.

- Sections move word for word, headings and item numbers included.
- A section on several runtimes stays whole in `ATTEMPTS.md`, except a paragraph wholly about .NET Framework, which
  goes to `ATTEMPTS.Framework.md` under the same heading.
- `ATTEMPTS.Framework.md` opens with a line saying that `ATTEMPTS.md` may also hold .NET Framework numbers.
- The paragraph on `Join` filed under "Replace(string, string): short new values written directly" moves to `Join`.
- `attempted-improvements/README.md` lists each family with its folder or, until it moves, its topic log.

### D8. The `CLAUDE.md` section

```markdown
## Source layout

`src/Stringlet/View/<Family>/` holds everything about one member family, so a task needs one folder, not the library.
Families not moved yet are still in `src/Stringlet/Stringlet.<Area>.cs`.

- `Stringlet.<Family>.cs`: public members, docs, length thresholds, shared code. Start here.
- `Stringlet.<Family>.<Suffix>.cs`: members only some runtimes compile, under one whole-file `#if`. `Framework` =
  netstandard2.0, `Net8` = .NET 8 only, `Net8Plus` = 8 and later, `Net10` = 10 and later.
- `ATTEMPTS.md`: what was tried. `ATTEMPTS.Framework.md`: .NET Framework only. Read the one for your runtime before
  tuning; log what you tried there.

Tuned runtimes: .NET Framework (the netstandard2.0 build), .NET 8, .NET 10. net6.0 and net11.0 only need to be correct.

- An `#if` holds whole members or whole statements; it never ends one method and starts another.
- Use `#if`, not csproj conditions: Stringlets.Embedded ships every `.cs` file to its consumers.
- Don't add a call or a wrapper just to tidy the layout. It costs time in small members.
- Moving code: compare the builds with `tools/compare-builds.cs`. No difference, no benchmarks needed.
```

## Risks / Trade-offs

- [The new comparison misses a real change, and stale results look current] → Tests cover each kind of change in the
  spec, on fixtures and on the real library.
- [Building graphs for several old commits makes `check` slow] → Cached per commit; task 1.4 records the time.
- [A static field initializer runs in a different order] → `compare-builds` reports it (D3).
- [More, smaller files] → The folder is the unit to load, and `CLAUDE.md` says which files matter for a runtime.
- [A move conflicts with other work on `Stringlet.Transform.cs`] → The performance loop is paused until the pilot lands.
- [`git blame` stops at the move] → Moves are commits of their own, so `git blame -C` follows them.

## Migration Plan

1. The tool changes land first; they are useful without the layout.
2. Each family moves in its own commit, holding no other edits. Undoing one is reverting that commit.
3. After the pilot is accepted, later changes move the remaining families, casing first.
