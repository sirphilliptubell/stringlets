# Replace and ReplaceLineEndings: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## Replace(string, string): short new values written directly

**Kept (.NET Framework, `STRINGLET_UNSAFE`):** `StringFactory.Copy` copies one checked span into another with
`Buffer.MemoryCopy` on .NET Framework (a plain `CopyTo` elsewhere, inlined), and `BuildReplacement` uses it for the
text between matches and for longer new values. Two rounds on net48: 32 265.8-267.6 ns against 312.7-314.2; 256
1096-1115 against 1522-1527 (string 1086-1107: now level); 8 level.

## Replace(char, char) (2.7x string at 8, 2.9x at 32, 2.4x at 256)

**Kept (`STRINGLET_UNSAFE`):** once `IndexOf` has found a match, `ReplacePinned` builds the result from the pinned string,
four characters at a time with bit arithmetic and no branch per character, instead of indexing two portable spans. Two
rounds on net48, ns: 8 9.1-9.2 against 18.9-19.5 (string 7.0); 32 35-36 against 157-158 (54-58); 256 170-194 against
712-719 (314-348).

A probe with other text gained everywhere too: at 256, a match at every other character 155 against 515, one per 60
characters 170 against 439. Text without a match, which never reaches the new code, also got faster (8 12 against 22,
256 39 against 51); the 8-character benchmark is such a text.

**Tried, not kept:** finding the first match in the pinned string too, below 64 characters: text without a match got 2-5 ns
slower at most lengths (8 24 against 19 in the benchmark).
