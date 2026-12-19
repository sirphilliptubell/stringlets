using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>StringletBuilder behaviour the model-based fidelity test can't observe: storage, reuse and edge contracts.</summary>
public class BuilderTests
{
    private static readonly string Long = new string('x', 100) + "tail";

    [Test]
    public async Task SingleWholeStringIsReturnedWithoutCopying()
    {
        var b = new StringletBuilder();
        b.Append(Long);
        await Assert.That(ReferenceEquals(b.ToString(), Long)).IsTrue();
        await Assert.That(ReferenceEquals(b.ToStringlet().OriginalString, Long)).IsTrue();
    }

    [Test]
    public async Task SingleSliceBecomesStringletOverTheSource()
    {
        var b = new StringletBuilder();
        b.Append(new Stringlet(Long, 10, 60));
        Stringlet result = b.ToStringlet();
        await Assert.That(ReferenceEquals(result.OriginalString, Long)).IsTrue();
        await Assert.That(result.Start).IsEqualTo(10);
        await Assert.That(result.ToString()).IsEqualTo(Long.Substring(10, 60));
    }

    [Test]
    public async Task LongAppendsAreReferencedNotCopied()
    {
        var b = new StringletBuilder();
        b.Append(Long).Append(',').Append(new Stringlet(Long, 5, 50));
        var chunks = new List<ReadOnlyMemory<char>>();
        foreach (ReadOnlyMemory<char> chunk in b.GetChunks()) chunks.Add(chunk);
        await Assert.That(chunks.Count).IsEqualTo(3);
        await Assert.That(System.Runtime.InteropServices.MemoryMarshal.TryGetString(chunks[0], out string? text, out _, out _)).IsTrue();
        await Assert.That(ReferenceEquals(text, Long)).IsTrue();
    }

    [Test]
    public async Task EditingReferencedTextLeavesTheSourceAlone()
    {
        string source = new('a', 80);
        string before = new string(source.ToCharArray());
        var b = new StringletBuilder();
        b.Append(source);
        b[3] = 'Z';
        b.Replace('a', 'q', 50, 10);
        b.Insert(20, "ins");
        b.Remove(60, 5);
        await Assert.That(source).IsEqualTo(before);
        await Assert.That(b[3]).IsEqualTo('Z');
    }

    [Test]
    public async Task MaxCapacityIsEnforced()
    {
        var b = new StringletBuilder(4, 10);
        b.Append("0123456789");
        await Assert.That(() => b.Append('x')).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => b.Append(Long)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => b.Insert(0, "a")).Throws<ArgumentOutOfRangeException>();
        await Assert.That(b.ToString()).IsEqualTo("0123456789");
        await Assert.That(b.MaxCapacity).IsEqualTo(10);
        await Assert.That(() => new StringletBuilder(5, 4)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => new StringletBuilder(-1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task FormatErrorKeepsTextWrittenBeforeIt()
    {
        var expected = new StringBuilder("start ");
        var b = new StringletBuilder("start ");
        await Assert.That(() => expected.AppendFormat("a{0}b{1}c", 1)).Throws<FormatException>();
        await Assert.That(() => b.AppendFormat("a{0}b{1}c", 1)).Throws<FormatException>();
        await Assert.That(b.ToString()).IsEqualTo(expected.ToString());
    }

    private sealed class Upper : IFormatProvider, ICustomFormatter
    {
        public object? GetFormat(Type? formatType) => formatType == typeof(ICustomFormatter) ? this : null;

        public string Format(string? format, object? arg, IFormatProvider? formatProvider) => $"<{Convert.ToString(arg, CultureInfo.InvariantCulture)?.ToUpperInvariant()}:{format}>";
    }

    [Test]
    public async Task InterpolationHonoursCustomFormatters()
    {
        var provider = new Upper();
        Stringlet name = new Stringlet("xxabcxx").Slice(2, 3);
        var expected = new StringBuilder(string.Format(provider, "{0}|{1:X}|{2,8}", name.ToString(), 42, name.ToString()));
        var b = new StringletBuilder().Append(provider, $"{name}|{42:X}|{name,8}");
        await Assert.That(b.ToString()).IsEqualTo(expected.ToString());
        await Assert.That(ValueFormat(provider, name)).IsEqualTo(expected.ToString());

        static string ValueFormat(IFormatProvider provider, Stringlet name)
        {
            var v = new ValueStringletBuilder(stackalloc char[4]);
            v.Append(provider, $"{name}|{42:X}|{name,8}");
            string text = v.ToString();
            v.Dispose();
            return text;
        }
    }

    [Test]
    public async Task ClearKeepsTheBuilderUsable()
    {
        var b = new StringletBuilder();
        for (int round = 0; round < 3; round++)
        {
            b.Clear();
            b.Append(Long).Append(round).Append('-').Append(new Stringlet(Long, 1, 2));
            await Assert.That(b.ToString()).IsEqualTo(Long + round + "-xx");
        }
        b.Dispose();
        await Assert.That(b.Length).IsEqualTo(0);
        b.Append("after dispose");
        await Assert.That(b.ToString()).IsEqualTo("after dispose");
    }

    [Test]
    public async Task ManySmallAppendsAndInsertsAgree()
    {
        var expected = new StringBuilder();
        var b = new StringletBuilder();
        for (int i = 0; i < 20000; i++)
        {
            expected.Append(i % 7).Append(',');
            b.Append(i % 7).Append(',');
            if (i % 1000 == 0)
            {
                expected.Insert(expected.Length / 2, Long);
                b.Insert(b.Length / 2, Long);
            }
        }
        await Assert.That(b.ToString()).IsEqualTo(expected.ToString());
        await Assert.That(b.ToString(12345, 4000)).IsEqualTo(expected.ToString(12345, 4000));
    }

    [Test]
    public async Task ValueBuilderWorksThroughRefParameters()
    {
        await Assert.That(Build()).IsEqualTo("[0][1][2]" + Long);

        static string Build()
        {
            var v = new ValueStringletBuilder(stackalloc char[16]);
            try
            {
                Fill(ref v, 3);
                return v.ToString();
            }
            finally
            {
                v.Dispose();
            }
        }

        static void Fill(ref ValueStringletBuilder builder, int count)
        {
            for (int i = 0; i < count; i++) builder.Append($"[{i}]");
            builder.Append(new Stringlet(Long));
        }
    }

    [Test]
    public async Task ValueBuilderSurvivesAFormatError()
    {
        (string? message, string text) = Build();
        await Assert.That(message).IsNotNull();
        await Assert.That(text).IsEqualTo("abc1" + Long);

        static (string?, string) Build()
        {
            var v = new ValueStringletBuilder(stackalloc char[8]);
            v.Append("abc");
            string? message = null;
            try
            {
                v.AppendFormat("{0}{1}", 1);
            }
            catch (FormatException e)
            {
                message = e.Message;
            }
            v.Append(Long);
            string text = v.ToString();
            v.Dispose();
            return (message, text);
        }
    }

    [Test]
    public async Task ValueBuilderInsertsAndAppendsItsOwnText()
    {
        await Assert.That(Build(64)).IsEqualTo("abXYZabcdefcdef" + "abXYZabcdefcdef");
        await Assert.That(Build(6)).IsEqualTo("abXYZabcdefcdef" + "abXYZabcdefcdef");

        // With room to spare (no growth) and with growth, the text being inserted is the text being moved.
        static string Build(int capacity)
        {
            var v = new ValueStringletBuilder(capacity);
            v.Append("abcdef");
            v.Insert(2, v.AsSpan());
            v.Replace("abcdef".AsSpan(), "XYZabcdef".AsSpan(), 2, 6);
            v.Append(v.AsSpan());
            string text = v.ToString();
            v.Dispose();
            return text;
        }
    }

    [Test]
    public async Task ShortAppendsShareOneChunkSegment()
    {
        var b = new StringletBuilder();
        b.Append("ab").Append('c').Append(12).Append(new Stringlet("xxdefxx", 2, 3)).Append(true);
        int chunks = 0;
        foreach (ReadOnlyMemory<char> _ in b.GetChunks()) chunks++;
        await Assert.That(chunks).IsEqualTo(1);
        await Assert.That(b.ToString()).IsEqualTo("abc12defTrue");
    }

    [Test]
    public async Task ReplaceMatchesAcrossAppendedPieces()
    {
        var b = new StringletBuilder();
        b.Append("ab").Append(Long).Append("cd");
        b.Replace(Long.Substring(Long.Length - 2) + "c", "X");
        await Assert.That(b.ToString()).IsEqualTo("ab" + Long.Substring(0, Long.Length - 2) + "Xd");

        var c = new StringletBuilder().Append("ab").Append("cd");
        c.Replace("bc", "X");
        await Assert.That(c.ToString()).IsEqualTo("aXd");
    }

    [Test]
    public async Task EmptyBuilderResults()
    {
        var b = new StringletBuilder();
        await Assert.That(b.ToString()).IsEqualTo(string.Empty);
        await Assert.That(b.ToStringlet().Length).IsEqualTo(0);
        await Assert.That(b.ToString(0, 0)).IsEqualTo(string.Empty);
        await Assert.That(() => b.ToString(1, 0)).Throws<ArgumentOutOfRangeException>();
    }
}
