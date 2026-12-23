#if NET8_0_OR_GREATER
using System.Collections.Generic;
using System.IO;
#if !STRINGLET_NETSTANDARD
using System.Threading.Tasks;
#endif

namespace Stringlets.Tests;

/// <summary>Spec line-reading ("Fixed cost per call"): what a call allocates besides the block strings.</summary>
public class LineReadingAllocationTests
{
    private const string TwoLines = "first\nsecond";

    private static long sink;

    /// <summary>The bytes of the <see cref="StringReader"/> and the one block string a two-line text reads into.</summary>
    private static long ReaderAndBlock() => Allocations.Measure(() =>
    {
        var reader = new StringReader(TwoLines);
        sink += reader.Peek() + new string('x', TwoLines.Length).Length;
    });

    [Test]
    public async Task SynchronousReadHasASmallFixedCost()
    {
        if (!Environment.Is64BitProcess) return;
        long allocated = Allocations.Measure(() =>
        {
            foreach (Stringlet line in Stringlet.ReadLines(new StringReader(TwoLines))) sink += line.Length;
        });
        await Assert.That(allocated - ReaderAndBlock()).IsLessThanOrEqualTo(96);
    }

#if !STRINGLET_NETSTANDARD
    [Test]
    public async Task AsynchronousReadHasASmallFixedCost()
    {
        if (!Environment.Is64BitProcess) return;
        long allocated = Allocations.Measure(() =>
        {
            IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(new StringReader(TwoLines)).GetAsyncEnumerator();
            // StringReader completes every read synchronously, so every step here completes synchronously too.
            while (e.MoveNextAsync().GetAwaiter().GetResult()) sink += e.Current.Length;
            e.DisposeAsync().GetAwaiter().GetResult();
        });
        await Assert.That(allocated - ReaderAndBlock()).IsLessThanOrEqualTo(160);
    }

    [Test]
    public async Task AReadyLineCostsNothing()
    {
        string text = string.Concat(System.Linq.Enumerable.Repeat("line\n", 1000));
        IAsyncEnumerator<Stringlet> e = Stringlet.ReadLinesAsync(new StringReader(text)).GetAsyncEnumerator();
        await Assert.That(await e.MoveNextAsync()).IsTrue(); // reads the block
        bool allCompleted = true;
        long allocated = Allocations.Measure(() =>
        {
            ValueTask<bool> next = e.MoveNextAsync();
            allCompleted &= next.IsCompletedSuccessfully;
            sink += next.GetAwaiter().GetResult() ? e.Current.Length : 0;
        });
        await e.DisposeAsync();
        await Assert.That(allCompleted).IsTrue();
        await Assert.That(allocated).IsEqualTo(0);
    }
#endif
}
#endif
