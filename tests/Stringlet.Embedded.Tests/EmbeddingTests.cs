using System.Reflection;

namespace Stringlets.Tests;

/// <summary>Proves the shared suite in this project runs against the embedded copy, not the Stringlets package.</summary>
public class EmbeddingTests
{
    [Test]
    public async Task StringletIsCompiledIntoThisAssemblyAsInternal()
    {
        Type type = typeof(Stringlet);

        await Assert.That(type.Assembly).IsEqualTo(typeof(EmbeddingTests).Assembly);
        await Assert.That(type.IsPublic).IsFalse();
        await Assert.That(typeof(SplitEnumerator).IsPublic).IsFalse();
        await Assert.That(typeof(StringletComparer).IsPublic).IsFalse();
    }

    [Test]
    public async Task NoStringletAssemblyIsReferenced()
    {
        AssemblyName[] references = typeof(EmbeddingTests).Assembly.GetReferencedAssemblies();

        await Assert.That(references.Any(r => r.Name == "Stringlets")).IsFalse();
    }
}
