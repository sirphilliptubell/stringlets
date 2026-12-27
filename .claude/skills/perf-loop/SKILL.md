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
5. **Re-sweep the thresholds it touches**, when you keep it ("Thresholds" below). This comes before the commit.
6. **Log it** either way, with the numbers, in the member's attempt log. If it adds an unsafe path, list it in
   `docs/embedding.md`.
7. **Test, then commit.** The full test suite must pass. Commit only if the user allowed it for this loop; push only when
   asked. Recording full runs is a separate step that the user starts.

## Thresholds

A threshold is the length (or count) at which a member changes from one algorithm to another (ADR 0005). It is only right for
the two algorithms it was measured between: change either one and the number is out of date, though nothing fails. The
benchmarks run at 8, 32 and 256, so they don't show a wrong threshold at 48.

### Record every threshold

`attempted-improvements/thresholds.md` has a row for each one. Add or update the row in the same change as the constant:

- the constant, its value, the runtimes that compile it, and what it counts;
- the algorithm below and the algorithm above, by method name, and which side the value itself is on;
- how it was chosen: swept, tried against a few others, bracketed, structural, or guessed. Say "guessed" when it was;
- the times on both sides next to the value, and the text they were measured with;
- the commit whose code was measured;
- the nearby thresholds that were changed in the same change, or "alone".

The comment at the constant says which two algorithms it separates.

### Say how you arrived at it

The next person has to judge whether a threshold still holds without your session. When you add, move or re-sweep one, even if it stays
as it was, write in the member's attempt log:

- **Why now:** a new algorithm, one side got faster, or the old value was guessed.
- **How it was measured:** the runtime, whether both sides were forced at every length, the lengths and steps, the kinds of text, and the
  sweep's numbers for both sides.
- **What decided:** where each kind of text crosses, which one set the value, and who pays for that. If the value isn't where the
  crossover was measured, say why.
- **What was not used:** other values tried, and why they lost.
- **How steady it is:** differences between runs, and between builds. A tight loop on .NET Framework can be 20% slower in one build than
  in another, by where it lands in memory. So also time the finished build near the threshold, not only the forced ones.
- **The nearby thresholds:** every other threshold in the same member, and every one that shares the constant or either algorithm. For each:
  changed in the same change (old and new value), re-swept and kept, or not re-swept, with the reason. Write "none" when there are none.
- **What is left open:** kinds of text, lengths or runtimes not measured.

One constant that guards several pairs of algorithms is several thresholds. Sweep each pair, and give each a constant of its own when
they cross at different lengths.

### When an algorithm changes, re-sweep both of its ends

Say a member runs A below 10, B from 10 to 20, and C from 21 on, and you made A faster:

1. **Find every threshold the change touches.** Search `thresholds.md` for the name of the method you changed. A shared helper
   (`PinnedCopy`, `FindPinned`) is one side of thresholds in several members, and each of them counts.
2. **Sweep each one again**, the old algorithm against the new neighbour with both forced at every length: coarse steps first, then
   single steps around the crossover. B in the middle has two ends, so a change to B means both 10 and 20.
3. **Follow the result outwards.**
   - The crossover stays inside B's range (A now wins up to 14): move the threshold. C is not affected, as B did not change.
   - It reaches B's far end (A now wins up to 20 or beyond): B has no lengths left. Remove B, and sweep A against C, which have never
     been compared. If A passes C's far end too, go on to the next one.
   - The same downwards: a faster C can take over B's range and then meet A.
   - A new algorithm put in place of B, or between two others, has two new neighbours. Sweep both ends.
4. **Stop** when every pair of neighbours that is left was measured against each other as they are now.
5. **Sweep with the kinds of text that decide it**, not only the benchmark's: with and without a match, dense and sparse matches,
   non-ASCII where it takes another path. When they disagree, use the value that no common kind pays for, and write down which
   text decided.
6. **Each runtime separately.** A value for .NET 10 says nothing about .NET 8 or .NET Framework.

If a change can't have altered a side's speed (a rename, a comment), `tools/compare-builds.cs` shows no difference and no sweep is
needed. If you don't re-sweep a threshold that a change touched, mark its row "stale" with the commit, so the next loop finds it.
Rows marked stale or guessed are good targets when picking what to do next.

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
