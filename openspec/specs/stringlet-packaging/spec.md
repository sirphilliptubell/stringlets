# stringlet-packaging Specification

## Purpose

Defines how the Stringlet library is packaged, versioned, and published to NuGet, including which frameworks it targets and how consumers get the type into scope.

## Requirements

### Requirement: Package identity and targets
The library SHALL be published to nuget.org as package ID `Stringlets` (assembly `Stringlets.dll`; namespace `Stringlets`; main type `Stringlet`), containing builds for `netstandard2.0`, `net6.0`, `net8.0`, `net10.0`, and `net11.0`, with an identical public API across all targets except members gated on runtime features (`ISpanFormattable`, JSON converter, alternate lookup).

#### Scenario: Install on .NET Framework
- **WHEN** a .NET Framework 4.8 project references the package
- **THEN** it resolves the netstandard2.0 build and compiles code using Stringlet

### Requirement: Namespace and automatic import
Public types SHALL live in namespace `Stringlets`. The package SHALL add a global using for `Stringlets` to consuming SDK-style projects using C# 10 or later, which consumers SHALL be able to disable with an MSBuild property.

#### Scenario: No using directive needed
- **WHEN** a net8.0 project references the package and declares `Stringlet s = "x";` with no `using`
- **THEN** it compiles

#### Scenario: Opt out
- **WHEN** the consumer sets `<StringletImplicitUsing>false</StringletImplicitUsing>`
- **THEN** no global using is added

### Requirement: Package quality
The package SHALL include XML documentation, nullable annotations, SourceLink, a symbols package, deterministic build output, an MIT license expression, a README, and SHALL declare trimming and AOT compatibility on net8.0 and later without warnings.

#### Scenario: AOT publish
- **WHEN** a net10.0 consumer publishes with Native AOT using Stringlet
- **THEN** no trim or AOT warnings originate from the Stringlet assembly

### Requirement: Versioning and release
Versions SHALL be derived from git tags (starting at 0.1.0). Pushing a `v*` tag SHALL build, test, pack, and publish to nuget.org via Trusted Publishing without a stored API key. Every push and pull request SHALL build and run tests on Windows and Linux for all targets, plus .NET Framework 4.8 on Windows.

#### Scenario: Tagged release
- **WHEN** tag `v0.1.0` is pushed and CI passes
- **THEN** `Stringlets 0.1.0` is published to nuget.org with its symbols package

#### Scenario: Failing tests block release
- **WHEN** a test fails on any target in a tagged build
- **THEN** nothing is published
