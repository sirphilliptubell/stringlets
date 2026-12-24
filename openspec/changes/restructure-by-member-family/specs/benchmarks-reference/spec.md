# Spec Delta

## ADDED Requirements

### Requirement: Moved code affects nothing
The tooling SHALL decide that a member changed by comparing its code with the same member's code at the measured commit, ignoring its file, its position, comments and whitespace. A member whose code and reached code are the same SHALL NOT be listed as affected or reported as stale.

#### Scenario: Member moved to another file
- **WHEN** a member is moved unchanged to a new file, in a new folder
- **THEN** no benchmark is listed for it, and its stored results are not reported as stale

#### Scenario: Member moved and edited
- **WHEN** a member is moved to a new file and one statement in it changes
- **THEN** that member and the public members that reach it are listed, and members moved with it unchanged are not

#### Scenario: Same text, different overload
- **WHEN** a new overload makes an unedited member call a different method than before
- **THEN** the unedited member is listed

#### Scenario: Type-level attribute
- **WHEN** an attribute is added to a type's declaration
- **THEN** every benchmarked member that reaches that type's members is listed

### Requirement: Affected benchmarks are listed per target
The tooling SHALL list affected members separately for each measured target, comparing the code that target compiles. Running the affected benchmarks SHALL measure, on each target, only the members affected there.

#### Scenario: .NET Framework-only change
- **WHEN** a diff changes only code that the .NET Framework target compiles
- **THEN** members are listed for net48 only, and an affected run measures nothing on net8.0 and net10.0

#### Scenario: Shared change
- **WHEN** a diff changes code that every target compiles
- **THEN** the members that reach it are listed for every target

#### Scenario: Targets narrowed by the user
- **WHEN** an affected run is limited to net8.0
- **THEN** it measures the members affected on net8.0 and no other target

### Requirement: Unsafe code counts as measured code
The tooling SHALL read the source with the same compilation symbols as the measured package build, including the one that enables unsafe code.

#### Scenario: Unsafe fast path edited
- **WHEN** a statement changes in a method that only the unsafe .NET Framework build compiles
- **THEN** the public members that reach that method are listed for net48

#### Scenario: Safe fallback edited
- **WHEN** a statement changes only in the fallback used when unsafe code is off
- **THEN** nothing is listed, since the measured build does not contain it
