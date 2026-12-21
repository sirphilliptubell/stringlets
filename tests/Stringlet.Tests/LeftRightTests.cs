using CsCheck;

namespace Stringlets.Tests;

/// <summary>Left, Right and the AsStringlet extensions (spec: stringlet-core).</summary>
public class LeftRightTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    [Test]
    public async Task ShorterAndLongerThanTheView()
    {
        Stringlet abde = "abde";
        await Assert.That(abde.Left(2) == "ab" && abde.Right(2) == "de").IsTrue();
        await Assert.That(ReferenceEquals(abde.Left(2).OriginalString, abde.OriginalString)).IsTrue();
        Stringlet abc = "abc";
        await Assert.That(SameView(abc.Left(100), abc) && SameView(abc.Right(100), abc)).IsTrue();
    }

    [Test]
    public async Task Zero()
    {
        Stringlet abc = "abc";
        Stringlet left = abc.Left(0), right = abc.Right(0);
        await Assert.That(left.IsNull || right.IsNull).IsFalse();
        await Assert.That(left.Length == 0 && left.Start == 0 && right.Length == 0 && right.Start == 3).IsTrue();
    }

    [Test]
    public async Task SliceOfALongerString()
    {
        const string source = "quick brown fox";
        Stringlet brown = new(source, 6, 5);
        Stringlet bro = brown.Left(3);
        await Assert.That(bro == "bro" && bro.Start == 6).IsTrue();
        await Assert.That(brown.Right(3) == "own").IsTrue();
    }

    [Test]
    public async Task ArgumentsAndNullState()
    {
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => new Stringlet("abc").Left(-1)).ParamName).IsEqualTo("count");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => new Stringlet("abc").Right(-1)).ParamName).IsEqualTo("count");
        await Assert.That(default(Stringlet).Left(5).IsNull && default(Stringlet).Right(5).IsNull).IsTrue();
    }

    [Test]
    public async Task AsStringlet()
    {
        const string abcd = "abcd";
        Stringlet ab = abcd.AsStringlet().Left(2);
        await Assert.That(ab == "ab" && ReferenceEquals(ab.OriginalString, abcd)).IsTrue();
        Stringlet world = "hello world".AsStringlet(6, 5);
        await Assert.That(world == "world" && world.Start == 6).IsTrue();
        await Assert.That("hello world".AsStringlet(6) == "world").IsTrue();
        await Assert.That(((string?)null).AsStringlet().IsNull).IsTrue();
        await Assert.That(Assert.Throws<ArgumentNullException>(() => ((string)null!).AsStringlet(0)).ParamName).IsEqualTo("value");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => "abc".AsStringlet(2, 5)).ParamName).IsEqualTo("length");
        await Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => "abc".AsStringlet(4)).ParamName).IsEqualTo("startIndex");
    }

    private static readonly Gen<(Slice Slice, int Count, bool Null)> Inputs_ =
        from slice in Inputs.Slice
        from count in Gen.Int[0, slice.Length + 5]
        from isNull in Gen.Int[0, 19].Select(i => i == 0)
        select (slice, count, isNull);

    [Test]
    public void MatchSlicing() => Inputs_.Sample(c =>
    {
        Stringlet view = c.Null ? default : c.Slice.View;
        int n = Math.Min(c.Count, view.Length);
        if (!SameView(view.Left(c.Count), view.Slice(0, n)) || !SameView(view.Right(c.Count), view.Slice(view.Length - n)))
            throw new InvalidOperationException($"{c.Slice} count={c.Count} null={c.Null}");
    }, iter: 5000);
}
