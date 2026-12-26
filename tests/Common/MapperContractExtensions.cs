// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;

namespace EricksonLopez.Mapper.Tests.Common;

/// <summary>
/// Reusable assertion helpers for validating mapping contracts, value equality, and allocation invariants across test suites.
/// </summary>
public static class MapperContractExtensions
{
    public static void AssertZeroAllocations(
        Action action,
        int warmupIterations = 50,
        int measurementIterations = 20)
    {
        ArgumentNullException.ThrowIfNull(action);

        // Warm-up to trigger JIT compilation and static initializers
        for (int i = 0; i < warmupIterations; i++)
        {
            action();
        }

        // Measure allocated bytes on the current thread
        long beforeAllocated = GC.GetAllocatedBytesForCurrentThread();

        for (int i = 0; i < measurementIterations; i++)
        {
            action();
        }

        long afterAllocated = GC.GetAllocatedBytesForCurrentThread();
        long totalAllocated = afterAllocated - beforeAllocated;

        totalAllocated.Should().Be(0, $"expected 0 bytes allocated across {measurementIterations} iterations, but {totalAllocated} bytes were allocated");
    }
}
