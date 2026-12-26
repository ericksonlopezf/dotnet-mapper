// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level06_FaultModelsAndRecovery : ILevel
{
    public int LevelNumber => 6;

    public string Title => "Fault Models & Error Handling";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 06: Fault Models, Error Handling & Recovery");
        Console.WriteLine("========================================================================");

        var mapper = new FaultBoundaryMapper();

        // 1. Contract null guard (ArgumentNullException)
        bool nullGuarded = false;
        try
        {
            _ = mapper.MapNumeric(null!);
        }
        catch (ArgumentNullException)
        {
            nullGuarded = true;
        }

        // 2. Narrowing numeric overflow protection via checked(...) cast (BC-009 / ELM015)
        bool overflowGuarded = false;
        try
        {
            _ = mapper.MapNumeric(new OverflowSource { LargeCounter = long.MaxValue });
        }
        catch (OverflowException)
        {
            overflowGuarded = true;
        }

        // 3. Undefined ByValue enum runtime guard via Enum.IsDefined (BC-012)
        bool undefinedEnumGuarded = false;
        try
        {
            _ = mapper.MapEnumByValue((SourceStrictCode)999);
        }
        catch (InvalidOperationException)
        {
            undefinedEnumGuarded = true;
        }

        // 4. Railway-Oriented Result<T> error propagation (zero exceptions for domain errors)
        var domainFailure = Result<OverflowSource>.Failure(
            Error.Validation("Counter.OutOfRange", "Counter exceeds 32-bit target capacity."));
        Result<OverflowTarget> projectedFailure = domainFailure.Map(mapper.MapNumeric);

        if (!nullGuarded || !overflowGuarded || !undefinedEnumGuarded || !projectedFailure.IsFailure)
        {
            throw new InvalidOperationException("One or more fault-model guards failed to trigger.");
        }

        Console.WriteLine("  1. ArgumentNullException     : Triggered cleanly on null source reference.");
        Console.WriteLine("  2. checked() OverflowException: Prevented silent narrowing wrap (long.MaxValue -> int).");
        Console.WriteLine("  3. Enum.IsDefined Guard      : Rejected undefined integer enum value (999).");
        Console.WriteLine($"  4. Result<T> Short-Circuit   : Preserved '{projectedFailure.Error.Code}' without throwing.");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

public sealed class OverflowSource
{
    public long LargeCounter { get; set; }
}

/// <summary>Destination model with 32-bit integer.</summary>
public sealed class OverflowTarget
{
    public int LargeCounter { get; set; }
}

/// <summary>Source enum for ByValue validation.</summary>
public enum SourceStrictCode
{
    /// <summary>Ready state.</summary>
    Ready = 1
}

/// <summary>Target enum for ByValue validation.</summary>
public enum TargetStrictCode
{
    /// <summary>Ready state.</summary>
    Ready = 1
}

[Mapper]
public partial class FaultBoundaryMapper
{
    // ELM015 is intentionally acknowledged here to demonstrate runtime checked() overflow protection.
#pragma warning disable ELM015
    /// <summary>Maps with narrowing cast guarded by <c>checked(...)</c>.</summary>
    public partial OverflowTarget MapNumeric(OverflowSource source);
#pragma warning restore ELM015

    /// <summary>Maps enum by numeric value guarded by <c>Enum.IsDefined</c>.</summary>
    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial TargetStrictCode MapEnumByValue(SourceStrictCode source);
}
