using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Stringlets.Analyzers.Tests;

/// <summary>
/// Every <c>&lt;example&gt;</c> in Stringlet's XML documentation compiles, runs, and prints what its
/// <c>Console.WriteLine(x); // value</c> comments claim (spec: api-doc-examples, "Examples are true").
/// </summary>
public class XmlDocExampleTests
{
    public static IEnumerable<Func<(string Member, string Code)>> Examples()
    {
        foreach ((string id, string code) in XmlDocExamples.Examples)
        {
            (string, string) example = (id, code);
            yield return () => example;
        }
    }

    [Test]
    [MethodDataSource(nameof(Examples))]
    public async Task CompilesRunsAndPrintsWhatItClaims(string member, string code)
    {
        var (errors, expected, printed) = await SnippetRunner.RunAsync(code);
        await Assert.That(errors).IsEmpty().Because($"the example of {member} must compile");
        await Assert.That(expected).IsNotEmpty().Because($"the example of {member} must show a result with Console.WriteLine(x); // value");
        await Assert.That(printed).IsEquivalentTo(expected).Because($"the example of {member} must print what it claims");
    }
}
