#if NET8_0_OR_GREATER
using System.Globalization;

namespace Stringlets.Tests;

/// <summary>
/// Spec number-parsing, "No allocation": parsing a slice allocates nothing, successful or not. Unlike
/// <see cref="AllocationTests"/>, also compiled into Stringlet.Tests.NetStandard, so the portable parser used by the
/// netstandard2.0 build is measured too.
/// </summary>
public class ParsingAllocationTests
{
    private static readonly string Source = "[ -12345 | 0x | FFFFFFFFFFFFFFFF | c9a646d3-9c61-4cb7-bfcd-ee2522c8f633 | { 0x1, 0x2 ,0x3,{0x4,0x5,0x6,0x7,0x8,0x9,0xa,0xb}} ]";
    private static readonly Stringlet Decimal = new(Source, 1, 8);
    private static readonly Stringlet Bad = new(Source, 10, 4);
    private static readonly Stringlet Hex = new(Source, 15, 18);
    private static readonly Stringlet GuidD = new(Source, 34, 38);
    private static readonly Stringlet GuidX = new(Source, 73, 52);

    private static long sink;

    [Test]
    public async Task TryParseDoesNotAllocate()
    {
        await Assert.That(GuidX.TryParse(out Guid _)).IsTrue();
        long allocated = Allocations.Measure(() =>
        {
            long n = 0;
            if (Decimal.TryParse(out int i)) n += i;
            if (!Bad.TryParse(out int _)) n++;
            if (Decimal.TryParse(out ulong _)) n++;
            if (Hex.TryParse(NumberStyles.HexNumber, out ulong u)) n += (long)(u & 1);
            if (!Hex.TryParse(NumberStyles.HexNumber, out int _)) n++;
            if (!Bad.TryParse(NumberStyles.HexNumber, out ulong _)) n++;
            if (GuidD.TryParse(out Guid g)) n += g.GetHashCode();
            if (GuidX.TryParse(out g)) n += g.GetHashCode();
            if (!Bad.TryParse(out g)) n++;
            sink += n;
        });
        await Assert.That(allocated).IsEqualTo(0);
    }

    [Test]
    public async Task SuccessfulParseDoesNotAllocate()
    {
        long allocated = Allocations.Measure(() =>
        {
            sink += Decimal.ParseInt32() + (long)(Hex.ParseUInt64(NumberStyles.HexNumber) & 1) + GuidD.ParseGuid().GetHashCode();
        });
        await Assert.That(allocated).IsEqualTo(0);
    }
}
#endif
