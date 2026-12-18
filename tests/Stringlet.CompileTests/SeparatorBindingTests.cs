using System;
using System.Threading.Tasks;

namespace Stringlets.CompileTests;

/// <summary>
/// With C# 14 first-class span conversions a string argument converts to both Stringlet and ReadOnlySpan&lt;char&gt;;
/// these calls must bind the way they do on System.String (string separator, not "any of these chars").
/// </summary>
public class SeparatorBindingTests
{
    [Test]
    public async Task SplitWithStringSeparatorSplitsOnTheWholeString()
    {
        Stringlet s = "a--b-c";
        string sep = "--";
        await Assert.That(s.Split(sep).Length).IsEqualTo("a--b-c".Split(new[] { sep }, StringSplitOptions.None).Length);
        await Assert.That(s.Split("--").Length).IsEqualTo(2);
        await Assert.That(s.Split(sep, 5).Length).IsEqualTo(2);
        int n = 0;
        foreach (Stringlet _ in s.EnumerateSplit(sep)) n++;
        await Assert.That(n).IsEqualTo(2);
    }

    [Test]
    public async Task ConcatWithMixedStringAndStringletBinds()
    {
        Stringlet v = new("xxabxx", 2, 2);
        string str = "cd";
        await Assert.That(Stringlet.Concat(str, v).ToString()).IsEqualTo("cdab");
        await Assert.That(Stringlet.Concat(v, str, v).ToString()).IsEqualTo("abcdab");
        await Assert.That(Stringlet.Concat(str, v, str, v).ToString()).IsEqualTo("cdabcdab");
        await Assert.That(Stringlet.Concat(str, str).ToString()).IsEqualTo("cdcd");
        await Assert.That(Stringlet.Concat(str.AsSpan(), v).ToString()).IsEqualTo("cdab");
    }

    [Test]
    public async Task ConstructorFromStringDoesNotCopy()
    {
        string str = "hello";
        var s = new Stringlet(str);
        await Assert.That(ReferenceEquals(s.OriginalString, str)).IsTrue();
    }
}
