namespace Stringlets.Tests;

/// <summary>Creating a Stringlet from <see cref="ReadOnlyMemory{T}"/> (spec: stringlet-interop).</summary>
public class MemoryInteropTests
{
    private static bool SameView(Stringlet a, Stringlet b) =>
        ReferenceEquals(a.OriginalString, b.OriginalString) && a.Start == b.Start && a.Length == b.Length;

    // ---- Examples (one per spec scenario) ----

    [Test]
    public async Task SliceOfAString()
    {
        string source = "The quick brown fox";
        await Assert.That(Stringlet.TryCreate(source.AsMemory(4, 5), out var s)).IsTrue();
        await Assert.That(s == "quick").IsTrue();
        await Assert.That(ReferenceEquals(s.OriginalString, source)).IsTrue();
        await Assert.That(s.Start).IsEqualTo(4);
    }

    [Test]
    public async Task RoundTripThroughAsMemory()
    {
        var s = new Stringlet("The Quick Brown", 5, 6);
        await Assert.That(s == "uick B").IsTrue();
        await Assert.That(Stringlet.TryCreate(s.AsMemory(), out var t)).IsTrue();
        await Assert.That(t == s).IsTrue();
        await Assert.That(SameView(s, t)).IsTrue();
    }

    [Test]
    public async Task EmptyRegionOfAString()
    {
        string source = "abc";
        await Assert.That(Stringlet.TryCreate(source.AsMemory(1, 0), out var s)).IsTrue();
        await Assert.That(s.Length).IsEqualTo(0);
        await Assert.That(ReferenceEquals(s.OriginalString, source)).IsTrue();
        await Assert.That(s.Start).IsEqualTo(1);
    }

    [Test]
    public async Task DefaultMemory()
    {
        await Assert.That(Stringlet.TryCreate(default, out var s)).IsTrue();
        await Assert.That(s.Length).IsEqualTo(0);
        await Assert.That(s.IsNull).IsFalse();
    }

    [Test]
    public async Task NullStringletThroughAsMemory()
    {
        await Assert.That(Stringlet.TryCreate(default(Stringlet).AsMemory(), out var s)).IsTrue();
        await Assert.That(s.Length).IsEqualTo(0);
        await Assert.That(s.IsNull).IsFalse();
    }

    [Test]
    public async Task ArrayBackedMemory()
    {
        await Assert.That(Stringlet.TryCreate(new[] { 'a', 'b' }.AsMemory(), out var s)).IsFalse();
        await Assert.That(s.IsNull).IsTrue();
    }

    [Test]
    public async Task EmptyArrayBackedMemory()
    {
        await Assert.That(Stringlet.TryCreate(new char[3].AsMemory(1, 0), out var s)).IsTrue();
        await Assert.That(SameView(s, Stringlet.Empty)).IsTrue();
    }

    [Test]
    public async Task CreateFromStringBackedMemory()
    {
        string source = "The quick brown fox";
        Stringlet s = Stringlet.Create(source.AsMemory(4, 5));
        await Assert.That(s == "quick").IsTrue();
        await Assert.That(ReferenceEquals(s.OriginalString, source)).IsTrue();
        await Assert.That(s.Start).IsEqualTo(4);
    }

    [Test]
    public async Task CreateFromArrayBackedMemory()
    {
        Stringlet s = Stringlet.Create(new[] { 'a', 'b' }.AsMemory());
        await Assert.That(s == "ab").IsTrue();
        await Assert.That(s.IsWholeString).IsTrue();
    }

    [Test]
    public async Task CreateCopiesArrayContents()
    {
        char[] chars = { 'x', 'y', 'z' };
        Stringlet s = Stringlet.Create(chars.AsMemory());
        chars[0] = 'Q';
        await Assert.That(s == "xyz").IsTrue();
    }

    // ---- Properties ----

    private const string Alphabet = "aAbB=éÉßİi\ud801\udc28\ud801\udc00";

    private static readonly Gen<(string Text, int Start, int Length)> Slices =
        from text in Gen.String[Gen.Char[Alphabet], 0, 16]
        from start in Gen.Int[0, text.Length]
        from length in Gen.Int[0, text.Length - start]
        select (text, start, length);

    [Test]
    public void StringBackedMemoryKeepsTheView() => Slices.Sample(c =>
    {
        var view = new Stringlet(c.Text, c.Start, c.Length);
        if (!Stringlet.TryCreate(view.AsMemory(), out var t) || !SameView(view, t))
            throw new InvalidOperationException($"TryCreate {Slice.Escape(view.ToString())} at {c.Start}");
        if (!SameView(view, Stringlet.Create(view.AsMemory())))
            throw new InvalidOperationException($"Create {Slice.Escape(view.ToString())} at {c.Start}");
    });

    [Test]
    public void ArrayBackedMemoryIsCopied() => Slices.Sample(c =>
    {
        char[] chars = c.Text.ToCharArray();
        Stringlet s = Stringlet.Create(chars.AsMemory(c.Start, c.Length));
        if (!s.Equals(new string(chars, c.Start, c.Length)))
            throw new InvalidOperationException($"Create {Slice.Escape(c.Text)} [{c.Start}, {c.Length}] gave {Slice.Escape(s.ToString())}");
        if (Stringlet.TryCreate(chars.AsMemory(c.Start, c.Length), out _) != (c.Length == 0))
            throw new InvalidOperationException($"TryCreate {Slice.Escape(c.Text)} [{c.Start}, {c.Length}]");
    });

    [Test]
    public async Task CreateFromEmptyMemoryIsEmptyAndNotNull()
    {
        foreach (ReadOnlyMemory<char> memory in new[] { default, new char[3].AsMemory(1, 0), "abc".AsMemory(1, 0) })
        {
            Stringlet s = Stringlet.Create(memory);
            await Assert.That(s.Length).IsEqualTo(0);
            await Assert.That(s.OriginalString).IsNotNull();
        }
    }
}
