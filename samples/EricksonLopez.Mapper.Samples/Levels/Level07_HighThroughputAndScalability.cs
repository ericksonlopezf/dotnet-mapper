// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level07_HighThroughputAndScalability : ILevel
{
    public int LevelNumber => 7;

    public string Title => "High-Throughput & Zero-Allocation";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 07: High-Throughput, Zero-Allocation & Scalability");
        Console.WriteLine("========================================================================");

        var payload = new FastPayload(Guid.NewGuid(), "high-throughput", DateTime.UtcNow);
        _ = FastScalabilityMapper.Map(payload);

        const int iterations = 1_000_000;
        var sw = Stopwatch.StartNew();
        int checksum = 0;
        for (int i = 0; i < iterations; i++)
        {
            FastPayloadDto mapped = FastScalabilityMapper.Map(payload);
            checksum += mapped.Tag.Length;
        }
        sw.Stop();

        // Measure allocation of zero-alloc enum -> string switch emission
        _ = FastScalabilityMapper.StatusToName(FastHealthState.Healthy);
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        int nameLen = 0;
        for (int i = 0; i < 10_000; i++)
        {
            nameLen += FastScalabilityMapper.StatusToName(FastHealthState.Healthy).Length;
        }
        long allocAfter = GC.GetAllocatedBytesForCurrentThread();

        // Pre-sized ImmutableArray<T> mapping
        var batch = new FastBatch([payload, payload, payload]);
        FastBatchDto batchDto = FastScalabilityMapper.MapBatch(batch);

        if (checksum <= 0 || nameLen <= 0 || batchDto.Items.Length != 3)
        {
            throw new InvalidOperationException("Throughput verification failed.");
        }

        Console.WriteLine($"  1,000,000 mappings : {sw.ElapsedMilliseconds} ms ({iterations / Math.Max(sw.Elapsed.TotalSeconds, 0.0001):N0} ops/sec)");
        Console.WriteLine($"  Enum->string (10k) : {allocAfter - allocBefore} bytes allocated (nameof switch)");
        Console.WriteLine($"  ImmutableArray<T>  : {batchDto.Items.Length} items via pre-sized builder");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

/// <summary>Health state enum for zero-allocation enum-to-string switch mapping.</summary>
public enum FastHealthState
{
    /// <summary>Healthy service.</summary>
    Healthy,
    /// <summary>Degraded service.</summary>
    Degraded
}

/// <summary>Lightweight immutable struct payload.</summary>
public readonly record struct FastPayload(Guid Id, string Tag, DateTime TimestampUtc);

/// <summary>Lightweight immutable struct DTO.</summary>
public readonly record struct FastPayloadDto(Guid Id, string Tag, DateTime TimestampUtc);

/// <summary>Source batch wrapper.</summary>
public sealed record FastBatch(ImmutableArray<FastPayload> Items);

/// <summary>Destination batch wrapper.</summary>
public sealed record FastBatchDto(ImmutableArray<FastPayloadDto> Items);

/// <summary>Zero-overhead static partial mapper for hot paths.</summary>
[Mapper]
public static partial class FastScalabilityMapper
{
    /// <summary>Maps a value-type payload with zero boxing.</summary>
    public static partial FastPayloadDto Map(FastPayload source);

    /// <summary>Maps an enum member to its string name via <c>nameof(...)</c> switch.</summary>
    public static partial string StatusToName(FastHealthState state);

    /// <summary>Maps an <see cref="ImmutableArray{T}"/> via pre-sized builder.</summary>
    public static partial FastBatchDto MapBatch(FastBatch source);
}
