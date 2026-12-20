# Spec Delta

## ADDED Requirements

### Requirement: Zero-copy creation from string-backed memory
`Stringlet.TryCreate(ReadOnlyMemory<char>, out Stringlet)` SHALL return true and a view over the same string region (same `OriginalString`, `Start` and `Length`) when the memory is a region of a string, without allocating, on every target.

#### Scenario: Slice of a string
- **WHEN** `TryCreate` is called with `"The quick brown fox".AsMemory(4, 5)`
- **THEN** it returns true, and the result equals `"quick"` with `OriginalString` the same string instance and `Start` 4

#### Scenario: Round trip through AsMemory
- **WHEN** `s` is a slice `"uick B"` of a string and `TryCreate(s.AsMemory(), out t)` is called
- **THEN** it returns true, `t` equals `s`, and `t` has the same `OriginalString` and `Start` as `s`

#### Scenario: Empty region of a string
- **WHEN** `TryCreate` is called with `"abc".AsMemory(1, 0)`
- **THEN** it returns true, and the result is empty, with `OriginalString` that string and `Start` 1

#### Scenario: No allocation
- **WHEN** `TryCreate` is called with a region of a string on net8.0 or later
- **THEN** no managed memory is allocated

### Requirement: Memory not backed by a string
`TryCreate` SHALL return true and `Stringlet.Empty` for empty memory not backed by a string, including `default`. For non-empty memory not backed by a string, it SHALL return false and the null state, without copying or allocating.

#### Scenario: Default memory
- **WHEN** `TryCreate` is called with `default(ReadOnlyMemory<char>)`
- **THEN** it returns true, and the result is empty and not the null state

#### Scenario: Null Stringlet through AsMemory
- **WHEN** `TryCreate` is called with `default(Stringlet).AsMemory()`
- **THEN** it returns true and the result is empty, not the null state

#### Scenario: Array-backed memory
- **WHEN** `TryCreate` is called with `new[] { 'a', 'b' }.AsMemory()`
- **THEN** it returns false, and the result is the null state

#### Scenario: Empty array-backed memory
- **WHEN** `TryCreate` is called with `new char[3].AsMemory(1, 0)`
- **THEN** it returns true, and the result is `Stringlet.Empty`

### Requirement: Creation from any memory
`Stringlet.Create(ReadOnlyMemory<char>)` SHALL return what `TryCreate` returns when it succeeds, and otherwise a Stringlet over a new string holding a copy of the memory's characters.

#### Scenario: String-backed memory
- **WHEN** `Create` is called with `"The quick brown fox".AsMemory(4, 5)`
- **THEN** the result equals `"quick"` with `OriginalString` the same string instance and `Start` 4

#### Scenario: Array-backed memory
- **WHEN** `Create` is called with `new[] { 'a', 'b' }.AsMemory()`
- **THEN** the result equals `"ab"` and `IsWholeString` is true

#### Scenario: Later changes to the array
- **WHEN** `Create` is called with memory over a `char[]`, and the array is then changed
- **THEN** the result's characters are unchanged
