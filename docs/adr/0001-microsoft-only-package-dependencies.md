# 0001. The package depends only on Microsoft-published packages

- **Status:** Accepted
- **Date:** 2026-12-18

## Context

Stringlet is a low-level building block meant to replace `string` in hot paths of any kind of application. Every
package it depends on is pulled into every consumer's dependency graph. Third-party dependencies there bring version
conflicts, extra supply-chain risk and licensing questions, and they make the library harder to adopt in companies
that vet each dependency.

## Decision

The published Stringlets package (and the analyzer it ships) may depend only on NuGet packages published by
Microsoft, such as `System.Memory` and `System.Runtime.CompilerServices.Unsafe`.

This covers what ends up as a dependency of the package, i.e. what consumers get. It does not cover:

- build-time tooling referenced with `PrivateAssets="all"`, which never reaches consumers (for example MinVer for
  versioning);
- test and benchmark projects (for example TUnit, CsCheck, BenchmarkDotNet), which are not packed.

If a feature seems to need a third-party package, implement the needed part ourselves or leave the feature out.

## Consequences

- Consumers get a dependency graph of Microsoft packages only; on modern targets it is empty.
- We sometimes write code a library would have given us (for example the ordinal casing tables and the legacy
  hashing port used on older targets).
- Reviewers should check the packed `.nuspec` dependency list when a `PackageReference` is added to `src/`.
