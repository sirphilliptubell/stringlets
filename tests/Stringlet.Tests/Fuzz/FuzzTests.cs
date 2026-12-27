using System.Globalization;

namespace Stringlets.Tests;

/// <summary>
/// Fuzzes Stringlet against string on texts of up to 1,500 characters. Each run has new texts, unless these are set:
/// STRINGLET_FUZZ_SEED (the first text's seed), STRINGLET_FUZZ_TEXTS (how many) and STRINGLET_FUZZ_SECONDS (as many as fit, on
/// every core, for the scheduled run in .github/workflows/fuzz.yml).
/// </summary>
public class FuzzTests
{
    private const int DefaultTexts = 20_000;

    [Test]
    public void StringletMatchesString()
    {
        int seed = Setting("STRINGLET_FUZZ_SEED") ?? Guid.NewGuid().GetHashCode();
        TimeSpan? time = Setting("STRINGLET_FUZZ_SECONDS") is { } seconds ? TimeSpan.FromSeconds(seconds) : null;
        int threads = time is null ? 2 : Math.Max(2, Environment.ProcessorCount);
        (long compared, string? failure) = Fuzzer.Run(FuzzOperations.All, seed, Setting("STRINGLET_FUZZ_TEXTS") ?? DefaultTexts, time, threads);
        Console.WriteLine($"Compared {compared} operations, from seed {seed}.");
        if (failure is not null) throw new DiffException(failure);
    }

    /// <summary>A mistake in one position of long text is found, made small, and found again from the seed that is reported.</summary>
    [Test]
    public async Task FindsAPlantedMistakeInLongText()
    {
        var planted = new FuzzOperation("planted", c => c.S.IndexOf(c.C), c => c.SV.IndexOf(c.C) is var at && at == 72 ? 73 : at);
        string? failure = Fuzzer.Run([.. FuzzOperations.All, planted], 1, 100_000, null, 2).Failure;
        await Assert.That(failure).IsNotNull();
        await Assert.That(failure!).StartsWith("planted ");
        await Assert.That(failure!).Contains("string:      72");

        int from = failure!.IndexOf("STRINGLET_FUZZ_SEED=", StringComparison.Ordinal) + "STRINGLET_FUZZ_SEED=".Length;
        int seed = int.Parse(failure.Substring(from, failure.IndexOf(' ', from) - from), CultureInfo.InvariantCulture);
        await Assert.That(Fuzzer.Run([.. FuzzOperations.All, planted], seed, 1, null, 1).Failure).IsNotNull();
    }

    /// <summary>A wrong result that comes only once is a failure too, as a mistake in a cache would look like that.</summary>
    [Test]
    public async Task ReportsAResultThatChanges()
    {
        int calls = 0;
        var planted = new FuzzOperation("planted", _ => 1, _ => System.Threading.Interlocked.Increment(ref calls) == 500 ? 2 : 1);
        string? failure = Fuzzer.Run([planted], 1, 1000, null, 2).Failure;
        await Assert.That(failure).IsNotNull();
        await Assert.That(failure!).Contains("does not always differ");
    }

    /// <summary>The thresholds come from reflection, which would find only the eight sizes of vectors if they were no longer constants.</summary>
    [Test]
    public async Task KnowsTheThresholds()
    {
        await Assert.That(FuzzGenerator.Thresholds.Length).IsGreaterThan(12);
    }

    private static int? Setting(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? int.Parse(value, CultureInfo.InvariantCulture) : null;
}
