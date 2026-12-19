// Mirrors System.Text.StringBuilder of the running target (spec: stringlet-builder, "Mirrored StringBuilder surface").
#if NET10_0_OR_GREATER && !STRINGLET_NETSTANDARD
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace Stringlets.Tests;

/// <summary>Fails when StringBuilder has a public member that the builders don't mirror.</summary>
public class BuilderSurfaceTests
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>Parameter types a counterpart may use in place of the original's.</summary>
    private static IEnumerable<Type> Alternatives(Type t, Type builder)
    {
        yield return t;
        if (t == typeof(string)) yield return typeof(Stringlet);
        if (t == typeof(StringBuilder)) yield return builder;
        if (t.IsByRef && t.GetElementType()!.Name == "AppendInterpolatedStringHandler")
        {
            yield return builder.GetNestedType("AppendInterpolatedStringHandler")!.MakeByRefType();
        }
    }

    private static bool Mirrors(MethodBase original, MethodBase candidate, Type builder)
    {
        ParameterInfo[] a = original.GetParameters(), b = candidate.GetParameters();
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            Type ta = a[i].ParameterType, tb = b[i].ParameterType;
            if (ta.ContainsGenericParameters || tb.ContainsGenericParameters)
            {
                if (ta.Name != tb.Name) return false;
                continue;
            }
            if (!Alternatives(ta, builder).Contains(tb)) return false;
        }
        return true;
    }

    private static string Describe(MethodBase m) => $"{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))})";

    private static List<string> Missing(IEnumerable<MethodInfo> originals, Type builder)
    {
        MethodInfo[] mine = builder.GetMethods(Flags);
        return originals
            .Where(m => !mine.Any(c => c.Name == m.Name && Mirrors(m, c, builder)))
            .Select(Describe)
            .ToList();
    }

    /// <summary>
    /// <c>Append(char*, int)</c> is left out deliberately: mirroring it needs unsafe code, which would make every
    /// Stringlets.Embedded consumer enable AllowUnsafeBlocks. Spans cover the same need.
    /// </summary>
    private static IEnumerable<MethodInfo> StringBuilderMethods() =>
        typeof(StringBuilder).GetMethods(Flags)
            .Where(m => !m.GetParameters().Any(p => p.ParameterType.IsPointer))
            .Where(m => m.Name is not ("GetType" or "Equals" or "GetHashCode") || m.GetParameters().Length == 1 && m.Name == "Equals");

    [Test]
    public async Task StringletBuilderMirrorsEveryStringBuilderMethod()
    {
        List<string> missing = Missing(StringBuilderMethods(), typeof(StringletBuilder));
        foreach (string m in missing) Console.WriteLine("missing: " + m);
        await Assert.That(missing).IsEmpty();
        await Assert.That(StringBuilderMethods().Count()).IsGreaterThan(90);
    }

    [Test]
    public async Task StringletBuilderMirrorsEveryConstructor()
    {
        var missing = typeof(StringBuilder).GetConstructors()
            .Where(c => !typeof(StringletBuilder).GetConstructors().Any(s => Mirrors(c, s, typeof(StringletBuilder))))
            .Select(Describe)
            .ToList();
        await Assert.That(missing).IsEmpty();
    }

    [Test]
    public async Task StringletBuilderHasTheNestedTypes()
    {
        await Assert.That(typeof(StringletBuilder).GetNestedType("ChunkEnumerator")).IsNotNull();
        await Assert.That(typeof(StringletBuilder).GetNestedType("AppendInterpolatedStringHandler")).IsNotNull();
        await Assert.That(typeof(StringletBuilder).GetProperty("Chars", new[] { typeof(int) })).IsNotNull();
    }

    /// <summary>
    /// ValueStringletBuilder mirrors StringletBuilder's editing members (spec: "ValueStringletBuilder surface"), minus
    /// chunk enumeration, capacity limits and members that need a heap builder (Equals(StringletBuilder)).
    /// </summary>
    [Test]
    public async Task ValueStringletBuilderMirrorsTheEditingMembers()
    {
        string[] names = { "Append", "AppendLine", "AppendFormat", "AppendJoin", "Insert", "Remove", "Replace", "Clear", "ToString", "CopyTo", "EnsureCapacity" };
#if NET11_0_OR_GREATER
        names = names.Concat(new[] { "GetRuneAt", "TryGetRuneAt", "EnumerateRunes" }).ToArray();
#endif
        IEnumerable<MethodInfo> originals = typeof(StringletBuilder).GetMethods(Flags).Where(m => names.Contains(m.Name));
        MethodInfo[] mine = typeof(ValueStringletBuilder).GetMethods(Flags);
        var missing = originals
            .Where(m => !mine.Any(c => c.Name == m.Name && SameShape(m, c)))
            .Select(Describe)
            .ToList();
        foreach (string m in missing) Console.WriteLine("missing: " + m);
        await Assert.That(missing).IsEmpty();
        await Assert.That(typeof(ValueStringletBuilder).GetMethod("AsSpan", Type.EmptyTypes)).IsNotNull();
        await Assert.That(typeof(ValueStringletBuilder).GetMethod("TryCopyTo")).IsNotNull();
        await Assert.That(typeof(ValueStringletBuilder).IsByRefLike).IsTrue();

        static bool SameShape(MethodInfo original, MethodInfo candidate)
        {
            ParameterInfo[] a = original.GetParameters(), b = candidate.GetParameters();
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                Type ta = a[i].ParameterType, tb = b[i].ParameterType;
                if (ta.ContainsGenericParameters || tb.ContainsGenericParameters ? ta.Name == tb.Name : ta == tb) continue;
                if (ta.IsByRef && tb.IsByRef && ta.GetElementType()!.Name == tb.GetElementType()!.Name) continue;
                return false;
            }
            return true;
        }
    }
}
#endif
