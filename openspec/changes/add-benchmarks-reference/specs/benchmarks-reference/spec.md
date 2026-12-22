## Purpose

A benchmark reference that times every public Stringlet member against its Microsoft counterpart on each measured
target framework, stores the results as data, flags members slower than their counterpart, and is kept current by
re-running only the benchmarks a change affects.

## ADDED Requirements

### Requirement: Every public member is benchmarked or excused
Every public member name of the types the reference covers SHALL have a benchmark pair (its counterpart and the Stringlet member) or an entry stating why it is not benchmarked. Types not yet covered SHALL be listed as such. A test SHALL fail when a covered type's public member has neither, or when an entry names a member that does not exist. This change covers `Stringlet`.

#### Scenario: New member without a benchmark
- **WHEN** a public member is added to `Stringlet` with no benchmark and no entry
- **THEN** the coverage test fails and names the member

#### Scenario: Stale entry
- **WHEN** an entry excuses a member that has been removed
- **THEN** the coverage test fails and names the entry

#### Scenario: Member that only reads a field
- **WHEN** a member such as `Start` only returns a stored value
- **THEN** it may be listed as not benchmarked, with that reason, and the page shows the reason

### Requirement: Benchmarks compare against the counterpart
Each benchmark pair SHALL time the counterpart, the `string` (or BCL) member that a mirrored member mirrors, or for an addition the code a user would write with `string` to get the same result, and the Stringlet member on a view that does not start at index 0 of its string, on the same characters. Both SHALL produce the same result. The reference SHALL measure lengths 8, 32 and 256 unless the input has a fixed natural length.

#### Scenario: Mirrored member
- **WHEN** `IndexOf(char)` is benchmarked
- **THEN** its baseline is `string.IndexOf(char)` on a string with the same characters

#### Scenario: Addition
- **WHEN** `Before(char)` is benchmarked
- **THEN** its baseline is the `IndexOf` plus `Substring` code that gives the same text, and the page marks it as an idiomatic equivalent

### Requirement: Separate paths are measured separately
A member SHALL have a further benchmark pair for each overload that takes a separate code path: a string search value where the main pair uses a char, `OrdinalIgnoreCase` where the main pair is ordinal, and non-ASCII text for members that change or compare casing. Overloads that only forward to a measured overload need no pair of their own.

#### Scenario: Ignore-case search
- **WHEN** a member accepts `StringComparison.OrdinalIgnoreCase`
- **THEN** the reference has an ignore-case pair for it as well as the ordinal one

### Requirement: Results are stored per case with provenance
Results SHALL be stored in the repository as data, one file per target framework, one entry per benchmark case (method and length), each with its mean, error, allocated bytes, runtime version, date and the commit measured. The machine SHALL be recorded once per file. Merging a run SHALL replace only the cases that run measured.

#### Scenario: Partial re-run
- **WHEN** only the `Trim` benchmarks are re-run on net10.0 and merged
- **THEN** the `Trim` entries in the net10.0 file change and every other entry is unchanged

#### Scenario: Different machine
- **WHEN** a run reports a machine different from the one recorded in the file
- **THEN** the merge reports the difference instead of mixing the results silently

### Requirement: Runs measure committed code
A run SHALL refuse to start while the library's source has uncommitted changes, unless explicitly allowed. Results from an allowed run SHALL be marked as measured on uncommitted code.

#### Scenario: Dirty working tree
- **WHEN** a run starts with an uncommitted change under `src/Stringlet`
- **THEN** it stops with a message naming the changed files, measuring nothing

### Requirement: Re-run only what a change affects
The tooling SHALL list the benchmarks a set of source changes affects: the benchmarks of every public member that can reach a changed method, directly or through internal helpers, and print the filter that runs them. Changes outside the library's source SHALL affect nothing. A change it cannot resolve to members SHALL select every benchmark of the containing type.

#### Scenario: Shared helper changed
- **WHEN** a diff changes an internal helper used by ignore-case `Equals` and `IndexOf`
- **THEN** the list includes both members' benchmarks and excludes unrelated ones such as `PadLeft`

#### Scenario: Docs-only change
- **WHEN** a diff changes only files outside `src/Stringlet`
- **THEN** the list is empty

### Requirement: Slower results need an explanation
A case SHALL be flagged when its mean exceeds the counterpart's by more than 10% and by more than 2 ns, after allowing for both errors, or when it allocates more bytes than the counterpart. Every flagged member SHALL have an explanation in the coverage list, and no explanation SHALL remain for a member that is no longer flagged. A check SHALL fail otherwise.

#### Scenario: Small fixed overhead
- **WHEN** a member takes 8.1 ns against the counterpart's 6.1 ns
- **THEN** it is not flagged

#### Scenario: Unexplained regression
- **WHEN** a merged result is 25% and 40 ns slower than its counterpart and has no explanation
- **THEN** the check fails and names the member and case

### Requirement: The reference page is generated
`docs/benchmarks-reference.md` SHALL be generated from the stored results and the coverage list, never edited by hand. It SHALL name the machine, give per type one row per member with the ratio to the counterpart at each length for each target, mark flagged cells with a link to their explanation, list members not benchmarked with reasons, and show types not yet measured. A test SHALL fail when the page differs from what the stored results generate.

#### Scenario: Hand edit
- **WHEN** someone edits a number in the page by hand
- **THEN** the page test fails

#### Scenario: Member without results
- **WHEN** a member has benchmarks but no stored result for a target
- **THEN** its cell for that target reads "not yet measured"

### Requirement: The page marks faster and slower results
The page SHALL mark a member's cell as much faster when at some length the Stringlet member takes at most half its counterpart's time beyond both measurement errors, or as faster when it beats the counterpart by the flag rule's margins (10% and 2 ns), and in either case only when no length is flagged. The detailed times SHALL mark each Stringlet time and allocation that is better or worse than its counterpart's.

#### Scenario: Much faster member
- **WHEN** a member takes at most half its counterpart's time beyond the measurement error at some length, and no length is flagged
- **THEN** its cell carries the much-faster mark

#### Scenario: Faster member
- **WHEN** a member is more than 10% and 2 ns faster at some length, but never takes at most half the time, and no length is flagged
- **THEN** its cell carries the faster mark

#### Scenario: Allocation in the detailed times
- **WHEN** a Stringlet member allocates nothing where its counterpart allocates
- **THEN** its byte count in the detailed table carries the much-better mark; fewer bytes but some carry the better mark, and more bytes the worse mark

### Requirement: Timings never gate CI
CI SHALL run the coverage, explanation and page checks, and SHALL NOT run benchmarks or fail on stale results. Staleness, a stored result older than the last change to the source it measures, SHALL be reported locally as a warning.

#### Scenario: Source changed after the last run
- **WHEN** a member's implementation changes and its results are not re-run
- **THEN** CI passes and the local check warns that its results are stale

### Requirement: Targets measured
The reference SHALL measure .NET Framework 4.8 (the netstandard2.0 build, on Windows), .NET 8 and .NET 10. Members that do not exist on a target SHALL show as not applicable there.

#### Scenario: Member missing on a target
- **WHEN** a member exists only on .NET 8 and later
- **THEN** its .NET Framework cell reads "n/a"
