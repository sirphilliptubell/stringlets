# Regular expressions

Attempts in the order they were tried. Entries from the first loop (.NET 10) refer to its work list by item
number, in [README.md](README.md); later entries name their goal in their heading. Ratios are Stringlet time /
BCL time at 8 / 32 / 256 characters.

## Split(Regex) (item 10)

**Goal:** 1.77x at 8 characters. The input has no match, so the cost was renting a 16-element pooled array (and
clearing it on return) to hold one piece.

**Kept:** `ToArray` takes the first match before renting anything, and returns the whole view as a one-element array
when there is none, or when `count` is 1. Quick run: 8 characters 0.82x (the committed code read 1.84x in the same
session), 32 and 256 unchanged.

**Tried, not kept:** the pieces' bounds on the stack (`IntBuffer`, 16 pieces before it rents) and an exact-size array
for every input, removing the pooled `Stringlet[]`: 1.35x at 8, 0.89x at 32, 0.91x at 256, against 1.84x / 0.90x /
0.86x for the committed code. The early return does better at 8 and is simpler.

**Measuring note:** on this pair, quick runs read 32 and 256 characters at about 0.9x where the stored full run says
0.71x and 0.62x, for the same code. Comparing a quick run with the stored ratio made both attempts look like
regressions at first; compare against a quick run of the committed code instead (`git stash`, run, `git stash pop`).

## Split(Regex) on .NET Framework (2.2x string at 8)

**Kept (netstandard2.0 build):** the same early return, and a loop over the `Match` objects instead of the enumerator over the matches'
enumerator. Two rounds on net48, ns: 8 248-252 against 464-535 (string 214-218); 32 2048-2064 against 2190-2208 (2020-2059); 256
15726-15862 against 16433-16566 (16032-16405).

**Tried, not kept:** the loop in a method of its own, so that text without a match clears fewer locals: 8 more at 8 (241 against 250),
nothing at 32 and 256. It would need a second copy of the method around it.
