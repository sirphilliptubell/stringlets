#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>Spec stringlet-core ("Clamped slicing and the extension don't allocate"); also runs against the netstandard2.0 build.</summary>
public class LeftRightAllocationTests
{
    private const string Source = "quick brown fox";
    private static long sink;

    [Test]
    public async Task LeftRightAndAsStringletDoNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            Stringlet s = Source.AsStringlet(6, 5);
            sink += s.Left(3).Length + s.Right(100).Length + Source.AsStringlet().Left(5).Length + Source.AsStringlet(10).Right(2).Length;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
