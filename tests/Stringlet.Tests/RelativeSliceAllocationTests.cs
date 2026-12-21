#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>
/// Specs split-once ("Search methods don't allocate") and source-navigation ("Navigation doesn't allocate"). Also
/// compiled into Stringlet.Tests.NetStandard, so the netstandard2.0 build is measured too (ordinal search only there,
/// as OrdinalIgnoreCase on a partial view goes through the runtime's string methods in that build).
/// </summary>
public class RelativeSliceAllocationTests
{
    private const string Source = "[GET /api/orders/42?expand=items HTTP/1.1]";
    private static readonly Stringlet Line = new(Source, 1, Source.Length - 2);
    private static readonly Stringlet Path = new(Source, 5, 14);
    private static readonly Stringlet Version = new(Source, 33, 8);

    private static long sink;

    [Test]
    public async Task SearchMethodsDoNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            long n = 0;
            n += Line.Before(' ').Length + Line.After(' ').Length + Line.BeforeLast('/').Length + Line.AfterLast('/').Length;
            n += Line.Before("?").Length + Line.After("expand=").Length + Line.BeforeLast("/").Length + Line.AfterLast("HTTP").Length;
            n += Line.Before("?", StringComparison.Ordinal).Length + Line.After("missing", StringComparison.Ordinal).Length;
            if (Line.TryBefore(' ', out Stringlet r)) n += r.Length;
            if (Line.TryAfter("expand=", out r)) n += r.Length;
            if (!Line.TryBeforeLast("MISSING", StringComparison.OrdinalIgnoreCase, out r)) n += r.Length;
            if (Line.TryAfterLast('/', out r)) n += r.Length;
            if (Line.TryAfter("HTTP", StringComparison.OrdinalIgnoreCase, out r)) n += r.Length;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

#if !STRINGLET_NETSTANDARD
    [Test]
    public async Task IgnoreCaseSearchDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            const StringComparison ic = StringComparison.OrdinalIgnoreCase;
            sink += Line.Before("EXPAND", ic).Length + Line.After("http/", ic).Length
                + Line.BeforeLast("API", ic).Length + Line.AfterLast("ORDERS/", ic).Length;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
#endif

    [Test]
    public async Task NavigationDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            long n = Path.Preceding.Length + Path.Following.Length;
            n += Path.Through(Version).Length + Path.Until(Version).Length + Path.GapTo(Version).Length;
            if (Path.TryThrough(Version, out var r)) n += r.Length;
            if (Path.TryUntil(Version, out r)) n += r.Length;
            if (Path.TryGapTo(Version, out r)) n += r.Length;
            if (Path.SharesSourceWith(Version)) n++;
            if (!Version.TryUntil(Path, out _)) n++;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
