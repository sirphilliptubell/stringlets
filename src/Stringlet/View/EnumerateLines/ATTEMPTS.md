# EnumerateLines: attempted improvements

What was tried on .NET 8, .NET 10 or every runtime, oldest first. New entries go at the end.
[How to read the entries](../../../../attempted-improvements/README.md).

`EnumerateLines` (item 42) was measured together with `EnumerateSplit`:
[Split](../Split/ATTEMPTS.md), "EnumerateSplit and EnumerateLines".

## No view stored for each line (.NET 10: 1.1x string at 8 and 32)

**Kept (every runtime):** the enumerator keeps the text once, and the current line and the rest as numbers over it; `Current` makes the view.
It stored two views on every line. `ReadLines` gained from the same ([its log](../ReadLines/ATTEMPTS.md)). Two rounds, ns, after against
before (string):

| | 8 | 32 | 256 |
|---|---|---|---|
| .NET Framework | 35 / 35 (49-50) | 73-75 / 94-98 (134-140) | 520-524 / 774-1050 (816-838) |
| .NET 8 | 8 / 8 (9) | 44 / 44 (48-50) | 304-312 / 300-305 (352-358) |
| .NET 10 | 5.0 / 5.2-5.4 (4.5-4.9) | 36-38 / 39-40 (33-34) | 270 / 271-279 (261-268) |
