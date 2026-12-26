// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level04_AdvancedPipelinesAndTooling : ILevel
{
    public int LevelNumber => 4;

    public string Title => "Advanced Pipelines & Compile-Time Tooling";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 04: Advanced Pipelines & Compile-Time Tooling");
        Console.WriteLine("========================================================================");

        // 1. Positional record constructor binding + [MapFactory] invariant protection
        var accountRequest = new OpenLedgerAccountRequest(Guid.NewGuid(), "Treasury", 10_000m);
        var ledgerMapper = new LedgerPipelineMapper();
        LedgerAccountEntity entity = ledgerMapper.CreateAccount(accountRequest);
        LedgerAccountSummaryDto summary = ledgerMapper.ToSummary(entity);

        if (summary.Id != entity.Id || summary.Owner != "Treasury" || summary.Balance != 10_000m)
        {
            throw new InvalidOperationException("[MapFactory] / record mapping mismatch.");
        }

        // 2. [MapDerivedType] reflection-free polymorphic dispatch
        TransportEntity[] fleet =
        [
            new SedanEntity(Guid.NewGuid(), "Toyota", 4),
            new FreightTruckEntity(Guid.NewGuid(), "Volvo", 24.5m)
        ];

        var fleetMapper = new FleetDispatchMapper();
        foreach (TransportEntity vehicle in fleet)
        {
            TransportDto mapped = fleetMapper.Map(vehicle);
            switch (mapped)
            {
                case SedanDto sedan:
                    Console.WriteLine($"  Polymorphic Sedan : {sedan.Brand}, Doors={sedan.DoorCount}");
                    break;
                case FreightTruckDto truck:
                    Console.WriteLine($"  Polymorphic Truck : {truck.Brand}, Payload={truck.MaxLoadTons}t");
                    break;
                default:
                    throw new InvalidOperationException("Unexpected polymorphic subtype.");
            }
        }

        // 3. [Mapper] partial interface -> generated *Impl class & Roslyn Analyzer verification
        ITransportSummaryMapper interfaceMapper = new TransportSummaryMapperImpl();
        LedgerAccountSummaryDto viaInterface = interfaceMapper.Project(entity);

        if (viaInterface != summary)
        {
            throw new InvalidOperationException("Interface mapper *Impl produced divergent output.");
        }

        Console.WriteLine($"  Interface Mapper  : {typeof(TransportSummaryMapperImpl).Name} -> {viaInterface.Owner}");
        Console.WriteLine("  Roslyn Tooling    : Generator (*.g.cs) + Analyzers (ELM008, ELM009, ELM012) verified at build time.");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

/// <summary>Request record for opening a ledger account.</summary>
public sealed record OpenLedgerAccountRequest(Guid Id, string Owner, decimal InitialBalance);

/// <summary>Summary DTO record mapped via positional primary constructor.</summary>
public sealed record LedgerAccountSummaryDto(Guid Id, string Owner, decimal Balance);

/// <summary>Domain entity enforcing non-negative balance via private constructor + static factory.</summary>
public sealed class LedgerAccountEntity
{
    public Guid Id { get; }
    public string Owner { get; }
    public decimal Balance { get; }

    private LedgerAccountEntity(Guid id, string owner, decimal balance)
    {
        Id = id;
        Owner = owner;
        Balance = balance;
    }

    /// <summary>Invariant-enforcing factory method bound via [MapFactory].</summary>
    public static LedgerAccountEntity Create(Guid id, string owner, decimal initialBalance)
    {
        if (string.IsNullOrWhiteSpace(owner))
        {
            throw new ArgumentException("Owner cannot be empty.", nameof(owner));
        }

        if (initialBalance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(initialBalance), "Balance cannot be negative.");
        }

        return new LedgerAccountEntity(id, owner.Trim(), initialBalance);
    }
}

/// <summary>Mapper exercising [MapFactory] and positional record binding.</summary>
[Mapper]
public partial class LedgerPipelineMapper
{
    [MapFactory(nameof(LedgerAccountEntity.Create))]
    public partial LedgerAccountEntity CreateAccount(OpenLedgerAccountRequest request);

    /// <summary>Projects a <see cref="LedgerAccountEntity"/> to a positional record DTO.</summary>
    public partial LedgerAccountSummaryDto ToSummary(LedgerAccountEntity entity);
}

/// <summary>Interface mapper triggering concrete <c>TransportSummaryMapperImpl</c> emission.</summary>
[Mapper]
public partial interface ITransportSummaryMapper
{
    /// <summary>Projects a <see cref="LedgerAccountEntity"/> to a summary DTO.</summary>
    LedgerAccountSummaryDto Project(LedgerAccountEntity entity);
}

/// <summary>Abstract vehicle base entity.</summary>
public abstract record TransportEntity(Guid Id, string Brand);

/// <summary>Concrete sedan entity.</summary>
public sealed record SedanEntity(Guid Id, string Brand, int DoorCount) : TransportEntity(Id, Brand);

/// <summary>Concrete truck entity.</summary>
public sealed record FreightTruckEntity(Guid Id, string Brand, decimal MaxLoadTons) : TransportEntity(Id, Brand);

/// <summary>Abstract vehicle base DTO.</summary>
public abstract record TransportDto(Guid Id, string Brand);

/// <summary>Concrete sedan DTO.</summary>
public sealed record SedanDto(Guid Id, string Brand, int DoorCount) : TransportDto(Id, Brand);

/// <summary>Concrete truck DTO.</summary>
public sealed record FreightTruckDto(Guid Id, string Brand, decimal MaxLoadTons) : TransportDto(Id, Brand);

/// <summary>Polymorphic dispatch mapper emitting pattern-matching switch expressions.</summary>
[Mapper]
public partial class FleetDispatchMapper
{
    /// <summary>Dispatches a <see cref="TransportEntity"/> to its derived DTO subtype.</summary>
    [MapDerivedType(typeof(SedanEntity), typeof(SedanDto))]
    [MapDerivedType(typeof(FreightTruckEntity), typeof(FreightTruckDto))]
    public partial TransportDto Map(TransportEntity source);

    /// <summary>Maps a <see cref="SedanEntity"/> to a <see cref="SedanDto"/>.</summary>
    public partial SedanDto MapSedan(SedanEntity source);

    /// <summary>Maps a <see cref="FreightTruckEntity"/> to a <see cref="FreightTruckDto"/>.</summary>
    public partial FreightTruckDto MapTruck(FreightTruckEntity source);
}
