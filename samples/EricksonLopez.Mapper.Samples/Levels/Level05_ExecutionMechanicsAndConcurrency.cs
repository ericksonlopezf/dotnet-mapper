// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level05_ExecutionMechanicsAndConcurrency : ILevel
{
    public int LevelNumber => 5;

    public string Title => "Execution Mechanics & Concurrency";

    public async Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 05: Execution Mechanics & Concurrency");
        Console.WriteLine("========================================================================");

        // 1. Stateless thread-safe parallel batch mapping via PLINQ (static partial mapper)
        const int batchSize = 50_000;
        var sourceBatch = Enumerable.Range(1, batchSize)
            .Select(i => new TelemetrySample(i, $"sensor-{i % 16}", i * 0.25))
            .ToList();

        List<TelemetrySampleDto> parallelProjected = sourceBatch
            .AsParallel()
            .WithDegreeOfParallelism(Environment.ProcessorCount)
            .Select(StaticBatchTelemetryMapper.Map)
            .ToList();

        if (parallelProjected.Count != batchSize)
        {
            throw new InvalidOperationException("Parallel batch count mismatch.");
        }

        // 2. Concurrent Task.WhenAll + CancellationToken + ValueTask Result mapping
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Task<Result<TelemetrySampleDto>>[] tasks = Enumerable.Range(1, 8)
            .Select(i => ProjectWithCancellationAsync(new TelemetrySample(i, $"node-{i}", 99.5), cts.Token).AsTask())
            .ToArray();

        Result<TelemetrySampleDto>[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
        if (results.Any(r => r.IsFailure))
        {
            throw new InvalidOperationException("Concurrent Result projection failed unexpectedly.");
        }

        // 3. Verify cooperative cancellation propagation
        using var preCancelled = new CancellationTokenSource();
        await preCancelled.CancelAsync().ConfigureAwait(false);
        bool cancelledObserved = false;
        try
        {
            await ProjectWithCancellationAsync(sourceBatch[0], preCancelled.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            cancelledObserved = true;
        }

        if (!cancelledObserved)
        {
            throw new InvalidOperationException("CancellationToken was not honored.");
        }

        Console.WriteLine($"  PLINQ Batch Mapped  : {parallelProjected.Count:N0} records across {Environment.ProcessorCount} cores.");
        Console.WriteLine($"  Async Result Batch  : {results.Length} concurrent ValueTask projections succeeded.");
        Console.WriteLine($"  Cancellation Guard  : Cooperative OperationCanceledException verified.");
        Console.WriteLine();
    }

    private static async ValueTask<Result<TelemetrySampleDto>> ProjectWithCancellationAsync(
        TelemetrySample sample,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();

        ValueTask<Result<TelemetrySample>> valueTask = ValueTask.FromResult(Result<TelemetrySample>.Success(sample));
        return await valueTask.MapAsync(StaticBatchTelemetryMapper.Map).ConfigureAwait(false);
    }
}

/// <summary>Telemetry reading source record.</summary>
public sealed record TelemetrySample(int Sequence, string SensorId, double Value);

/// <summary>Telemetry reading DTO record.</summary>
public sealed record TelemetrySampleDto(int Sequence, string SensorId, double Value);

/// <summary>Stateless static partial mapper ideal for parallel and hot-path execution.</summary>
[Mapper]
public static partial class StaticBatchTelemetryMapper
{
    /// <summary>Maps a <see cref="TelemetrySample"/> to a <see cref="TelemetrySampleDto"/>.</summary>
    public static partial TelemetrySampleDto Map(TelemetrySample source);
}
