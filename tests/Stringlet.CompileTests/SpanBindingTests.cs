using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Stringlets.CompileTests;

/// <summary>
/// The BCL interop matrix from docs/migrating.md (spec: "BCL span-overload compatibility", "Span-or-object BCL overloads").
/// Span-only APIs take a Stringlet directly; APIs that also have an object overload need .AsSpan() (a direct call is a
/// CS0121 ambiguity error, which the bundled code fix rewrites). On .NET Framework those span overloads do not exist.
/// </summary>
public class SpanBindingTests
{
    private static readonly Stringlet Number = new("x1234x", 1, 4);
    private static readonly Stringlet Real = new("x1.5x", 1, 3);
    private static readonly Stringlet Id = new("[0f8fad5b-d9cb-469f-a165-70867728950e]", 1, 36);
    private static readonly Stringlet FilePath = new("<C:\\dir\\file.txt>", 1, 15);

#if NET6_0_OR_GREATER
    [Test]
    public async Task SpanOnlyApisTakeAStringletDirectly()
    {
        await Assert.That(int.Parse(Number, CultureInfo.InvariantCulture)).IsEqualTo(1234);
        await Assert.That(int.TryParse(Number, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n == 1234).IsTrue();
        await Assert.That(double.Parse(Real, CultureInfo.InvariantCulture)).IsEqualTo(1.5);
        await Assert.That(Guid.Parse(Id)).IsEqualTo(new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"));
        await Assert.That(Path.GetFileName(FilePath).ToString()).IsEqualTo(OperatingSystem.IsWindows() ? "file.txt" : "C:\\dir\\file.txt");
    }

    [Test]
    public async Task SpanOrObjectApisUseAsSpan()
    {
        var sb = new StringBuilder();
        sb.Append(Number.AsSpan());
        var writer = new StringWriter();
        writer.Write(Number.AsSpan());
        string joined = string.Concat(Number.AsSpan(), Real.AsSpan());
        await Assert.That(sb.ToString()).IsEqualTo("1234");
        await Assert.That(writer.ToString()).IsEqualTo("1234");
        await Assert.That(joined).IsEqualTo("12341.5");
    }
#endif

#if NET8_0_OR_GREATER
    [Test]
    public async Task SpanCallsDoNotAllocateAString()
    {
        var sb = new StringBuilder(64);
        // Warm up: the first calls initialize culture/number-format data once per process.
        sb.Append(Number.AsSpan());
        _ = int.Parse(Number, CultureInfo.InvariantCulture);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 16; i++)
        {
            sb.Clear();
            sb.Append(Number.AsSpan());
            _ = int.Parse(Number, CultureInfo.InvariantCulture);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        await Assert.That(allocated).IsEqualTo(0);
    }
#endif

#if NETFRAMEWORK
    [Test]
    public async Task NetFrameworkUsesToString()
    {
        // .NET Framework has no span overloads on these APIs; materialize explicitly.
        await Assert.That(int.Parse(Number.ToString(), CultureInfo.InvariantCulture)).IsEqualTo(1234);
        await Assert.That(new StringBuilder().Append(Number.ToString()).ToString()).IsEqualTo("1234");
    }
#endif

    [Test]
    public async Task InterpolationWorksEverywhere()
    {
        var sb = new StringBuilder();
        sb.Append($"<{Number}>");
        await Assert.That(sb.ToString()).IsEqualTo("<1234>");
    }
}
