using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace Stringlets.Analyzers.Tests;

/// <summary>
/// Every addition has an <c>&lt;example&gt;</c> (spec: api-doc-examples, "Additions carry an example" and "Coverage is
/// checked automatically"). An addition is a public member with no namesake on the .NET type its type mirrors, and every
/// public type, whose example goes on the type itself.
/// </summary>
public class ExampleCoverageTests
{
    /// <summary>The .NET types each Stringlet type mirrors; a member named like one of theirs needs no example.</summary>
    private static readonly Dictionary<Type, Type[]> Counterparts = new()
    {
        [typeof(Stringlet)] = [typeof(string), typeof(MemoryExtensions)],
        [typeof(StringletBuilder)] = [typeof(StringBuilder)],
        [typeof(ValueStringletBuilder)] = [typeof(StringBuilder)],
        [typeof(StringletDictionary<>)] = [typeof(Dictionary<,>)],
    };

    /// <summary>Members and types that need no example of their own, each with what it mirrors or why.</summary>
    private static readonly Dictionary<string, string> Exempt = new()
    {
        ["StringletBuilder.Dispose"] = "IDisposable.Dispose: returns pooled buffers",
        ["ValueStringletBuilder.Dispose"] = "IDisposable-style Dispose: returns the pooled buffer",
        ["StringletBuilder.AppendInterpolatedStringHandler"] = "used by the compiler for Append($\"...\")",
        ["ValueStringletBuilder.AppendInterpolatedStringHandler"] = "used by the compiler for Append($\"...\")",
        ["Stringlet.Slice"] = "ReadOnlySpan<char>.Slice",
        ["Stringlet.ToUpperOrdinal"] = "string.ToUpperOrdinal (.NET 11)",
        ["Stringlet.ToLowerOrdinal"] = "string.ToLowerOrdinal (.NET 11)",
        ["StringletBuilder.MoveChunks"] = "StringBuilder.MoveChunks (.NET 11)",
        ["StringletBuilder.GetRuneAt"] = "StringBuilder.GetRuneAt (.NET 11)",
        ["StringletBuilder.TryGetRuneAt"] = "StringBuilder.TryGetRuneAt (.NET 11)",
        ["StringletBuilder.EnumerateRunes"] = "StringBuilder.EnumerateRunes (.NET 11)",
        ["ValueStringletBuilder.GetRuneAt"] = "StringBuilder.GetRuneAt (.NET 11)",
        ["ValueStringletBuilder.TryGetRuneAt"] = "StringBuilder.TryGetRuneAt (.NET 11)",
        ["ValueStringletBuilder.EnumerateRunes"] = "StringBuilder.EnumerateRunes (.NET 11)",
        ["ValueStringletBuilder.TryCopyTo"] = "ReadOnlySpan<char>.TryCopyTo",
        ["StringletDictionary.KeyCollection"] = "Dictionary<TKey, TValue>.KeyCollection",
        ["StringletDictionary.ValueCollection"] = "Dictionary<TKey, TValue>.ValueCollection",
    };

    private static readonly Assembly Library = typeof(Stringlet).Assembly;

    private static IEnumerable<Type> PublicTypes() =>
        Library.GetTypes().Where(t => t.IsVisible && t.Namespace == "Stringlets" && !IsEnumerator(t));

    /// <summary>Enumerators and enumerables returned by an addition are covered by its example.</summary>
    private static bool IsEnumerator(Type t) =>
        t.Name.EndsWith("Enumerator", StringComparison.Ordinal) || t.Name.EndsWith("Enumerable", StringComparison.Ordinal) ||
        t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerator<>));

    /// <summary>"Stringlets.Stringlet" for doc IDs; nested types use a dot, generic types keep their arity.</summary>
    private static string DocName(Type t) => (t.FullName ?? t.Name).Replace('+', '.');

    /// <summary>"StringletBuilder.Dispose", "StringletDictionary.TryAdd" (no arity) for the exemption keys and messages.</summary>
    private static string Key(Type t, string member) => $"{ShortName(t)}.{member}";

    private static string ShortName(Type t)
    {
        string name = t.Name.Split('`')[0];
        return t.DeclaringType is null ? name : ShortName(t.DeclaringType) + "." + name;
    }

    private static readonly string[] NeverAdditions = ["ToString", "Equals", "GetHashCode", "CompareTo", "Deconstruct"];

    /// <summary>Public members of a mirrored type that no counterpart has a member of the same name.</summary>
    private static IEnumerable<string> Additions(Type type, Type[] counterparts)
    {
        var known = new HashSet<string>(counterparts.SelectMany(c => c.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)).Select(m => m.Name));
        const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        IEnumerable<string> methods = type.GetMethods(Declared).Where(m => !m.IsSpecialName).Select(m => m.Name);
        IEnumerable<string> properties = type.GetProperties(Declared).Where(p => p.GetIndexParameters().Length == 0).Select(p => p.Name);
        IEnumerable<string> fields = type.GetFields(Declared).Select(f => f.Name);
        return methods.Concat(properties).Concat(fields).Distinct().Where(n => !known.Contains(n) && !NeverAdditions.Contains(n));
    }

    private static bool HasExample(HashSet<string> ids, Type type, string? member)
    {
        string name = DocName(type);
        if (member is null) return ids.Contains("T:" + name);
        string prefix = name + "." + member;
        return ids.Any(id => id.Length > 2 && id[1] == ':' && id[0] is 'M' or 'P' or 'F' &&
            id.AsSpan(2).StartsWith(prefix.AsSpan(), StringComparison.Ordinal) &&
            (id.Length == 2 + prefix.Length || id[2 + prefix.Length] is '(' or '`'));
    }

    [Test]
    public async Task EveryAdditionHasAnExample()
    {
        var ids = new HashSet<string>(XmlDocExamples.Examples.Select(e => e.Id));
        var missing = new List<string>();
        foreach (Type type in PublicTypes().OrderBy(t => t.FullName, StringComparer.Ordinal))
        {
            if (!Exempt.ContainsKey(ShortName(type)) && !HasExample(ids, type, null)) missing.Add(ShortName(type) + " (type)");
            if (!Counterparts.TryGetValue(type, out Type[]? counterparts)) continue;
            foreach (string member in Additions(type, counterparts).OrderBy(n => n, StringComparer.Ordinal))
            {
                if (!Exempt.ContainsKey(Key(type, member)) && !HasExample(ids, type, member)) missing.Add(Key(type, member));
            }
        }
        await Assert.That(missing).IsEmpty().Because($"these additions need an <example> in their XML docs ({missing.Count}):\n  " + string.Join("\n  ", missing));
    }

    [Test]
    public async Task ExemptionsNameExistingMembers()
    {
        var stale = new List<string>();
        foreach (string key in Exempt.Keys)
        {
            bool exists = Library.GetTypes().Where(t => t.IsVisible).Any(t =>
                ShortName(t) == key ||
                t.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).Any(m => Key(t, m.Name) == key));
            if (!exists) stale.Add(key);
        }
        await Assert.That(stale).IsEmpty().Because("these exemptions name members that no longer exist: " + string.Join(", ", stale));
    }
}
