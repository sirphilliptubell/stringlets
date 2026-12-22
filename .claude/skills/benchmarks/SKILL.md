---
name: benchmarks
description: Keep the Stringlet benchmarks reference (docs/benchmarks-reference.md) current. Use when a change touches the implementation of a public member under src/Stringlet, when a new public member needs reference benchmarks, or when asked to benchmark, re-run benchmarks, or update the benchmarks page.
---

# Benchmarks reference

`docs/benchmarks-reference.md` times every public `Stringlet` member against its Microsoft counterpart on .NET Framework
4.8, .NET 8 and .NET 10 (ADR 0002). It is generated; never edit it by hand. The pieces:

- `benchmarks/Stringlet.Benchmarks/Reference/*.cs`: the benchmark pairs.
- `benchmarks/results/<target>.json`: stored results, one entry per case, each stamped with the commit it measured.
- `benchmarks/coverage.json`: members not benchmarked (with reasons), types not yet measured, and explanations for
  flagged members.
- `benchmarks/Stringlet.BenchmarkTools`: the tool. Run it from the repository root as
  `dotnet run --project benchmarks/Stringlet.BenchmarkTools -- <command>`.

## After a change to src/Stringlet

1. Run `affected`. It compares the working tree with the oldest commit in the stored results and lists the public
   members whose code changed, directly or through internal helpers, with the benchmarks and an estimated run time.
   If it lists no member, say so and stop.
2. The change must be committed before a run: `run` refuses uncommitted `src/Stringlet` code, so results are never
   stamped with a commit that does not hold the code they measured. Do not commit on your own; if the user has not said
   to commit, report what needs re-running and stop there.
3. Show the user the list and the estimate. If the estimate is over about 15 minutes, ask before starting, and say the
   machine should be left otherwise idle while it runs (timings from a busy machine are wrong).
4. Run `run --affected` in the background. It measures each target in turn, merges the results, regenerates the page
   and runs `check`.
5. Report:
   - every member `check` flags: slower than its counterpart by more than 10% and 2 ns beyond the error, or allocating
     more;
   - every member that got slower than its previous stored result by the same margin; compare the result files' diff.

   Do not fix a regression on your own initiative, and do not write an explanation into `coverage.json` to make
   `check` pass. Report the regression with the numbers, then propose a fix or an explanation for the user to choose.
6. Commit the result files and the page only when the user says so, as with any commit.

## Adding benchmarks for a new public member

The coverage test (`tests/Stringlet.BenchmarkTools.Tests`, `EveryPublicMemberHasAPairOrAReason`) fails until a new
public member has a pair or a `notBenchmarked` entry. Prefer a pair:

- Put it in the `Reference` class for its area (search, equality, slice, split, transform, casing, parse, UTF-8). Each
  class has `[Config(typeof(ReferenceConfig))]`, `[BenchmarkCategory("Reference", "Stringlet")]` and
  `[Params(8, 32, 256)] Length`, unless its input has a natural width.
- Name the two methods `<Member>_string` and `<Member>_Stringlet`.
  - The `_string` method calls the `string` (or `MemoryExtensions`) member on a string built with
    `ReferenceInput.Copy`.
  - For a member `string` lacks, `_string` is the shortest correct code a user would write with `string`.
  - The `_Stringlet` method calls the member on `ReferenceInput.View(...)`, a view in the middle of a longer string.
- Both must return the same result: `PairEqualityTests` checks it.
- Add a variant pair, `<Member>_<Variant>_string` and `<Member>_<Variant>_Stringlet`, for each overload that takes its
  own code path:
  - `String`: a string search value where the main pair uses a char.
  - `IgnoreCase`: `StringComparison.OrdinalIgnoreCase`.
  - `NonAscii`: text ending in `é`, for members that change or compare case, or encode text.

  Overloads that only forward to a measured one need no pair.
- Put a target-specific API under `#if`. A pair missing on a target shows as n/a there; on .NET Framework, use the
  idiomatic replacement for a `string` overload it lacks.
- Use `notBenchmarked` only for members with nothing to measure: ones that read a field or forward to a measured member.
  Give the reason, which the page shows.

Then run the new pair: `run --filter "*.<Class>.<Member>_*"`, after the user has committed. Running only `render` without
new results leaves its cells as "—" (not yet measured), which is fine for CI.

## Commands

- `affected [--base <ref>]`: list the members and benchmarks a change reaches.
- `run (--affected | --all | --filter <glob>...) [--targets net48,net8.0,net10.0] [--allow-dirty] [--dry] [--accept-machine]`:
  - `--all` takes about 8 h 20 min (about 15 s per case; see the table in `docs/benchmarks.md`).
  - `--dry` uses BenchmarkDotNet's Dry job to check that the benchmarks run, and stores nothing.
  - `--accept-machine` replaces the recorded machine. Only use it when the user has moved the benchmarks to a new machine
    on purpose; results from two machines must not share a table.
- `merge <folder> --target <tfm>`, `render`, `check [--no-stale]`: the steps `run` does after measuring. `check` also
  warns about members whose stored results predate a change to their code.

CI never runs benchmarks. It only checks coverage, explanations and that the page matches the stored results.
