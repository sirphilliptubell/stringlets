# api-doc-examples Specification

## Purpose

Shows how to call each of Stringlet's additions through a short example in its XML documentation, and keeps every
example compiling, running and accurate.

## Requirements

### Requirement: Additions carry an example
Every public member of `Stringlet` without a namesake on `string` or among the `ReadOnlySpan<char>` extension methods,
every public member of `StringletBuilder` or `ValueStringletBuilder` without a namesake on `StringBuilder`, and every
public member of `StringletDictionary<TValue>` without a namesake on `Dictionary<string, TValue>` SHALL have an
`<example>` in the XML documentation of at least one of its overloads. Every public type SHALL have one on the type.

#### Scenario: An addition on Stringlet
- **WHEN** the XML documentation of `Stringlet.Left` is read
- **THEN** one of its overloads has an `<example>` that shows a call and its result

#### Scenario: A member that mirrors string
- **WHEN** `Stringlet.IndexOf` is checked for coverage
- **THEN** it needs no example, because `string` has a member of that name

#### Scenario: A new public type
- **WHEN** the XML documentation of `StringletPool` is read
- **THEN** the type has an `<example>`

### Requirement: Exemptions are explicit
A member or type that would need an example under "Additions carry an example" but mirrors a .NET member under
another name or on another type SHALL be exempt only when it is listed with the member or type it mirrors. Enumerator
and enumerable types returned by an addition SHALL be exempt, because the addition's example covers them.

#### Scenario: Mirrored on another type
- **WHEN** `Stringlet.AsSpan` is checked for coverage
- **THEN** it passes only because it is listed as mirroring `MemoryExtensions.AsSpan(string)`

#### Scenario: Enumerator type
- **WHEN** `BetweenEnumerator` is checked for coverage
- **THEN** it needs no example of its own

### Requirement: Coverage is checked automatically
A test SHALL fail when an addition, found by comparing the public API with the .NET types it mirrors, has no example
and is not exempt. A test SHALL also fail when an exemption names a member that no longer exists. The failure message
SHALL name each member at fault.

#### Scenario: New addition without an example
- **WHEN** a public method `Stringlet.Middle(int)` is added without an `<example>`
- **THEN** the coverage test fails and names `Stringlet.Middle`

#### Scenario: Stale exemption
- **WHEN** an exempt member is removed from the public API
- **THEN** the coverage test fails and names the stale exemption

### Requirement: Example form
Each example SHALL be C# statements in a `<code>` element that compile in a method body with `using Stringlets;` and
the usual `System` namespaces. A result SHALL be shown as `Console.WriteLine(expression); // printed value`, as in the
documentation guides. An example SHALL be a few lines, show one input and its result, and show an edge case only
where the edge case is the member's point.

#### Scenario: Example of Left
- **WHEN** a reader reads the example of `Left`
- **THEN** it reads like `Console.WriteLine("abcde".AsStringlet().Left(2)); // ab`

### Requirement: Examples are true
A test SHALL compile and run every `<example>` in the library's XML documentation, failing when one doesn't compile,
throws, or prints a value other than its `// printed value` comment. The failure message SHALL name the member.

#### Scenario: Wrong result comment
- **WHEN** an example claims `Console.WriteLine(s.Left(2)); // abc` but prints `ab`
- **THEN** the examples test fails and names the member

#### Scenario: Example no longer compiles
- **WHEN** a member used in an example is renamed
- **THEN** the examples test fails with the compiler error and the member whose example broke

### Requirement: New additions include their example
The project's OpenSpec configuration SHALL tell every change that adds a public member to add the member's example in
the same change.

#### Scenario: Planning a new addition
- **WHEN** a change proposing a new public member generates its tasks
- **THEN** the tasks include writing the member's `<example>`
