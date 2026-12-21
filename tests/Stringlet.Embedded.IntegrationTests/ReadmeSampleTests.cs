using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Stringlets.Embedded.IntegrationTests;

/// <summary>
/// The embedding guide's samples (docs/embedding.md) must be the MyCsv fixture that the integration tests build, pack and consume,
/// so what readers copy is what is verified.
/// </summary>
public class ReadmeSampleTests
{
    private static readonly Regex Sample = new(@"<!-- embedded-sample: (?<file>[^ ]+) -->\r?\n```[a-z]*\r?\n(?<code>.*?)^```",
        RegexOptions.Singleline | RegexOptions.Multiline);

    private static string[] Lines(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');

    [Test]
    public async Task ReadmeSamplesMatchTheTestedFixture()
    {
        string root = IntegrationHarness.RepoRoot;
        string readme = await File.ReadAllTextAsync(Path.Combine(root, "docs", "embedding.md"));
        Match[] samples = Sample.Matches(readme).ToArray();
        await Assert.That(samples.Length).IsEqualTo(2);

        foreach (Match sample in samples)
        {
            string fixturePath = Path.Combine(root, "tests", "Stringlet.Embedded.IntegrationTests", "Fixtures", sample.Groups["file"].Value);
            // The fixture also sets a package id and version for the tests; the guide shows a placeholder version.
            string[] fixture = Lines(await File.ReadAllTextAsync(fixturePath))
                .Where(l => !l.Contains("<PackageId>", StringComparison.Ordinal) && !l.Contains("<Version>", StringComparison.Ordinal))
                .Select(l => l.Replace("$(StringletTestVersion)", "x.y.z", StringComparison.Ordinal))
                .ToArray();
            string[] shown = Lines(sample.Groups["code"].Value);

            await Assert.That(shown).IsEquivalentTo(fixture, TUnit.Assertions.Enums.CollectionOrdering.Matching).Because(sample.Groups["file"].Value);
        }
    }
}
