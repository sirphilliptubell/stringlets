#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>Spec source-navigation ("Line position doesn't allocate"); also runs against the netstandard2.0 build.</summary>
public class LinePositionAllocationTests
{
    private const string Source = "first line\r\nsecond line\nthird\rfourth: the token";
    private static readonly Stringlet Token = new(Source, Source.Length - 5, 5);

    private static long sink;

    [Test]
    public async Task LinePositionDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            var (line, column) = Token.GetLinePosition();
            sink += Token.GetLineIndex() + line + column;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
