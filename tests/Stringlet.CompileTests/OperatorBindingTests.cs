using System;
using System.Threading.Tasks;

namespace Stringlets.CompileTests;

/// <summary>These statements must compile without ambiguity on every target (a failure breaks the build).</summary>
public class OperatorBindingTests
{
    [Test]
    public async Task EqualityOperatorsBindWithoutAmbiguity()
    {
        Stringlet s = new Stringlet("xhello", 1, 5);
        string? str = "hello";
        bool a = s == "hello";
        bool b = "hello" == s;
        bool c = s == null;
        bool d = null == s;
        bool e = s != "x";
        bool f = s == str;
        bool g = str != s;
        Stringlet other = s;
        bool h = s == other;
        await Assert.That(a && b && !c && !d && e && f && !g && h).IsTrue();
    }

    [Test]
    public async Task ConcatenationOperatorsBindWithoutAmbiguity()
    {
        Stringlet s = "ab";
        Stringlet r1 = s + "cd";
        Stringlet r2 = "cd" + s;
        Stringlet r3 = s + s;
        Stringlet r4 = s + (string?)null;
        await Assert.That(r1 == "abcd" && r2 == "cdab" && r3 == "abab" && r4 == "ab").IsTrue();
    }

    [Test]
    public async Task NullAssignmentAndDefault()
    {
        Stringlet n = null;
        Stringlet d = default;
        await Assert.That(n.IsNull && d.IsNull && n == d).IsTrue();
    }
}
