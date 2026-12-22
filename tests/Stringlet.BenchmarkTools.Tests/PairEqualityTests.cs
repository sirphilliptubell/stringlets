using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using Stringlets.Benchmarks.Reference;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>
/// Both methods of every pair compute the same result, at every length (spec benchmarks-reference: "Benchmarks compare
/// against the counterpart"; design D2). Runs on net10.0, against the benchmark project's net10.0 build.
/// </summary>
public class PairEqualityTests
{
    public static IEnumerable<Func<string>> Pairs() =>
        BenchmarkCatalog.Load(CoverageTests.Paths).Pairs.Where(p => p.Targets.Contains("net10.0")).Select(p => (Func<string>)(() => $"{p.Class}.{p.Member}.{p.Variant}"));

    [Test]
    [MethodDataSource(nameof(Pairs))]
    public async Task BothSidesReturnTheSameResult(string id)
    {
        string[] parts = id.Split('.');
        BenchmarkPair pair = BenchmarkCatalog.Load(CoverageTests.Paths).Pairs.Single(p => p.Class == parts[0] && p.Member == parts[1] && p.Variant == parts[2]);
        Type type = typeof(ReferenceConfig).Assembly.GetType("Stringlets.Benchmarks.Reference." + pair.Class, throwOnError: true)!;
        IEnumerable<int?> lengths = pair.Lengths.Count == 0 ? [null] : pair.Lengths.Select(l => (int?)l);
        foreach (int? length in lengths)
        {
            object instance = Activator.CreateInstance(type)!;
            if (length is int l) type.GetProperty("Length")!.SetValue(instance, l);
            foreach (MethodInfo setup in type.GetMethods().Where(m => m.GetCustomAttribute<GlobalSetupAttribute>() is not null)) setup.Invoke(instance, null);
            string baseline = await Normalize(type.GetMethod(pair.BaselineMethod)!.Invoke(instance, null));
            string stringlet = await Normalize(type.GetMethod(pair.StringletMethod)!.Invoke(instance, null));
            await Assert.That(stringlet).IsEqualTo(baseline).Because($"{pair.Title} at length {length}");
        }
    }

    /// <summary>A comparable text for a result: views and strings by their characters, sequences and tuples element-wise.</summary>
    internal static async Task<string> Normalize(object? value)
    {
        switch (value)
        {
            case null: return "<null>";
            case Task task:
                await task.ConfigureAwait(false);
                return await Normalize(task.GetType().GetProperty("Result")?.GetValue(task)).ConfigureAwait(false);
            case string s: return s;
            case Stringlet s: return s.ToString();
            case char[] chars: return new string(chars);
            case ITuple tuple:
                var items = new List<string>();
                for (int i = 0; i < tuple.Length; i++) items.Add(await Normalize(tuple[i]).ConfigureAwait(false));
                return "(" + string.Join(", ", items) + ")";
            case IEnumerable sequence:
                var elements = new List<string>();
                foreach (object? e in sequence) elements.Add(await Normalize(e).ConfigureAwait(false));
                return "[" + string.Join(", ", elements) + "]";
            case IFormattable f: return f.ToString(null, CultureInfo.InvariantCulture);
            default: return value.ToString() ?? "";
        }
    }
}
