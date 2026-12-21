#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>
/// Spec delimiter-search ("Delimiter search doesn't allocate"). Also compiled into Stringlet.Tests.NetStandard, where
/// ignore-case search on ASCII text is done in place too.
/// </summary>
public class DelimiterSearchAllocationTests
{
    private const string Source = "<<GET /x HTTP/1.1|Content-Type: text/html; charset=\"utf-8\"|<a><b><c>>>";
    private static readonly Stringlet Line = new(Source, 2, Source.Length - 4);

    private static long sink;

    [Test]
    public async Task BetweenDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            const StringComparison ic = StringComparison.OrdinalIgnoreCase;
            long n = Line.Between('"', '"').Length + Line.Between("GET ", " HTTP").Length + Line.Between("[", "]").Length;
            n += Line.Between("content-type: ", ";", ic).Length + Line.Between("CHARSET=\"", "\"", ic).Length;
            if (Line.TryBetween('<', '>', out var r)) n += r.Length;
            if (Line.TryBetween("type: ", ";", out r)) n += r.Length;
            if (!Line.TryBetween("MISSING", "x", ic, out r)) n += r.Length;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task EnumerateBetweenDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            long n = 0;
            foreach (Stringlet s in Line.EnumerateBetween('<', '>')) n += s.Length;
            foreach (Stringlet s in Line.EnumerateBetween("<", ">")) n += s.Length;
            foreach (Stringlet s in Line.EnumerateBetween("<A>", "<", StringComparison.OrdinalIgnoreCase)) n += s.Length;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task KeepOverloadsDoNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            long n = Line.Between('"', '"', Keep.Both).Length + Line.Between("GET ", " HTTP", Keep.Left).Length;
            n += Line.Between("content-type: ", ";", StringComparison.OrdinalIgnoreCase, Keep.Right).Length;
            if (Line.TryBetween('<', '>', Keep.Both, out var r)) n += r.Length;
            if (Line.TryBetween("type: ", ";", Keep.Left, out r)) n += r.Length;
            foreach (Stringlet s in Line.EnumerateBetween('<', '>', Keep.Both)) n += s.Length;
            foreach (Stringlet s in Line.EnumerateBetween("<", ">", StringComparison.OrdinalIgnoreCase, Keep.Left)) n += s.Length;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
