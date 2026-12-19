using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Stringlets.Tests;

/// <summary>
/// Compile-time checks (spec: stringlet-builder, "Mirrored StringBuilder surface"): calls written for StringBuilder, and
/// the natural mixes of string, Stringlet, spans and literals, bind without ambiguity and give StringBuilder's text.
/// </summary>
public class BuilderOverloadTests
{
    private static readonly string S = "string";
    private static readonly Stringlet L = new Stringlet("xxStringletxx").Slice(2, 9);
    private static readonly char[] A = { 'a', 'r', 'r' };

    [Test]
    public async Task StringletBuilderCallsBind()
    {
        var b = new StringletBuilder();
        b.Append(S).Append(L).Append("lit").Append(S, 1, 2).Append(L, 1, 2).Append(A).Append(A, 1, 1).Append(S.AsSpan()).Append(S.AsMemory())
            .Append('c').Append('c', 2).Append(1).Append(1L).Append(1.5).Append(1.5m).Append(true).Append((object)L).Append((object?)null)
            .Append(new StringBuilder("sb")).Append(new StringBuilder("sb"), 0, 1).Append($"{L}{S}{1}")
            .AppendLine().AppendLine(S).AppendLine(L).AppendLine("lit").AppendLine($"{L}")
            .AppendFormat("{0}", L).AppendFormat("{0}{1}", S, L).AppendFormat("{0}{1}{2}", 1, 2, 3).AppendFormat("{0}{1}{2}{3}", 1, 2, 3, 4)
            .AppendFormat(CultureInfo.InvariantCulture, "{0}", 1.5).AppendFormat(L, 1).AppendFormat(CultureInfo.InvariantCulture, L, 1)
            .AppendJoin(",", S, L).AppendJoin(',', S, "lit").AppendJoin(",", L, L).AppendJoin(L, S, S).AppendJoin(",", 1, 2)
            .AppendJoin(",", new List<int> { 1, 2 }).AppendJoin(L, new[] { L, L }).AppendJoin(',', new object[] { 1, L })
            .Insert(0, S).Insert(0, L).Insert(0, "lit").Insert(0, S, 2).Insert(0, L, 2).Insert(0, 'c').Insert(0, A).Insert(0, A, 0, 1)
            .Insert(0, S.AsSpan()).Insert(0, 1).Insert(0, 1.5).Insert(0, true).Insert(0, (object)L)
            .Replace(S, L).Replace(L, S).Replace("lit", "LIT").Replace(L, L).Replace(S, S).Replace(L, "x").Replace("x", L)
            .Replace(S, null).Replace(S.AsSpan(), "y".AsSpan()).Replace('a', 'b').Replace("a", "b", 0, 3).Replace(L, "x", 0, 3)
            .Remove(0, 1);
        await Assert.That(b.Length).IsGreaterThan(0);
    }

    [Test]
    public async Task ValueStringletBuilderCallsBind()
    {
        await Assert.That(Build().Length).IsGreaterThan(0);

        static string Build()
        {
            var v = new ValueStringletBuilder(stackalloc char[32]);
            v.Append(S); v.Append(L); v.Append("lit"); v.Append(S, 1, 2); v.Append(L, 1, 2); v.Append(A); v.Append(A, 1, 1);
            v.Append(S.AsSpan()); v.Append(S.AsMemory()); v.Append('c'); v.Append('c', 2); v.Append(1); v.Append(1.5); v.Append(true);
            v.Append((object)L); v.Append(new StringBuilder("sb")); v.Append($"{L}{S}{1}"); v.Append(CultureInfo.InvariantCulture, $"{1.5}");
            v.AppendLine(); v.AppendLine(S); v.AppendLine(L); v.AppendLine("lit"); v.AppendLine($"{L}");
            v.AppendFormat("{0}", L); v.AppendFormat("{0}{1}", S, L); v.AppendFormat(L, 1); v.AppendFormat(CultureInfo.InvariantCulture, "{0}", 1);
            v.AppendJoin(",", S, L); v.AppendJoin(',', S, "lit"); v.AppendJoin(",", L, L); v.AppendJoin(L, S, S); v.AppendJoin(",", 1, 2);
            v.AppendJoin(",", new List<int> { 1, 2 });
            v.Insert(0, S); v.Insert(0, L); v.Insert(0, "lit"); v.Insert(0, S, 2); v.Insert(0, L, 2); v.Insert(0, 'c'); v.Insert(0, A);
            v.Insert(0, S.AsSpan()); v.Insert(0, 1); v.Insert(0, (object)L);
            v.Replace(S, L); v.Replace(L, S); v.Replace("lit", "LIT"); v.Replace(L, L); v.Replace(S, S); v.Replace(L, "x"); v.Replace("x", L);
            v.Replace(S, null); v.Replace(S.AsSpan(), "y".AsSpan()); v.Replace('a', 'b'); v.Replace("a", "b", 0, 3); v.Replace(L, "x", 0, 3);
            v.Remove(0, 1);
            string text = v.ToString();
            v.Dispose();
            return text;
        }
    }

    [Test]
    public async Task MixedCallsMatchStringBuilder()
    {
        var expected = new StringBuilder().Append("abc string def").Replace("string", "Stringlet").Insert(2, "string").Append(string.Join(",", "string", "Stringlet"));
        var b = new StringletBuilder().Append("abc string def").Replace(S, L).Insert(2, S).AppendJoin(",", S, L);
        await Assert.That(b.ToString()).IsEqualTo(expected.ToString());
    }
    /// <summary>
    /// spec: stringlet-builder, "Casing overload resolution": the casing overloads leave existing <c>int</c> calls alone.
    /// A literal 0 converts to any enum, so <c>Append(s, 0)</c> picks the casing overload, which then acts like <c>Append(s)</c>.
    /// </summary>
    [Test]
    public async Task CasingOverloadsKeepIntBindings()
    {
        var b = new StringletBuilder("..");
        b.Insert(0, "ab", 0).Insert(0, L, 0).Insert(1, "ab", 2).Insert(1, L, 1);
        await Assert.That(b.ToString()).IsEqualTo(new StringBuilder("..").Insert(0, "ab", 0).Insert(0, "Stringlet", 0).Insert(1, "ab", 2).Insert(1, "Stringlet", 1).ToString());

        var c = new StringletBuilder().Append(S, 0).Append(L, 0).Append("lit", Casing.UpperInvariant).Append(L, Casing.LowerInvariant).Insert(0, S, Casing.UpperAscii).Insert(0, L, Casing.Unchanged);
        await Assert.That(c.ToString()).IsEqualTo("StringletSTRINGstringStringletLITstringlet");

        await Assert.That(Build()).IsEqualTo("StringletSTRINGstringStringletLITstringlet");

        static string Build()
        {
            var v = new ValueStringletBuilder(stackalloc char[8]);
            v.Append(S, 0); v.Append(L, 0); v.Append("lit", Casing.UpperInvariant); v.Append(L, Casing.LowerInvariant);
            v.Insert(0, S, Casing.UpperAscii); v.Insert(0, L, Casing.Unchanged);
            v.Insert(0, "ab", 0); v.Insert(0, L, 0);
            string text = v.ToString();
            v.Dispose();
            return text;
        }
    }
}
