---
name: perf-loop
description: Work through Stringlet's slow members one at a time, keeping what a quick benchmark shows is faster and logging what isn't. Use when asked to start, continue or resume the improvement loop (or "perf loop"), or to keep optimizing members until told to stop.
---

# The improvement loop

One member at a time, worst ratio against its BCL counterpart first, on .NET Framework, .NET 8 and .NET 10. The rules
for the code are in CLAUDE.md; how to measure and record is in the `benchmarks` skill.

1. **Pick a target.** Rank the cases in `benchmarks/results/<target>.json` by ratio, leaving out members changed since
   they were recorded. Read the member's attempt log first (`attempted-improvements/README.md` says where it is): some
   gaps can't be closed, and the log says why.
2. **Change one thing.** When the obvious fixes are used up, get ideas with the `perf-ideas` skill.
3. **Measure.** Quick runs of that member's pairs only, on the runtimes the change compiles for, two alternating rounds
   against the committed code. The benchmark has one kind of input: when the change depends on the text (line length,
   how often something matches, non-ASCII), also try other kinds, or a regression there goes unseen.
4. **Keep or drop.** Keep it if it is faster and no other length, runtime or kind of input pays for it. Otherwise revert.
5. **Log it** either way, with the numbers, in the member's attempt log. If it adds an unsafe path, list it in
   `docs/embedding.md`.
6. **Test, then commit.** The full test suite must pass. Commit only if the user allowed it for this loop; push only when
   asked. Recording full runs is a separate step that the user starts.

## When a member needs a folder of its own

Tuning adds runtime-specific methods and helpers, and they pile up. Families that needed it already live in
`src/Stringlet/View/<Family>/` (CLAUDE.md, "Source layout"); the rest are still in `src/Stringlet/Stringlet.<Area>.cs`,
and most of those are fine there. **Move a family only when it has become complicated enough**, not because it was
touched. Signs that it has:

- Different runtimes compile different versions of a method, so reading one means skipping the others.
- It has several private helpers, thresholds or tables that nothing else uses.
- Its attempt log has grown past a few entries.

A small method with one `#if` stays where it is. In a family that already has a folder, the same test decides when
runtime-specific members get a suffixed file.

Move first, tune after, in separate commits: a move must not change the compiled code (`tools/compare-builds.cs` shows no
difference), and then it needs no benchmarks. Its attempts move with it, and `attempted-improvements/README.md` links to
them.
