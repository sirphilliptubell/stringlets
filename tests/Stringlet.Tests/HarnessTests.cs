using System.Threading.Tasks;
using CsCheck;

namespace Stringlets.Tests;

public class HarnessTests
{
    [Test]
    public async Task SliceGeneratorProducesMidStringViews()
    {
        Inputs.Slice.Sample(s => s.View.ToString() == s.Str && s.View.Start == s.Start, iter: 500);
        await Assert.That(new Slice("abcdef", 2, 3).View.ToString()).IsEqualTo("cde");
    }

    [Test]
    public async Task AsciiSliceGeneratorIsMostlyAsciiWithEachFoldingCharacter()
    {
        int all = 0, total = 0;
        var seen = new System.Collections.Generic.HashSet<char>();
        Inputs.AsciiSlice.Sample(s =>
        {
            total++;
            if (s.Source.All(c => c < 0x80)) all++;
            foreach (char c in s.Source) if (Inputs.FoldsToAscii.IndexOf(c) >= 0) seen.Add(c);
        }, iter: 2000, threads: 1);
        await Assert.That(all * 2).IsGreaterThan(total);
        await Assert.That(seen.Count).IsEqualTo(Inputs.FoldsToAscii.Length);
    }

    [Test]
    public async Task DiffDetectsMismatch()
    {
        await Assert.That(() => Diff.Same(() => "a", () => (Stringlet)"b", () => "probe")).Throws<DiffException>();
        Diff.Same(() => "a", () => (Stringlet)"a", () => "probe");
        Diff.Same(() => throw new System.ArgumentException(), () => throw new System.ArgumentException(), () => "probe");
    }

    [Test]
    public async Task DiffRunsSampledPropertyUnderCultures()
    {
        int runs = 0;
        Inputs.Slice.Sample(s => Diff.InCultures(() =>
        {
            System.Threading.Interlocked.Increment(ref runs);
            Diff.Same(() => s.Str.ToUpper(), () => s.View.ToUpper(), () => s.ToString());
        }), iter: 100);
        await Assert.That(runs).IsGreaterThanOrEqualTo(300);
    }
}
