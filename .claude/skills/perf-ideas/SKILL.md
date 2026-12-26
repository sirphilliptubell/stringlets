---
name: perf-ideas
description: Get a fresh set of ideas for making one slow Stringlet member faster. Use when a member is slower than its BCL counterpart on some target or length and the obvious fixes are used up, or when asked for "perf ideas", "other ways to speed up X", or to brainstorm improvements for a member. Briefs a fresh Fable agent with the member's code, its numbers and its past attempts, and returns a ranked list of things to try.
---

# Performance ideas for one member

A fresh agent sees the problem without our assumptions. It gets the code, the numbers and what was already tried, and
returns ideas. It does not edit anything: we try the ideas afterwards, one at a time, as the benchmarks skill says.

## 1. Gather the brief

For the member (say `Replace(string, string)` on .NET 10), collect:

- **The numbers.** The case keys and the Stringlet/counterpart ratios at 8, 32 and 256 for each target where it is
  slow, from `benchmarks/results/<target>.json` or a fresh quick run (`run --quick --filter "*.<Class>.<Member>_*"`).
  Include the times in ns, the allocations, and the benchmark method bodies from
  `benchmarks/Stringlet.Benchmarks/Reference/*.cs` (both the `_string` and the `_Stringlet` side), so the agent knows
  exactly what is measured.
- **The code.** If the member's family has a folder in `src/Stringlet/View/` (CLAUDE.md, "Source layout"), its main file
  and the suffixed files the slow runtimes compile, and no others: for .NET 10, `Net10` and `Net8Plus`; for .NET 8,
  `Net8` and `Net8Plus`; for .NET Framework, `Framework`. Otherwise the member from `src/Stringlet/Stringlet.<Area>.cs`.
  Then everything it calls elsewhere in `src/Stringlet`, with `#if` branches intact, and the internal helpers it uses
  (`StringFactory`, buffers and so on). `graft callers <member> --direction out --depth 2` lists them; it matches every
  member of that name (the builders have a `Replace` too), so read only the entries in the member's own files. Give
  file paths and line numbers too.
- **The past attempts.** The family's `ATTEMPTS.md`, plus its `ATTEMPTS.Framework.md` when .NET Framework is one of the
  slow runtimes. `attempted-improvements/README.md` says where each family's log is. Also every section in
  `attempted-improvements/` that names the member or a helper it shares. All verbatim: what was tried, the numbers, and
  why it was kept or dropped.
- **The thresholds.** The member's rows in `attempted-improvements/thresholds.md`, and those of the helpers it shares: which
  algorithm runs at which length, and how well each limit was measured.
- **The constraints.** Copy the section below into the brief, as is.

## 2. Spawn the agent

Use the Agent tool with `subagent_type: "Plan"` (read-only) and `model: "fable"`. The prompt holds the whole brief:
the agent has no other context, so it never has to look anything up to understand the task (it may still read the
repository, at `D:\Projects\stringlet`, to check details). End the prompt with the output format below.

### Constraints for the brief

- **The goal** (ADR 0002): as fast as the BCL counterpart, or faster, at every length on .NET Framework 4.8, .NET 8
  and .NET 10, without allocating more. A change must not slow another length or target to win one.
- **Thresholds are allowed** (ADR 0005). Different algorithms for short, medium and long inputs are fine, chosen by
  a length check. A threshold is found by measuring: a sweep, then single steps around the crossover. It can be any
  integer, not just a multiple of 4. Each member and each runtime can have its own (`#if NET10_0_OR_GREATER` and so
  on). Each threshold is a named constant, with tests on both sides of it.
- **Unsafe code is allowed** (ADR 0004), behind `#if STRINGLET_UNSAFE`, with a safe fallback under `#else`. The
  package always defines the symbol. Stringlets.Embedded compiles the same source into users' projects and defines
  it only when they opt in. `[SkipLocalsInit]` goes on our own methods, never on the module, and
  not on a type whose small members are hot: on `Stringlet` it slowed `RemovePrefix` by about 3 ns on .NET 8.
  `Unsafe.*` and `MemoryMarshal` need no `unsafe` keyword and are fine anywhere.
- **Safe under threads, even when torn.** A `Stringlet` is 16 bytes: a string reference and two ints, `_start` and
  `_length`. A field holding one is not read or written in one step. One thread can read a field while another
  thread reassigns it, and see the new string with the old start and length, or the reverse. Nothing may then read
  or write outside the string actually held. That is why `AsSpan()` keeps its bounds check (as `Memory<T>.Span`
  does). Unchecked reads (`Unsafe.Add`, `MemoryMarshal.GetReference` plus offsets, pointers) are allowed only over a
  range that was checked against that same string reference, after it was copied into a local. A torn view may give
  a wrong answer or an exception, but never memory corruption or a read past the string.
- **Loop unrolling is worth considering** for the plain loops we run on short inputs, below a size threshold (for
  example the separator scan in `Stringlet.EnumerateSplit.cs`, the short line-index count in `Stringlet.LinePosition.cs`).
  The .NET JIT doesn't unroll ordinary loops itself. Reading several characters at once (as `CompareOrdinalShort` in
  `Stringlet.Comparison.Net10.cs` reads four as a `ulong`) is a related option. The costs to weigh: an unrolled method is
  bigger, and a method past the JIT's inlining budget stops being inlined, which can cost more than the unrolling
  saves (a struct copy or call per use); it can also push its caller past the budget. It needs a tail loop for the
  remainder, which is one more path for tests to cover on both sides. Long inputs gain nothing: they go through BCL
  methods (`IndexOf`, `SequenceEqual`, copies) that are already vectorized and unrolled. Say for each unrolling idea
  whether the method is inlined today, and how its size would change.
- **Public behavior and API stay as they are.** Results must match the BCL member exactly, cultures included.
- **Measuring:** quick benchmark runs on one machine (x64, AVX2, Windows). Noise is about ±1–2 ns at 8 characters,
  so a gain under about 1 ns at 8 can't be shown.

### Output format for the brief

Ask for 5–10 ideas, ranked by expected gain for the effort. For each one:

1. What to change, specific enough to code (the method, the branch, the API to use).
2. Why it should help: the cost it removes. Name the cost: a call that isn't inlined, a struct copy, a bounds check,
   buffer zeroing, a second pass, a vectorization setup, an allocation.
3. Which targets and lengths it helps, and which it might hurt.
4. If it needs a threshold, the range to sweep. Also which existing thresholds it makes out of date: those with the changed
   algorithm on either side.
5. If it needs unsafe code, how it stays safe for a torn view.
6. How it differs from each related past attempt, if there is one.

Ask the agent to say so plainly if it thinks the remaining gap can't be closed, and why: for example, the
counterpart does less work because of what the benchmark measures.

## 3. Afterwards

Show the user the ideas, briefly. Then try them one at a time, best first, following the benchmarks skill and the
loop's rules: quick runs against a baseline, keep what's faster, and log what was not kept, with its numbers, at the end
of the family's log for that runtime (or of its topic's file in `attempted-improvements/`, if it has no folder yet).
