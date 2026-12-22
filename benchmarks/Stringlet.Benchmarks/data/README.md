# Benchmark data

`moby-dick.txt` is *Moby-Dick; or, The Whale* by Herman Melville (1851), a public-domain work. The text comes from the
Project Gutenberg eBook #2701, with the eBook header, footer, license and transcriber's note removed.

`source-sample.txt` is this repository's own C# source (`src/Stringlet/*.cs` and `src/Stringlet/Internal/*.cs`,
concatenated in ordinal path order) as of the `netframework-fast-path` change. It is a fixed snapshot, not regenerated
from the current source, so benchmark results stay comparable. It stands in for indented source code: about 14,500
lines, most of them starting with whitespace.
