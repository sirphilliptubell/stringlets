## MODIFIED Requirements

### Requirement: README publishes results
The README SHALL show a results table for the three scenarios (time and allocations for string, Stringlet, and the enumerator variant) and link to `docs/benchmarks.md`. `docs/benchmarks.md` SHALL hold every hand-written benchmark table, the runtime and hardware used, a link to the benchmark source, the command that runs the benchmarks, and a link to the generated per-member reference.

#### Scenario: Headline results in the README
- **WHEN** a reader opens the README
- **THEN** they find the three scenarios' results near the top, with a link to `docs/benchmarks.md`

#### Scenario: Reader can reproduce
- **WHEN** a reader follows the instructions in `docs/benchmarks.md`
- **THEN** they can run the same benchmarks with one command

#### Scenario: Reader finds the per-member reference
- **WHEN** a reader of `docs/benchmarks.md` wants a member that has no hand-written table
- **THEN** a link near the top takes them to the generated reference
