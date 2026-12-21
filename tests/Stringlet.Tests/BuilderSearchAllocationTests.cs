#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>Spec stringlet-builder ("Searching a builder doesn't allocate"); also runs against the netstandard2.0 build.</summary>
public class BuilderSearchAllocationTests
{
    private const StringComparison IgnoreCase = StringComparison.OrdinalIgnoreCase;
    private static long sink;

    [Test]
    public async Task StringletBuilderSearchesDoNotAllocate()
    {
        StringletBuilder b = new StringletBuilder().Append((Stringlet)"Content-Type: text/plain; ").Append((Stringlet)"charset=UTF-8");
        b.IndexOf("charset", IgnoreCase); // warm the pool
        long allocated = Allocations.Measure(() =>
        {
            sink += b.IndexOf("CHARSET", IgnoreCase) + b.IndexOf("plain") + b.LastIndexOf("t", IgnoreCase) + b.LastIndexOf(';') + b.IndexOf('=', 3);
            sink += (b.Contains("utf-8", IgnoreCase) ? 1 : 0) + (b.StartsWith("content-type", IgnoreCase) ? 1 : 0) + (b.EndsWith("utf-8", IgnoreCase) ? 1 : 0);
            sink += (b.Equals("CONTENT-TYPE: TEXT/PLAIN; CHARSET=UTF-8", IgnoreCase) ? 1 : 0) + (b.Equals("x", StringComparison.Ordinal) ? 1 : 0);
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task ValueStringletBuilderSearchesDoNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            var v = new ValueStringletBuilder(stackalloc char[64]);
            v.Append("Content-Type: text/plain; charset=UTF-8");
            sink += v.IndexOf("CHARSET", IgnoreCase) + v.IndexOf("plain") + v.LastIndexOf("t", IgnoreCase) + v.LastIndexOf(';') + v.IndexOf('=', 3);
            sink += (v.Contains("utf-8", IgnoreCase) ? 1 : 0) + (v.StartsWith("content-type", IgnoreCase) ? 1 : 0) + (v.EndsWith("utf-8", IgnoreCase) ? 1 : 0);
            sink += v.Equals("CONTENT-TYPE: TEXT/PLAIN; CHARSET=UTF-8", IgnoreCase) ? 1 : 0;
            v.Dispose();
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
