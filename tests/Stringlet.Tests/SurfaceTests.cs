// Mirrors System.String of the running target: .NET 10, plus the .NET 11 additions on net11 (spec: stringlet-string-api).
#if NET10_0_OR_GREATER && !STRINGLET_NETSTANDARD
using System.Collections.Generic;
using System.Reflection;

namespace Stringlets.Tests;

/// <summary>Fails when System.String gains (or has) a public member that Stringlet does not mirror (spec: stringlet-string-api).</summary>
public class SurfaceTests
{
    private static readonly HashSet<string> Excluded = new()
    {
        "Intern", "IsInterned", "Copy", "Clone", "GetTypeCode", "GetType",
    };

    /// <summary>Parameter types a Stringlet counterpart may use in place of the string-based original.</summary>
    private static IEnumerable<Type> Alternatives(Type t)
    {
        yield return t;
        if (t == typeof(string)) yield return typeof(Stringlet);
        if (t == typeof(string[])) yield return typeof(Stringlet[]);
        if (t == typeof(IEnumerable<string>)) yield return typeof(IEnumerable<Stringlet>);
        if (t == typeof(ReadOnlySpan<string>)) yield return typeof(ReadOnlySpan<Stringlet>);
        if (t == typeof(ReadOnlySpan<string?>)) yield return typeof(ReadOnlySpan<Stringlet>);
        if (t == typeof(char[])) yield return typeof(char[]);
    }

    private static bool Mirrors(MethodBase original, MethodBase candidate)
    {
        ParameterInfo[] a = original.GetParameters(), b = candidate.GetParameters();
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            Type ta = a[i].ParameterType, tb = b[i].ParameterType;
            if (ta.IsGenericParameter || tb.ContainsGenericParameters)
            {
                if (ta.Name != tb.Name && !(ta.IsGenericType && tb.IsGenericType && ta.GetGenericTypeDefinition() == tb.GetGenericTypeDefinition())) return false;
                continue;
            }
            if (!Alternatives(ta).Contains(tb)) return false;
        }
        return true;
    }

    private static string Describe(MethodBase m) =>
        $"{(m.IsStatic ? "static " : "")}{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))})";

    [Test]
    public async Task EveryStringMethodHasACounterpart()
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        MethodInfo[] mine = typeof(Stringlet).GetMethods(flags);
        var missing = new List<string>();
        int checkedCount = 0;
        foreach (MethodInfo m in typeof(string).GetMethods(flags))
        {
            if (Excluded.Contains(m.Name) || m.IsSpecialName && m.Name.StartsWith("get_", StringComparison.Ordinal)) continue;
            if (m.Name is "op_Implicit") continue; // string -> ReadOnlySpan<char> is mirrored as Stringlet -> ReadOnlySpan<char> (checked below).
            if (m.GetParameters().Any(p => p.ParameterType.IsPointer)) continue;
            bool found = mine.Any(c => c.Name == m.Name && c.IsStatic == m.IsStatic && Mirrors(m, c))
                || (m.Name is "op_Equality" or "op_Inequality" && mine.Any(c => c.Name == m.Name));
            checkedCount++;
            if (!found) missing.Add(Describe(m));
        }
        foreach (string m in missing) Console.WriteLine("missing: " + m);
        await Assert.That(missing).IsEmpty();
        await Assert.That(checkedCount).IsGreaterThan(150);
    }

    [Test]
    public async Task EveryNonPointerConstructorHasACounterpart()
    {
        var missing = typeof(string).GetConstructors()
            .Where(c => !c.GetParameters().Any(p => p.ParameterType.IsPointer))
            .Where(c => !typeof(Stringlet).GetConstructors().Any(s => Mirrors(c, s)))
            .Select(Describe)
            .ToList();
        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task PropertiesFieldsAndConversions()
    {
        await Assert.That(typeof(Stringlet).GetProperty("Length")).IsNotNull();
        await Assert.That(typeof(Stringlet).GetProperty("Chars", new[] { typeof(int) })).IsNotNull();
        await Assert.That(typeof(Stringlet).GetField("Empty", BindingFlags.Public | BindingFlags.Static)).IsNotNull();
        await Assert.That(typeof(Stringlet).GetMethods().Any(m => m.Name == "op_Implicit" && m.ReturnType == typeof(ReadOnlySpan<char>))).IsTrue();
    }

    [Test]
    public async Task ImplementsStringInterfacesExceptConvertibleAndCloneable()
    {
        Type[] expected = typeof(string).GetInterfaces()
            .Where(i => i != typeof(IConvertible) && i != typeof(ICloneable))
            // string implements IParsable/ISpanParsable only through explicit interface members (no public surface to mirror).
            .Where(i => !i.Name.StartsWith("IParsable", StringComparison.Ordinal) && !i.Name.StartsWith("ISpanParsable", StringComparison.Ordinal))
            .Select(i => i.IsGenericType && i.GetGenericArguments().Contains(typeof(string))
                ? i.GetGenericTypeDefinition().MakeGenericType(i.GetGenericArguments().Select(a => a == typeof(string) ? typeof(Stringlet) : a).ToArray())
                : i)
            .ToArray();
        Type[] actual = typeof(Stringlet).GetInterfaces();
        await Assert.That(expected.Where(i => !actual.Contains(i)).Select(i => i.ToString()).ToList()).IsEmpty();
    }
}
#endif
