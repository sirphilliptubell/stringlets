# Spec Delta

## Purpose

Keeps the library's source readable in small pieces: everything about one member family in one folder, and code for
one runtime in files of its own, so that a person or an agent can load only what a task needs.

## ADDED Requirements

### Requirement: One folder per member family
Each restructured member family SHALL have its own folder holding its public members, shared code, runtime-specific code and attempt logs. The public members, their documentation and the choice between algorithms by length SHALL be in the family's main files, not in runtime-specific ones.

#### Scenario: Working on one member
- **WHEN** someone opens the `Replace` family's folder
- **THEN** it holds the family's public members, its fast paths for every runtime and what was tried before

#### Scenario: Choosing by length
- **WHEN** a member uses different algorithms for short and long text
- **THEN** the thresholds and the branch between them are in the main file

### Requirement: Runtime-specific files compile for one runtime group
A file whose name ends in a runtime suffix SHALL compile only for the runtimes that suffix stands for, through one condition around the whole file. A test SHALL fail when a suffixed file's condition is missing or does not match its suffix.

#### Scenario: Wrong condition
- **WHEN** a file with the .NET Framework suffix is guarded by a .NET 8 condition
- **THEN** the layout test fails and names the file

#### Scenario: Unknown suffix
- **WHEN** a file in a family folder ends in a runtime suffix the layout does not define
- **THEN** the layout test fails and names the file

#### Scenario: Embedded build
- **WHEN** a project embeds the library's source instead of referencing the package
- **THEN** each suffixed file compiles there for the same runtimes as in the package

### Requirement: Conditions never split a method
In a family folder, a conditional-compilation branch SHALL hold whole members or whole statements. It SHALL NOT end one member and begin another.

#### Scenario: Reading a method
- **WHEN** a reader follows a method in a family folder from its signature to its closing brace
- **THEN** both are under the same condition

### Requirement: Attempt logs live with the code
Each family's attempts SHALL be recorded in its folder: those about .NET Framework only in a separate log, all others in the main log. The central index SHALL say where each family's log is and keep the attempts that concern the whole library.

#### Scenario: Looking up past attempts
- **WHEN** someone is about to tune a restructured family for .NET 10
- **THEN** the family's main log holds every past attempt for .NET 8 and .NET 10, without the .NET Framework-only ones

#### Scenario: Family not yet moved
- **WHEN** someone looks for the attempts of a family that has no folder yet
- **THEN** the index points to the topic log that still holds them

### Requirement: A move does not change compiled code
A change that only moves or regroups library code SHALL leave every method's compiled code unchanged on every target, with unsafe code on and off, except for the order in which independent static initializers run. A tool SHALL compare two builds and name each member that differs.

#### Scenario: Pure move
- **WHEN** a family is moved to its folder and the builds before and after are compared
- **THEN** the tool reports no differing member

#### Scenario: Accidental edit
- **WHEN** a statement changes during a move
- **THEN** the tool fails and names the member and the target

#### Scenario: Static initializers in another order
- **WHEN** a move makes a type's static initializers run in another order, and nothing else changes
- **THEN** the tool reports the static constructor as reordered, without failing, so that the person moving the code checks that no initializer reads another field
