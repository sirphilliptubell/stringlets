using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Stringlets.BenchmarkTools.Tests;

/// <summary>From changed lines to the public members and benchmarks they affect (design D8, spec: "Re-run only what a
/// change affects").</summary>
public class AffectedTests
{
    private const string Diff = """
        diff --git a/src/Stringlet/A.cs b/src/Stringlet/A.cs
        index 1..2 100644
        --- a/src/Stringlet/A.cs
        +++ b/src/Stringlet/A.cs
        @@ -10,2 +10,3 @@ class A
        +x
        @@ -40,3 +41,0 @@ class A
        diff --git a/src/Stringlet/New.cs b/src/Stringlet/New.cs
        new file mode 100644
        --- /dev/null
        +++ b/src/Stringlet/New.cs
        @@ -0,0 +1,2 @@
        +a
        +b
        diff --git a/src/Stringlet/Gone.cs b/src/Stringlet/Gone.cs
        deleted file mode 100644
        --- a/src/Stringlet/Gone.cs
        +++ /dev/null
        @@ -1,2 +0,0 @@
        """;

    [Test]
    public async Task ParsesChangedLinesFromAZeroContextDiff()
    {
        Dictionary<string, SortedSet<int>> changes = Affected.ParseDiff(Diff, "src/Stringlet/");
        await Assert.That(changes.Keys.Order(StringComparer.Ordinal).ToArray()).IsEquivalentTo(new[] { "A.cs", "New.cs" });
        await Assert.That(changes["A.cs"].ToArray()).IsEquivalentTo(new[] { 10, 11, 12, 41, 42 });
        await Assert.That(changes["New.cs"].ToArray()).IsEquivalentTo(new[] { 1, 2 });
    }

    // Line numbers matter: the tests below change specific lines of this source.
    private const string Source = """
        namespace Stringlets;

        public readonly struct Stringlet
        {
            public int A() => Helper.X();

            public int B() => 1;

            public Items E() => new Items();

            /// <summary>Docs.</summary>
            public int C() => Helper.Y;
        }

        internal static class Helper
        {
            public static int X() => 2;
            public static int Y => 3;
        }

        public struct Items
        {
            public bool MoveNext() => false;
        }
        """;

    private static readonly Lazy<CallGraph> Fixture = new(() => CallGraph.Build("", [("Fixture.cs", Source)]));

    private static async Task<SortedSet<string>> MembersFor(params int[] lines) =>
        await Task.FromResult(Affected.Members(Fixture.Value, new Dictionary<string, SortedSet<int>> { ["Fixture.cs"] = new(lines) }, "Stringlet"));

    [Test]
    public async Task FollowsCallsIntoHelpers()
    {
        await Assert.That((await MembersFor(17)).ToArray()).IsEquivalentTo(new[] { "A" }); // Helper.X
        await Assert.That((await MembersFor(18)).ToArray()).IsEquivalentTo(new[] { "C" }); // Helper.Y
        await Assert.That((await MembersFor(7)).ToArray()).IsEquivalentTo(new[] { "B" });
    }

    [Test]
    public async Task AReturnedTypeIsReachedThroughItsMembers()
    {
        await Assert.That((await MembersFor(23)).ToArray()).IsEquivalentTo(new[] { "E" }); // Items.MoveNext
    }

    [Test]
    public async Task BlankAndCommentLinesSelectNothing()
    {
        await Assert.That(await MembersFor(6, 11)).IsEmpty();
    }

    [Test]
    public async Task ALineOutsideAnyMemberSelectsItsWholeType()
    {
        await Assert.That((await MembersFor(15)).ToArray()).IsEquivalentTo(new[] { "A", "C" }); // "internal static class Helper"
    }

    [Test]
    public async Task ChangesOutsideTheLibrarySelectNothing()
    {
        Dictionary<string, SortedSet<int>> changes = Affected.ParseDiff("""
            diff --git a/docs/benchmarks.md b/docs/benchmarks.md
            --- a/docs/benchmarks.md
            +++ b/docs/benchmarks.md
            @@ -1 +1 @@
            """, "src/Stringlet/");
        await Assert.That(Affected.Members(Fixture.Value, changes, "Stringlet")).IsEmpty();
    }

    private static readonly Lazy<CallGraph> Library = new(() => CallGraph.Build(CoverageTests.Paths.LibrarySource));

    /// <summary>On the real library: a change to the ASCII ignore-case helper reaches the ignore-case members only.</summary>
    [Test]
    public async Task AnIgnoreCaseHelperChangeSelectsIgnoreCaseMembers()
    {
        CallGraph graph = Library.Value;
        GraphMember[] helper = graph.Members.Values.Where(m => m.TypeId.EndsWith(".AsciiIgnoreCase", StringComparison.Ordinal)).ToArray();
        await Assert.That(helper).IsNotEmpty();
        var changes = helper.GroupBy(m => m.File).ToDictionary(g => g.Key, g => new SortedSet<int>(g.Select(m => m.StartLine)));
        SortedSet<string> members = Affected.Members(graph, changes, "Stringlet");
        await Assert.That(members).Contains("Equals");
        await Assert.That(members).Contains("IndexOf");
        await Assert.That(members).DoesNotContain("PadLeft");
        await Assert.That(members).DoesNotContain("Left");

        Selection selection = Affected.Select(BenchmarkCatalog.Load(CoverageTests.Paths), "Stringlet", members);
        await Assert.That(selection.Pairs.Any(p => p.Member == "Equals" && p.Variant == "IgnoreCase")).IsTrue();
    }
}
