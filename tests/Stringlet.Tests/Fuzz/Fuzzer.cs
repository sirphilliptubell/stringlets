using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace Stringlets.Tests;

/// <summary>Runs random operations on random texts and stops at the first that string and Stringlet disagree on.</summary>
internal static class Fuzzer
{
    /// <summary>The operations tried on each text.</summary>
    public const int OperationsPerText = 16;

    /// <summary>
    /// Fuzzes the texts with the seeds from <paramref name="seed"/> on, <paramref name="texts"/> of them or, if given, as many as
    /// fit in <paramref name="time"/>. Several threads run at once, in different cultures, as the library's caches are shared.
    /// </summary>
    /// <returns>The number of operations compared, or a description of what failed.</returns>
    public static (long Compared, string? Failure) Run(IReadOnlyList<FuzzOperation> operations, int seed, int texts, TimeSpan? time, int threads)
    {
        long compared = 0;
        int next = -1;
        string? failure = null;
        Stopwatch clock = Stopwatch.StartNew();
        void Work()
        {
            try
            {
                while (Volatile.Read(ref failure) is null)
                {
                    int index = Interlocked.Increment(ref next);
                    if (time is { } limit ? clock.Elapsed >= limit : index >= texts) return;
                    int textSeed = unchecked(seed + index);
                    var generator = new FuzzGenerator(textSeed);
                    CultureInfo.CurrentCulture = generator.CurrentCulture;
                    for (int i = 0; i < OperationsPerText; i++)
                    {
                        FuzzOperation operation = operations[generator.Next(operations.Count)];
                        FuzzCase arguments = generator.Arguments();
                        if (Differs(operation, arguments)) Interlocked.CompareExchange(ref failure, Describe(operation, arguments, textSeed, seed), null);
                        Interlocked.Increment(ref compared);
                        if (Volatile.Read(ref failure) is not null) return;
                    }
                }
            }
            catch (Exception ex)
            {
                Interlocked.CompareExchange(ref failure, "The fuzzer itself failed: " + ex, null);
            }
        }

        // Threads of its own, so that no other test sees the cultures.
        Thread[] workers = Enumerable.Range(0, threads).Select(_ => new Thread(Work)).ToArray();
        foreach (Thread worker in workers) worker.Start();
        foreach (Thread worker in workers) worker.Join();
        return (compared, failure);
    }

    /// <summary>Unlike <see cref="Diff.Same"/>, a difference counts even if it is gone when the call is repeated, except where .NET is known to do that.</summary>
    private static bool Differs(FuzzOperation operation, FuzzCase c)
    {
        Diff.Outcome expected = Diff.Run(() => operation.OnString(c)), actual = Diff.Run(() => operation.OnStringlet(c));
        if (expected.Matches(actual)) return false;
        if (operation.Orders && TestCultures.StringMisorders(c.Comparison, c.S, c.O)) return false;
        if (operation.SearchesBackByCulture)
        {
            try
            {
                Diff.Same(() => operation.OnString(c), () => operation.OnStringlet(c), () => "");
                return false;
            }
            catch (DiffException)
            {
            }
        }
        return true;
    }

    private static string Describe(FuzzOperation operation, FuzzCase c, int textSeed, int seed)
    {
        bool repeats = Enumerable.Range(0, 5).All(_ => Differs(operation, c));
        if (repeats) c = Shrink(operation, c);
        return $"""
            {operation.Name} [current culture '{CultureInfo.CurrentCulture.Name}']
              string:      {Diff.Run(() => operation.OnString(c))}
              Stringlet:   {Diff.Run(() => operation.OnStringlet(c))}
            {c}
            {(repeats
                ? $"To repeat it: STRINGLET_FUZZ_SEED={textSeed} and STRINGLET_FUZZ_TEXTS=1, on the same target."
                : $"The results above are of a later call: repeated, it does not always differ, so it depends on earlier calls or other threads. The run started at STRINGLET_FUZZ_SEED={seed}; this text's seed is {textSeed}.")}
            """;
    }

    /// <summary>Takes out as much of the texts as it can while the results still differ.</summary>
    private static FuzzCase Shrink(FuzzOperation operation, FuzzCase c)
    {
        Stopwatch clock = Stopwatch.StartNew();
        for (bool shorter = true; shorter;)
        {
            shorter = false;
            foreach ((Func<FuzzCase, FuzzText> get, Func<FuzzCase, FuzzText, FuzzCase> set) in s_texts)
            {
                foreach (int part in new[] { 0, 1, 2 })
                {
                    if (Part(get(c), part) is not { } whole) continue;
                    for (int size = whole.Length; size > 0; size /= 2)
                    {
                        for (int at = 0; at + size <= whole.Length;)
                        {
                            if (clock.Elapsed.TotalSeconds > 10) return c;
                            string rest = whole.Remove(at, size);
                            FuzzCase candidate = set(c, WithPart(get(c), part, rest));
                            if (Differs(operation, candidate))
                            {
                                (c, whole, shorter) = (candidate, rest, true);
                            }
                            else
                            {
                                at += size;
                            }
                        }
                    }
                }
            }
        }
        return c;
    }

    private static readonly (Func<FuzzCase, FuzzText>, Func<FuzzCase, FuzzText, FuzzCase>)[] s_texts =
    [
        (c => c.Text, (c, text) => c with { Text = text }),
        (c => c.Other, (c, text) => c with { Other = text }),
        (c => c.Needle, (c, text) => c with { Needle = text }),
        (c => c.Replacement, (c, text) => c with { Replacement = text }),
    ];

    private static string? Part(FuzzText text, int part) => part switch { 0 => text.Text, 1 => text.Before, _ => text.After };

    private static FuzzText WithPart(FuzzText text, int part, string value) => part switch
    {
        0 => new FuzzText(value, text.Before, text.After),
        1 => new FuzzText(text.Text, value, text.After),
        _ => new FuzzText(text.Text, text.Before, value),
    };
}
