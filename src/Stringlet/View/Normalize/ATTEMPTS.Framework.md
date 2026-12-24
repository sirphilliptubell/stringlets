# Normalize and IsNormalized: attempted improvements on .NET Framework

What was tried for .NET Framework only, oldest first. [ATTEMPTS.md](ATTEMPTS.md) may also hold .NET Framework numbers,
in entries that cover several runtimes. New entries go at the end.

## IsNormalized and Normalize on .NET Framework (52-55x string at 256)

`string.IsNormalized` on .NET Framework is nearly free for ASCII text: the string caches whether it is ASCII. A view
of part of a string can't use that flag, so it scans.

**Kept (`STRINGLET_UNSAFE`):** the scan (`IsAsciiView`) reads eight characters at a time as two 64-bit values from the
pinned string, after checking the copied fields against their own string. Two rounds on net48 against the committed
code: IsNormalized 32 8.0-8.8 ns against 20.6-21.1, 256 20.6-20.7 against 150.2-151.3; Normalize 32 12.3-12.4
against 24.8-25.9, 256 27.2-27.6 against 150.3-150.9 (string about 3 ns at every length). Non-ASCII text gains too:
IsNormalized at 256 600 against 729-734, Normalize 1088-1109 against 1217-1249. 8 level.
