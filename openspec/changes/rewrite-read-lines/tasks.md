# Tasks

## 1. Allocation tests first

- [ ] 1.1 In `tests/Stringlet.Tests/LineReadingTests.cs`, under `#if NET8_0_OR_GREATER`, add the three scenarios of the
  "Fixed cost per call" requirement, measured with `GC.GetAllocatedBytesForCurrentThread` after a warm-up call; confirm
  they fail on the current code (sync over 96 bytes, async over 160, ready `MoveNextAsync` allocating or not completed)

## 2. One class for the synchronous reader (D1)

- [ ] 2.1 Make `LineBlockBuffer` a mutable struct used through `ref`, renting its array on first use; the existing
  line-reading tests (short reads, cross-block CRLF, long lines, block size) pass on every target
- [ ] 2.2 Replace `ReaderLineSequence` and `LineReaderEnumerator` with `LineReader`, its own enumerator for a caller's
  reader; `FileLineSequence` creates one per enumeration; the ownership, single-enumeration, early-stop and file tests
  pass and the synchronous allocation test passes
- [ ] 2.3 Build, run the full suite (including the net48 and Embedded tests); after the user approves the commit, run
  `run --filter "*.StringletSplitReference.ReadLines_*"` on all three targets and report the before and after ratios

## 3. Hand-written async enumerator (D2)

- [ ] 3.1 Replace `ReadLinesCoreAsync` and `AsyncReaderLineSequence` with `AsyncLineReader`: synchronous completion for
  ready lines and completed reads, an `async` slow path only for pending reads, token linking only when both tokens can
  be canceled; the async allocation and ready-line tests pass
- [ ] 3.2 Add a test that a reader whose `ReadAsync` stays pending honors a token canceled meanwhile and that
  `DisposeAsync` after early exit returns cleanly; the existing cancellation tests for both tokens pass
- [ ] 3.3 Build, run the full suite; after the user approves the commit, run
  `run --filter "*.StringletSplitReference.ReadLinesAsync_*" --targets net8.0,net10.0` and report the ratios

## 4. .NET Framework searches (D3)

- [ ] 4.1 Under `#if !NET6_0_OR_GREATER`, search the block string with `IndexOfAny(char[], int)` in `TryNextLine` and
  scan the array backwards in `Publish`; the line-reading tests pass on net48 and in the NetStandard test project
- [ ] 4.2 Build, run the full suite; after the user approves the commit, run
  `run --filter "*.StringletSplitReference.ReadLines_*" --targets net48` and report the ratios

## 5. Wrap-up

- [ ] 5.1 Run the benchmark tool's `affected` command and confirm it lists only pairs already re-run in 2.3, 3.3 and
  4.2 (re-run any other it lists, asking first if over 15 minutes); render the reference and report what is still
  flagged or slower, with numbers
- [ ] 5.2 For any `ReadLines`/`ReadLinesAsync` case still flagged, write the explanation in `benchmarks/coverage.json`
  only after the user agrees it is the fixed block-and-enumerator cost; `check` passes for these members

## Workflow follow-up

- Archive and sync the `line-reading` spec once the user asks (`/opsx:archive`).
- Round 1's task 3.4 points here.
