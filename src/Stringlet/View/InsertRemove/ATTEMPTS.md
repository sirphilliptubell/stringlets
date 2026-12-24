# Insert and Remove: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
.NET Framework-only attempts are in [ATTEMPTS.Framework.md](ATTEMPTS.Framework.md).
[How to read the entries](../../../../attempted-improvements/README.md).

## Insert (.NET 8: 1.33x at 8, 1.25x at 32)

**Tried, not kept:** allocating the result with `AllocateForFill` and copying the three parts, instead of
`string.Concat` over three spans. Two rounds: .NET 8 level with the committed code (23.7-24.9 against 23.8-23.9 ns
at 8); .NET 10 about 1 ns slower at 8 and 32.
