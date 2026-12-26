// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Tests.Common;
using Xunit;

namespace EricksonLopez.Mapper.IntegrationTests;

public class StressOrder
{
    public Guid OrderId { get; set; }
    public string Customer { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public List<int> LineItems { get; set; } = new();
}

public class StressOrderDto
{
    public Guid OrderId { get; set; }
    public string Customer { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public List<int> LineItems { get; set; } = new();
}

[Mapper]
public partial class StressOrderMapper
{
    public partial StressOrderDto Map(StressOrder source);
}

public class ScalingLineItemSource
{
    public int Sku { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ScalingLineItemDest
{
    public int Sku { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class ScalingCatalogSource
{
    public List<ScalingLineItemSource> Items { get; set; } = new();
}

public class ScalingCatalogDest
{
    public List<ScalingLineItemDest> Items { get; set; } = new();
}

[Mapper]
public partial class ScalingCatalogMapper
{
    public partial ScalingCatalogDest Map(ScalingCatalogSource source);
    public partial ScalingLineItemDest MapItem(ScalingLineItemSource source);
}

public struct PointStructSource
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

public struct PointStructTarget
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }
}

[Mapper]
public partial class PointStructMapper
{
    public partial PointStructTarget Map(PointStructSource source);
}

/// <summary>
/// Ported Challenger M2 / M3 concurrency, 100k collection scaling, and zero-allocation contract integration tests.
/// Adheres to ADR-021 (Method_Scenario_Expected).
/// </summary>
public class StressAndContractIntegrationTests
{
    [Fact(Timeout = 30000)]
    public async Task StressOrderMapper_WhenInvokedAcross50ThreadsWith25000Operations_ShouldCompleteWithoutErrorsOrDataRaces()
    {
        var mapper = new StressOrderMapper();
        const int threads = 50;
        const int opsPerThread = 500;
        const int totalOps = threads * opsPerThread;

        using var barrier = new Barrier(threads);
        var exceptions = new ConcurrentBag<Exception>();
        int completedCount = 0;

        var tasks = new Task[threads];
        for (int t = 0; t < threads; t++)
        {
            int tid = t;
            tasks[t] = Task.Factory.StartNew(() =>
            {
                barrier.SignalAndWait();
                for (int op = 0; op < opsPerThread; op++)
                {
                    try
                    {
                        var orderId = Guid.NewGuid();
                        var order = new StressOrder
                        {
                            OrderId = orderId,
                            Customer = $"Cust_{tid}_{op}",
                            Total = tid * 1000m + op,
                            LineItems = new List<int> { tid, op }
                        };

                        var dto = mapper.Map(order);
                        if (dto.OrderId == orderId &&
                            dto.Customer == order.Customer &&
                            dto.Total == order.Total &&
                            dto.LineItems.Count == 2 &&
                            !ReferenceEquals(dto.LineItems, order.LineItems))
                        {
                            Interlocked.Increment(ref completedCount);
                        }
                    }
                    catch (Exception ex)
                    {
                        exceptions.Add(ex);
                    }
                }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        await Task.WhenAll(tasks);

        exceptions.Should().BeEmpty();
        completedCount.Should().Be(totalOps);
    }

    [Fact]
    public void ScalingCatalogMapper_WhenMapping100000ItemCollection_ShouldMapAllElementsCleanly()
    {
        const int itemCount = 100_000;
        var source = new ScalingCatalogSource { Items = new List<ScalingLineItemSource>(itemCount) };
        for (int i = 0; i < itemCount; i++)
        {
            source.Items.Add(new ScalingLineItemSource { Sku = i, Name = $"Item_{i}" });
        }

        var mapper = new ScalingCatalogMapper();
        var result = mapper.Map(source);

        result.Items.Should().HaveCount(itemCount);
        result.Items[0].Sku.Should().Be(0);
        result.Items[0].Name.Should().Be("Item_0");
        result.Items[itemCount - 1].Sku.Should().Be(itemCount - 1);
        result.Items[itemCount - 1].Name.Should().Be($"Item_{itemCount - 1}");
    }

    [Fact]
    public void PointStructMapper_WhenExecutedAfterTier1Warmup_ShouldAllocateZeroHeapBytes()
    {
        var mapper = new PointStructMapper();
        var source = new PointStructSource { X = 1, Y = 2, Z = 3 };

        MapperContractExtensions.AssertZeroAllocations(() =>
        {
            var target = mapper.Map(source);
            if (target.X != 1 || target.Y != 2 || target.Z != 3)
            {
                throw new InvalidOperationException("Unexpected struct mapping output.");
            }
        });
    }
}
