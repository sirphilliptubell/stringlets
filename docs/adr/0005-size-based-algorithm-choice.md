# 0005. A member may switch algorithms at a measured size threshold

- **Status:** Accepted
- **Date:** 2026-12-23

## Context

The benchmarks run each member at 8, 32 and 256 characters. Several members are slower than `string` at 8 only.
The code that wins on long text (a vectorized pass, a rented or stack buffer, collecting positions before building
the result) has a fixed setup cost, and on very short text that cost is most of the time. Item 1 of the first loop's work list in
`attempted-improvements/` already does this: a scalar line count for views that start within the first 32
characters.

## Decision

A member may branch on input length and use a different algorithm below a threshold, for example
`if (span.Length <= 12) { /* scalar loop */ } else { /* vectorized */ }`, when that makes it at least as fast
overall.

- **The threshold is measured, not guessed.** Run the member's quick benchmark over a sweep of lengths around the
  crossover, such as 4, 8, 12, 16, 24 and 32, and set the threshold where the two algorithms meet. Record the sweep
  in the family's attempt log (`attempted-improvements/README.md` lists them) or the commit message.
- **Any length can be the threshold, not just multiples of 4.** Once the coarse sweep finds the crossover, sweep
  in single steps around it. Use the finer value when it is measurably better; when neighboring values measure the
  same, any of them will do.
- **Name the threshold.** Use a named constant with a comment that says what was measured, as with `ShortLinePrefix`.
- **Keep the record current.** `attempted-improvements/thresholds.md` lists every threshold with the algorithm on each side
  and how it was chosen. When either algorithm changes, sweep the threshold again, and go on to the next one when an algorithm
  loses its whole range (the `perf-loop` skill has the steps).
- **Record how the value was arrived at**, in the attempt log: what was measured and with which text, what decided, what else was tried, and
  which nearby thresholds were changed, re-swept or left alone in the same change.
- **No regressions elsewhere.** The 32 and 256 cases must not get slower, and the branch must not change results.
  Both sides get tested: property tests generate lengths on both sides of the threshold.
- **Each member has its own threshold.** One member may switch below 12 characters, another below 17. A threshold
  is shared only where the same helper serves several members.

## Consequences

- More code paths per member, and so more tests. Differential tests against `string` cover both sides of every
  threshold.
- Thresholds measured on one machine (AVX2, .NET 10) may sit differently on other hardware. They are tuning, not
  contracts, and can move when re-measured.
- The benchmark lengths stay 8/32/256. A threshold sweep is a one-off measurement for the change that adds it, not
  a new permanent benchmark.
