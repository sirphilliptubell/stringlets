# stringlet-embedding Specification

## Purpose

Lets library authors compile Stringlet into their own assembly as a private implementation detail, so their users see
neither a Stringlet package dependency nor Stringlet types in the library's public API.

## Requirements

### Requirement: Embedding package
A package with ID `Stringlets.Embedded` SHALL add the Stringlet source to the compilation of any SDK-style C# project
that references it. Referencing it SHALL take one `PackageReference` with `PrivateAssets="all"` (the form
`dotnet add package` writes, since the package is a development dependency) and no other required configuration.

#### Scenario: One-line embedding
- **WHEN** a netstandard2.0 class library that already references `System.Memory` adds only `<PackageReference Include="Stringlets.Embedded" Version="x" PrivateAssets="all" />`
- **THEN** code in that library can declare and use `Stringlet` values, and the project builds

#### Scenario: Not flowed to consumers
- **WHEN** that library is packed
- **THEN** its package lists no dependency on `Stringlets` or `Stringlets.Embedded`

### Requirement: Warning when the reference would flow
When `Stringlets.Embedded` is referenced without `PrivateAssets="all"`, the build SHALL report warning STRINGLET104
explaining that packages built from the project would depend on it, and showing the corrected reference.

#### Scenario: Hand-written reference without PrivateAssets
- **WHEN** a library references `Stringlets.Embedded` without `PrivateAssets` and is built
- **THEN** the build succeeds with warning STRINGLET104

### Requirement: Internal by default
By default every embedded type SHALL be `internal`, so no Stringlet type appears in the consuming assembly's public API.

#### Scenario: Public surface stays clean
- **WHEN** a library embeds Stringlet with default settings and is built
- **THEN** the library's assembly exposes no public type that came from Stringlet

#### Scenario: Usable inside the library
- **WHEN** a public method of the library parses its input with `Stringlet` internally and returns a `string`
- **THEN** it compiles and returns the same result as the packaged `Stringlet` library would

### Requirement: Configurable accessibility
The MSBuild property `StringletAccessibility` SHALL accept `internal` (default) or `public`. With `public`, the
embedded types that are public in the `Stringlets` package SHALL be public in the consuming assembly. Any other value
SHALL produce a build error naming the property and the allowed values.

#### Scenario: Public on request
- **WHEN** the consumer sets `<StringletAccessibility>public</StringletAccessibility>`
- **THEN** `Stringlet` is a public type of the consuming assembly

#### Scenario: Invalid value
- **WHEN** the consumer sets `<StringletAccessibility>protected</StringletAccessibility>`
- **THEN** the build fails with an error that names `StringletAccessibility` and lists `internal` and `public`

### Requirement: Configurable namespace
Embedded types SHALL be placed in the namespace given by the MSBuild property `StringletNamespace`. When it is not set,
they SHALL use the project's root namespace, and `Stringlets` if the project has none. An invalid namespace SHALL
produce a build error naming the property.

#### Scenario: Default namespace
- **WHEN** a project with root namespace `MyCsv` embeds Stringlet without setting `StringletNamespace`
- **THEN** the embedded type is `MyCsv.Stringlet`

#### Scenario: Explicit namespace
- **WHEN** the consumer sets `<StringletNamespace>MyCsv.Text</StringletNamespace>`
- **THEN** the embedded type is `MyCsv.Text.Stringlet`

#### Scenario: Two embedding libraries with shared internals
- **WHEN** library `A` embeds Stringlet, grants `InternalsVisibleTo` to library `B`, and `B` also embeds Stringlet, both with default settings
- **THEN** both libraries build without type-conflict warnings or errors

### Requirement: Implicit namespace import
The package SHALL add a global using for the embedded namespace in projects using C# 10 or later, unless the consumer
sets `<StringletImplicitUsing>false</StringletImplicitUsing>`.

#### Scenario: Explicit namespace imported
- **WHEN** the consumer sets `StringletNamespace` to `MyCsv.Text` and declares `Stringlet s = "x";` in namespace `MyCsv.Parsing` with no `using`
- **THEN** it compiles

#### Scenario: Opt out
- **WHEN** the consumer also sets `<StringletImplicitUsing>false</StringletImplicitUsing>`
- **THEN** no global using is added

### Requirement: Same behaviour as the package
For a given target framework, embedded Stringlet SHALL behave exactly like the `Stringlets` package build for the
closest matching target, including equality, hashing, splitting, casing and allocation behaviour.

#### Scenario: Shared test suite
- **WHEN** the Stringlet test suite is compiled against an embedded copy and run on .NET Framework 4.8, net8.0 and net10.0
- **THEN** every test passes, as it does against the package

### Requirement: Consumer build settings respected
Embedded source SHALL compile without warnings under the consumer's settings, including warnings-as-errors, the
highest analysis level, nullable reference types on or off, and implicit usings on or off. Embedded files SHALL be
marked as generated code so the consumer's analyzers skip them.

#### Scenario: Strict consumer
- **WHEN** a consumer with `TreatWarningsAsErrors`, `AnalysisLevel` `latest-all` and nullable disabled embeds Stringlet
- **THEN** the project builds with no diagnostics originating from embedded files

### Requirement: Supported consumer targets
Embedding SHALL work in projects targeting netstandard2.0, netstandard2.1, .NET Framework 4.6.2 and later, and .NET 6
and later. Members that depend on runtime types (for example `Rune` or `System.Text.Json`) SHALL be present exactly when
those types are available to the consumer's target.

#### Scenario: Untested framework versions still build
- **WHEN** projects targeting netstandard2.1, net7.0 and net9.0 embed Stringlet
- **THEN** they build without errors or warnings

### Requirement: Language version diagnostic
When the consumer's C# language version is below the minimum the embedded source needs, the package SHALL emit no
source and SHALL report one build error that names the required version and how to set `LangVersion`.

#### Scenario: Default netstandard2.0 language version
- **WHEN** a netstandard2.0 project that leaves `LangVersion` at its default (C# 7.3) embeds Stringlet
- **THEN** the build fails with a single error telling the user to set `LangVersion` to the minimum version or later

### Requirement: Required package diagnostic
When the consumer's target lacks types the embedded source needs (span types from `System.Memory`, or `ValueTuple` from
`System.ValueTuple` on .NET Framework 4.6.x) and they are not referenced, the package SHALL emit no source and SHALL
report one build error naming the package to reference directly. The embedding package SHALL declare no dependencies.

#### Scenario: Missing System.Memory
- **WHEN** a netstandard2.0 project without a `System.Memory` reference embeds Stringlet
- **THEN** the build fails with a single error that names the `System.Memory` package

#### Scenario: .NET Framework 4.6.2 with System.Memory and System.ValueTuple
- **WHEN** a net462 project references `System.Memory` and `System.ValueTuple` and embeds Stringlet
- **THEN** it builds without errors or warnings

### Requirement: Polyfill coexistence
Attribute polyfills the embedded source needs SHALL be emitted only when the target lacks them, and the consumer SHALL
be able to turn them off with `<StringletEmbedPolyfills>false</StringletEmbedPolyfills>` when they supply their own.

#### Scenario: Consumer has its own polyfills
- **WHEN** a netstandard2.0 consumer that defines its own nullable and overload-resolution-priority attributes sets `StringletEmbedPolyfills` to `false`
- **THEN** the project builds without duplicate-type errors

### Requirement: Analyzer and code fix with embedding
The embedding package SHALL include the Stringlet analyzer and `.AsSpan()` code fix, and they SHALL recognise the
embedded `Stringlet` type in whatever namespace it was placed.

#### Scenario: Boxing flagged under a renamed namespace
- **WHEN** a consumer embeds Stringlet in namespace `MyCsv.Text` and passes a `Stringlet` to a method with `object` and `ReadOnlySpan<char>` overloads
- **THEN** STRINGLET001 is reported and the code fix inserts `.AsSpan()`

### Requirement: Embedding documentation
`docs/embedding.md` SHALL explain how to embed Stringlet step by step: the one-line reference with `PrivateAssets="all"`, each
MSBuild property, the language-version and required-package requirements, and ILRepack `/internalize` as an alternative. It SHALL recommend
setting `StringletNamespace` explicitly to a namespace the library owns, and say why.

#### Scenario: Documentation walkthrough
- **WHEN** a reader follows `docs/embedding.md` in a new netstandard2.0 library
- **THEN** the library builds and uses `Stringlet` internally

#### Scenario: Namespace recommendation
- **WHEN** a reader reads the embedding section
- **THEN** it recommends setting `StringletNamespace` (for example `MyCsv.Internal`) and explains that this avoids clashes with the library's own types, with other libraries that embed Stringlet, and with the public `Stringlets` package

### Requirement: End-to-end verification
The repository SHALL contain a test project that proves embedding works the way a real library and its users see it:
a sample library embeds Stringlet, is packed, and is consumed as a package by a sample application.

#### Scenario: Application uses the library
- **WHEN** a sample application references the packed sample library and calls its public API
- **THEN** it builds, runs and gets the expected results, and its restored package graph contains no Stringlet package

#### Scenario: Stringlet is hidden from the application
- **WHEN** the sample application tries to use the embedded `Stringlet` type from the sample library
- **THEN** compilation fails because the type is inaccessible

#### Scenario: Side by side with the public package
- **WHEN** the sample application also references the `Stringlets` package and uses `Stringlets.Stringlet` itself
- **THEN** it builds and runs, and both the application's and the library's Stringlet work
