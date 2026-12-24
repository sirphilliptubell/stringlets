#if NET8_0_OR_GREATER
namespace Stringlets.Tests;

/// <summary>
/// Ordinal ignore-case members on ASCII slices allocate nothing (spec stringlet-equality and stringlet-string-api,
/// "... on ASCII text without allocation on netstandard2.0"). Also compiled into Stringlet.Tests.NetStandard, where it
/// measures the netstandard2.0 build's in-place paths; .NET Framework cannot measure per-thread allocation.
/// </summary>
public class AsciiIgnoreCaseAllocationTests
{
    private static long _sink;

    private static readonly string Source = "<<GET /Index.HTML HTTP/1.1|get /index.html http/1.1|Content-Type: text/html|archive.tar.gz>>";
    private static readonly Stringlet Upper = new(Source, 2, 24);
    private static readonly Stringlet Lower = new(Source, 27, 24);
    private static readonly Stringlet Header = new(Source, 52, 23);
    private static readonly Stringlet FileName = new(Source, 76, 14);

    private static async Task AssertNoAllocation(Action action) => await Assert.That(Allocations.Measure(action)).IsEqualTo(0);

    [Test]
    public Task EqualsAndCompare() => AssertNoAllocation(() =>
    {
        const StringComparison c = StringComparison.OrdinalIgnoreCase;
        int n = 0;
        if (Upper.Equals(Lower, c)) n++;
        if (Upper.Equals(Header, c)) n++;
        if (Stringlet.Equals(Upper, Lower.Slice(0, 23), c)) n++; // different lengths
        if (Header.Slice(0, 12).Equals("CONTENT-TYPE", c)) n++;
        n += Stringlet.Compare(Upper, Lower, c);
        n += Stringlet.Compare(Upper, Header, c);
        n += Stringlet.Compare(Upper, 4, Lower, 4, 10, c);
        n += Stringlet.Compare(Upper, 0, Header, 3, 30, c);
        if (StringletComparer.OrdinalIgnoreCase.Equals(Upper, Lower)) n++;
        n += StringletComparer.OrdinalIgnoreCase.Compare(Header, FileName);
        _sink += n;
    });

    /// <summary>The netstandard2.0 build compares ranges of the two strings, for any text.</summary>
    [Test]
    public Task CompareByCulture() => AssertNoAllocation(() =>
    {
        int n = Upper.CompareTo(Lower) + Stringlet.Compare(Upper, Header) + Stringlet.Compare(Upper, Lower, ignoreCase: true);
        foreach (StringComparison c in Cultures)
        {
            n += Stringlet.Compare(Upper, Lower, c) + Stringlet.Compare(Accents, AccentsUpper, c);
            n += Stringlet.Compare(Upper, 4, Lower, 4, 10, c);
            if (Accents.Equals(AccentsUpper, c)) n++;
        }
        n += Stringlet.Compare(Accents, AccentsUpper, StringComparison.OrdinalIgnoreCase);
        _sink += n;
    });

    private static readonly StringComparison[] Cultures =
        [StringComparison.CurrentCulture, StringComparison.CurrentCultureIgnoreCase, StringComparison.InvariantCulture, StringComparison.InvariantCultureIgnoreCase];

    private static readonly Stringlet Accents = new("<caf\u00E9>", 1, 4), AccentsUpper = new("<CAF\u00C9>", 1, 4);

    [Test]
    public Task Searches() => AssertNoAllocation(() =>
    {
        const StringComparison c = StringComparison.OrdinalIgnoreCase;
        int n = 0;
        if (Header.StartsWith("content-type:", c)) n++;
        if (Header.EndsWith("TEXT/HTML", c)) n++;
        if (Upper.Contains("index", c)) n++;
        n += Upper.IndexOf("http", c);
        n += Upper.IndexOf("HTML", 3, c);
        n += Upper.IndexOf("missing", 0, 20, c);
        n += Upper.IndexOf('h', c);
        n += Upper.LastIndexOf("/", c);
        n += Upper.LastIndexOf("http", 20, c);
        n += Upper.LastIndexOf("get", 20, 21, c);
        n += FileName.LastIndexOf(".", StringComparison.Ordinal);
        n += FileName.LastIndexOf("tar", 10, StringComparison.Ordinal);
        n += FileName.LastIndexOf("zip", 13, 14, StringComparison.Ordinal);
        _sink += n;
    });

    [Test]
    public Task SplitOnceAndAffixHelpers() => AssertNoAllocation(() =>
    {
        const StringComparison c = StringComparison.OrdinalIgnoreCase;
        int n = 0;
        if (Header.TrySplitFirst(": ", c, out Stringlet name, out Stringlet value)) n += name.Length + value.Length;
        if (FileName.TrySplitLast(".GZ", c, out Stringlet stem, out _)) n += stem.Length;
        n += Upper.Before(" http", c).Length;
        n += FileName.AfterLast(".", c).Length;
        n += Header.RemovePrefix("CONTENT-", c).Length;
        if (FileName.TryRemoveSuffix(".TAR.GZ", c, out Stringlet rest)) n += rest.Length;
        _sink += n;
    });

    [Test]
    public async Task NoMatchReplaceReturnsTheView()
    {
        await AssertNoAllocation(() =>
        {
            Stringlet same = Upper.Replace("zzz", "y", StringComparison.OrdinalIgnoreCase);
            _sink += same.Length;
        });
        Stringlet result = Upper.Replace("zzz", "y", StringComparison.OrdinalIgnoreCase);
        await Assert.That(ReferenceEquals(result.OriginalString, Source) && result.Start == Upper.Start && result.Length == Upper.Length).IsTrue();
    }
}
#endif
