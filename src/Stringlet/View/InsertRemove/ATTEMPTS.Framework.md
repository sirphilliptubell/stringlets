# Insert and Remove: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Remove and Insert on .NET Framework (about 7x and 5.5x string)

**Kept (`STRINGLET_UNSAFE`):** as Concat: the fields are copied to locals and checked against their own strings
(including the index and count against the local length), and each `Buffer.MemoryCopy` is bounded by the room left in
`new string('\0', n)`. Two rounds on net48 against the committed code:
- Remove: 8 23.7-24.9 ns against 90.8-91.4; 32 24.4-26.3 against 93.0-94.6; 256 34.5-35.7 against 107.7-130.5
  (string 8-12 / 12 / 24-25).
- Insert: 8 44.0-46.0 against 125.5-126.5; 32 46.4-49.4 against 128.3-128.8; 256 69.3-70.1 against 154.5-163.6
  (string 18-19 / 18-21 / 45-47).

## Insert: fixed costs (2.3x string at 8)

**Kept:** as Concat of two views: `InsertFramework` takes the inserted view by reference, and the portable branch is out of
line (`InsertSpans`), so `Insert` has no large locals for .NET Framework to clear on every call. Two rounds on net48, ns:
8 37 against 48-50 (string 19-21); 32 44-45 against 50-57 (21-23); 256 67 against 77-95 (47-51). A probe of every pair of
lengths from 0, 1, 4, 16, 128 and 1000 gained 5-10 ns each.

**Tried, not kept:** the same for `Remove`: 8 and 32 level, 256 40-44 against 36-38. Its portable branch has fewer locals, and
it takes no other view.
