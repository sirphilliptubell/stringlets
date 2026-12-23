using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Threading.Tasks;
using System.Xml.Linq;
using static Stringlets.Embedded.IntegrationTests.IntegrationHarness;

namespace Stringlets.Embedded.IntegrationTests;

/// <summary>Builds real projects against the packed Stringlets.Embedded package (spec: stringlet-embedding).</summary>
public class IntegrationTests
{
    private static readonly Lazy<Task<(string Folder, DotnetResult Pack)>> s_myCsv = new(async () =>
    {
        string folder = await FixtureAsync("MyCsv");
        DotnetResult pack = await DotnetAsync(folder, "pack", "-c", "Release", "-o", await FeedAsync());
        return (folder, pack);
    });

    /// <summary>Public, top-level type names in an assembly, read from metadata.</summary>
    private static string[] PublicTypes(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        MetadataReader metadata = pe.GetMetadataReader();
        return metadata.TypeDefinitions.Select(metadata.GetTypeDefinition)
            .Where(t => (t.Attributes & TypeAttributes.VisibilityMask) == TypeAttributes.Public)
            .Select(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToArray();
    }

    private static async Task<DotnetResult> BuildAsync(string fixture) => await DotnetAsync(await FixtureAsync(fixture), "build", "-c", "Release");

    [Test]
    public async Task LibraryEmbedsStringletInvisibly()
    {
        (string folder, DotnetResult pack) = await s_myCsv.Value;
        await Assert.That(pack.ExitCode).IsEqualTo(0).Because(pack.ToString());
        await Assert.That(pack.Warnings).IsEmpty().Because(pack.ToString());

        // Public surface: only the library's own API.
        string dll = Path.Combine(folder, "bin", "Release", "netstandard2.0", "MyCsv.dll");
        await Assert.That(PublicTypes(dll)).IsEquivalentTo(new[] { "MyCsv.CsvParser" });

        // Package dependencies: System.Memory only, no Stringlets package.
        using ZipArchive nupkg = ZipFile.OpenRead(Path.Combine(await FeedAsync(), $"MyCsv.{PackageVersion}.nupkg"));
        using Stream nuspecStream = nupkg.GetEntry("MyCsv.nuspec")!.Open();
        string[] dependencies = XDocument.Load(nuspecStream).Descendants().Where(e => e.Name.LocalName == "dependency")
            .Select(e => (string)e.Attribute("id")!).ToArray();
        await Assert.That(dependencies).IsEquivalentTo(new[] { "System.Memory" });
    }

    [Test]
    public async Task ApplicationUsesTheLibraryWithoutStringletInItsGraph()
    {
        await s_myCsv.Value;
        string folder = await FixtureAsync("App");
        DotnetResult run = await DotnetAsync(folder, "run", "-c", "Release");

        await Assert.That(run.ExitCode).IsEqualTo(0).Because(run.ToString());
        await Assert.That(run.Output).Contains("a|b|c");
        string assets = await File.ReadAllTextAsync(Path.Combine(folder, "obj", "project.assets.json"));
        await Assert.That(assets).Contains("\"MyCsv/");
        await Assert.That(assets.Contains("\"Stringlets/", StringComparison.OrdinalIgnoreCase)).IsFalse();
        await Assert.That(assets.Contains("\"Stringlets.Embedded/", StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    [Test]
    public async Task ApplicationCannotSeeTheEmbeddedType()
    {
        await s_myCsv.Value;
        DotnetResult build = await BuildAsync("AppTouchesInternal");

        await Assert.That(build.ExitCode).IsNotEqualTo(0);
        await Assert.That(build.Errors).IsEquivalentTo(new[] { "CS0122" }).Because(build.ToString());
    }

    [Test]
    public async Task ApplicationCanUseThePublicPackageAlongside()
    {
        await s_myCsv.Value;
        DotnetResult run = await DotnetAsync(await FixtureAsync("AppSideBySide"), "run", "-c", "Release");

        await Assert.That(run.ExitCode).IsEqualTo(0).Because(run.ToString());
        await Assert.That(run.Output).Contains("world|x|y");
    }

    [Test]
    public async Task PublicAccessibilityExposesStringlet()
    {
        string folder = await FixtureAsync("PublicLib");
        DotnetResult build = await DotnetAsync(folder, "build", "-c", "Release");

        await Assert.That(build.ExitCode).IsEqualTo(0).Because(build.ToString());
        string[] types = PublicTypes(Path.Combine(folder, "bin", "Release", "netstandard2.0", "PublicLib.dll"));
        await Assert.That(types).Contains("PublicLib.Text.Stringlet");
        await Assert.That(types).Contains("PublicLib.Text.StringletComparer");
    }

    [Test]
    [Arguments("InvalidAccessibility", "STRINGLET100")]
    [Arguments("DefaultLangVersion", "STRINGLET102")]
    [Arguments("MissingSystemMemory", "STRINGLET103")]
    [Arguments("UnsafeWithoutAllowUnsafeBlocks", "STRINGLET105")]
    public async Task MisconfigurationGivesOneClearError(string fixture, string expected)
    {
        DotnetResult build = await BuildAsync(fixture);

        await Assert.That(build.ExitCode).IsNotEqualTo(0);
        await Assert.That(build.Errors).IsEquivalentTo(new[] { expected }).Because(build.ToString());
    }

    [Test]
    public async Task ReferenceWithoutPrivateAssetsIsWarned()
    {
        DotnetResult build = await BuildAsync("NotPrivate");

        await Assert.That(build.ExitCode).IsEqualTo(0).Because(build.ToString());
        await Assert.That(build.Warnings).IsEquivalentTo(new[] { "STRINGLET104" }).Because(build.ToString());
    }

    [Test]
    [Arguments("OwnPolyfills")]
    [Arguments("Strict")]
    [Arguments("TwoLibs/LibB")]
    [Arguments("Frameworks")]
    [Arguments("UnsafeOptIn")]
    public async Task BuildsWithoutWarnings(string fixture)
    {
        string folder = fixture.StartsWith("TwoLibs/", StringComparison.Ordinal)
            ? Path.Combine(await FixtureAsync("TwoLibs"), fixture.Substring("TwoLibs/".Length))
            : await FixtureAsync(fixture);
        DotnetResult build = await DotnetAsync(folder, "build", "-c", "Release");

        await Assert.That(build.ExitCode).IsEqualTo(0).Because(build.ToString());
        await Assert.That(build.Warnings).IsEmpty().Because(build.ToString());
    }
}
