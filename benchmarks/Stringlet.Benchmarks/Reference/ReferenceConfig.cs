using System;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;

namespace Stringlets.Benchmarks.Reference;

/// <summary>
/// The job every reference benchmark runs under (design D4 of the add-benchmarks-reference change): one launch, three
/// warmups and twelve measured iterations, about five seconds a case, with allocations and BenchmarkDotNet's full JSON,
/// which <c>Stringlet.BenchmarkTools merge</c> reads. With <c>STRINGLET_BENCH_DRY=1</c> it uses the Dry job instead, for
/// smoke runs whose results are never stored.
/// </summary>
public sealed class ReferenceConfig : ManualConfig
{
    public const string JobId = "Reference";

    public ReferenceConfig()
    {
        bool dry = Environment.GetEnvironmentVariable("STRINGLET_BENCH_DRY") == "1";
        AddJob(dry
            ? Job.Dry.WithId("Dry")
            : Job.Default.WithLaunchCount(1).WithWarmupCount(3).WithIterationCount(12).WithId(JobId));
        AddDiagnoser(MemoryDiagnoser.Default);
        AddExporter(JsonExporter.Full);
    }
}
