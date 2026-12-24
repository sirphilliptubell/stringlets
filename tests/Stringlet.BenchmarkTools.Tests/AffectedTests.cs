using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>From two versions of the source to the public members and benchmarks that differ (design D8, spec: "Re-run
/// only what a change affects", "Moved code affects nothing", "Affected benchmarks are listed per target").</summary>
public class AffectedTests
{
    // LF whatever the checkout uses, so that the edits below match.
    private static readonly string Source = """
        namespace Stringlets;

        public readonly struct Stringlet
        {
            private readonly int _x;

            public int A() => Helper.X();

            public int B() => 1;

            public Items E() => new Items();

            /// <summary>Docs.</summary>
            public int C() => Helper.Y;

            public int D() => Helper.Z(1);

            public int F()
            {
        #if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
                return Fast();
        #elif STRINGLET_UNSAFE
                return 5;
        #else
                return 6;
        #endif
            }

        #if STRINGLET_UNSAFE && !NETCOREAPP3_0_OR_GREATER
            private unsafe int Fast() { int four = 4; return *&four; }
        #endif
        }

        internal static class Helper
        {
            public static int X() => 2;
            public static int Y => 3;
            public static int Z(long v) => 4;
        }

        public struct Items
        {
            public bool MoveNext() => false;
        }
        """.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static CallGraph Graph(string target, params (string Path, string Text)[] files) =>
        CallGraph.Build(files.Select(f => SourceText.Create(f.Path, f.Text)), target);

    /// <summary>The members affected on a target when <see cref="Source"/> becomes the given files.</summary>
    private static string[] After(string target, params (string Path, string Text)[] files) =>
        [.. Affected.Members(Graph(target, ("Fixture.cs", Source)), Graph(target, files), "Stringlet")];

    private static string[] AfterEdit(string old, string @new, string target = "net10.0")
    {
        if (!Source.Contains(old, StringComparison.Ordinal)) throw new ArgumentException("Not in the source: " + old);
        return After(target, ("Fixture.cs", Source.Replace(old, @new, StringComparison.Ordinal)));
    }

    [Test]
    public async Task FollowsCallsIntoHelpers()
    {
        await Assert.That(AfterEdit("X() => 2", "X() => 20")).IsEquivalentTo(new[] { "A" });
        await Assert.That(AfterEdit("Y => 3", "Y => 30")).IsEquivalentTo(new[] { "C" });
        await Assert.That(AfterEdit("B() => 1", "B() => 10")).IsEquivalentTo(new[] { "B" });
    }

    [Test]
    public async Task AReturnedTypeIsReachedThroughItsMembers()
    {
        await Assert.That(AfterEdit("MoveNext() => false", "MoveNext() => true")).IsEquivalentTo(new[] { "E" });
    }

    [Test]
    public async Task CommentsAndLayoutSelectNothing()
    {
        await Assert.That(AfterEdit("/// <summary>Docs.</summary>", "/// <summary>Other docs.</summary>\n    // And a note.\n")).IsEmpty();
        await Assert.That(AfterEdit("public int B() => 1;", "public int B()\n        =>   1;")).IsEmpty();
        await Assert.That(After("net10.0", ("Fixture.cs", Source.Replace("\n", "\r\n", StringComparison.Ordinal)))).IsEmpty();
    }

    /// <summary>The source with <c>B</c> in a partial declaration of its own, in another folder.</summary>
    private static (string, string)[] WithBMoved(string b) =>
    [
        ("Fixture.cs", Source.Replace("    public int B() => 1;\n", "", StringComparison.Ordinal).Replace("public readonly struct Stringlet", "public readonly partial struct Stringlet", StringComparison.Ordinal)),
        ("View/B/Stringlet.B.cs", "namespace Stringlets;\n\npublic readonly partial struct Stringlet\n{\n    " + b + "\n}\n"),
    ];

    [Test]
    [Arguments("net48")]
    [Arguments("net8.0")]
    [Arguments("net10.0")]
    public async Task AMovedMemberSelectsNothing(string target)
    {
        await Assert.That(After(target, WithBMoved("public int B() => 1;"))).IsEmpty();
    }

    [Test]
    public async Task AMemberMovedAndEditedSelectsItself()
    {
        await Assert.That(After("net10.0", WithBMoved("public int B() => 10;"))).IsEquivalentTo(new[] { "B" });
    }

    [Test]
    public async Task ANewOverloadSelectsTheUneditedCaller()
    {
        await Assert.That(AfterEdit("public static int Z(long v) => 4;", "public static int Z(long v) => 4;\n    public static int Z(int v) => 5;")).IsEquivalentTo(new[] { "D" });
    }

    [Test]
    public async Task ATypeAttributeSelectsWhatReachesTheType()
    {
        await Assert.That(AfterEdit("internal static class Helper", "[System.Obsolete]\ninternal static class Helper")).IsEquivalentTo(new[] { "A", "C", "D" });
    }

    [Test]
    public async Task AnInstanceFieldSelectsTheWholeType()
    {
        await Assert.That(AfterEdit("private readonly int _x;", "private readonly int _x;\n    private readonly int _y;")).IsEquivalentTo(new[] { "A", "B", "C", "D", "E", "F" });
    }

    [Test]
    public async Task UnsafeCodeOfOneTargetSelectsOnlyThatTarget()
    {
        await Assert.That(AfterEdit("int four = 4;", "int four = 40;", "net48")).IsEquivalentTo(new[] { "F" });
        await Assert.That(AfterEdit("int four = 4;", "int four = 40;", "net8.0")).IsEmpty();
        await Assert.That(AfterEdit("int four = 4;", "int four = 40;", "net10.0")).IsEmpty();
    }

    [Test]
    public async Task SharedCodeSelectsEveryTarget()
    {
        foreach (string target in Targets.All) await Assert.That(AfterEdit("X() => 2", "X() => 20", target)).IsEquivalentTo(new[] { "A" });
    }

    [Test]
    public async Task TheSafeFallbackSelectsNothing()
    {
        foreach (string target in Targets.All) await Assert.That(AfterEdit("return 6;", "return 60;", target)).IsEmpty();
    }

    // ---- The real library ----

    private static readonly SourceText[] Library = SourceText.FromFolder(CoverageTests.Paths.LibrarySource);
    private static readonly Lazy<CallGraph> Net48 = new(() => CallGraph.Build(Library, "net48"));
    private static readonly Lazy<CallGraph> Net8 = new(() => CallGraph.Build(Library, "net8.0"));

    /// <summary>The library with one statement changed, wherever the file that holds it is.</summary>
    private static SourceText[] Edited(Func<SourceText, bool> file, string old, string @new)
    {
        SourceText source = Library.Single(s => file(s) && s.Text.Contains(old, StringComparison.Ordinal));
        return [.. Library.Where(s => s != source), source with { Text = source.Text.Replace(old, @new, StringComparison.Ordinal) }];
    }

    /// <summary>A change to the ASCII ignore-case helper reaches the ignore-case members, on the only target that compiles it.</summary>
    [Test]
    public async Task AnIgnoreCaseHelperChangeSelectsIgnoreCaseMembers()
    {
        SourceText helper = Library.Single(s => s.Path.EndsWith("/AsciiIgnoreCase.cs", StringComparison.Ordinal));
        SourceText[] edited = [.. Library.Where(s => s != helper), helper with { Text = helper.Text.Replace("static class AsciiIgnoreCase", "static unsafe class AsciiIgnoreCase", StringComparison.Ordinal) }];
        SortedSet<string> members = Affected.Members(Net48.Value, CallGraph.Build(edited, "net48"), "Stringlet");
        await Assert.That(members).Contains("Equals");
        await Assert.That(members).Contains("IndexOf");
        await Assert.That(members).DoesNotContain("PadLeft");
        await Assert.That(members).DoesNotContain("Left");
        await Assert.That(Affected.Members(Net8.Value, CallGraph.Build(edited, "net8.0"), "Stringlet")).IsEmpty();

        Selection selection = Affected.Select(BenchmarkCatalog.Load(CoverageTests.Paths), "Stringlet", members, "net48");
        await Assert.That(selection.Pairs.Any(p => p.Member == "Equals" && p.Variant == "IgnoreCase")).IsTrue();
    }

    [Test]
    public async Task AnUnsafeFrameworkMethodIsReached()
    {
        await Assert.That(Net48.Value.Members.Values.Any(m => m.Name == "RemoveFramework")).IsTrue();
        await Assert.That(Net8.Value.Members.Values.Any(m => m.Name == "RemoveFramework")).IsFalse();
        SourceText[] edited = Edited(s => s.Text.Contains("string RemoveFramework(", StringComparison.Ordinal), "int total = length - count;", "int total = length - count + 0;");
        await Assert.That(Affected.Members(Net48.Value, CallGraph.Build(edited, "net48"), "Stringlet").ToArray()).IsEquivalentTo(new[] { "Remove" });
        await Assert.That(Affected.Members(Net8.Value, CallGraph.Build(edited, "net8.0"), "Stringlet")).IsEmpty();
    }

    /// <summary>A commit's source read from git is the source that was checked out: comparing HEAD with itself finds nothing.</summary>
    [Test]
    public async Task SourcesReadFromGitMatchTheirCommit()
    {
        var git = new Git(CoverageTests.Paths.Root);
        SourceText[] head = git.SourcesAt("HEAD", "src/Stringlet");
        await Assert.That(head.Select(s => s.Path)).Contains("Internal/SplitArray.cs");
        if (git.ChangedFiles("HEAD", "src/Stringlet").Count > 0) return; // uncommitted edits: nothing to compare with
        await Assert.That(CallGraph.Build(head, "net8.0").ChangedSince(Net8.Value)).IsEmpty();
    }

    [Test]
    public async Task ARunMeasuresOnlyWhatItsTargetNeeds()
    {
        BenchmarkCatalog catalog = BenchmarkCatalog.Load(CoverageTests.Paths);
        KeyValuePair<string, Selection>[] selections =
        [
            KeyValuePair.Create("net48", Affected.Select(catalog, "Stringlet", ["Left"], "net48")),
            KeyValuePair.Create("net8.0", Affected.Select(catalog, "Stringlet", [], "net8.0")),
        ];
        await Assert.That(Runner.Estimate(selections, new RunTimes())).StartsWith("1 pairs, 6 cases over 1 target(s)");
    }

    [Test]
    public async Task AnAffectedRunKeepsToTheTargetsAsked()
    {
        var plan = Commands.Plan(CoverageTests.Paths, ["run", "--affected", "--base", "HEAD", "--targets", "net8.0"], TextWriter.Null);
        await Assert.That(plan.Select(p => p.Key).ToArray()).IsEquivalentTo(new[] { "net8.0" });
    }
}
