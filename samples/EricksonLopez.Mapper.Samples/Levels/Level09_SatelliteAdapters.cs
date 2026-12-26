// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.DomainPrimitives.Validation;
using EricksonLopez.Mapper.DomainPrimitives;
using EricksonLopez.Mapper.Mapster;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;
using Mapster;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level09_SatelliteAdapters : ILevel
{
    public int LevelNumber => 9;

    public string Title => "Official Satellite Packages & Adapters";

    public async Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 09: Official Satellite Packages & Ecosystem Adapters");
        Console.WriteLine("========================================================================");

        // 1. Assembly-scoped DI registration via [assembly: GenerateMapperRegistration]
        var services = new ServiceCollection();
        services.AddSingleton<IConverter<LegacyUserRecord, ModernUserRecord>, DefaultLegacyUserConverter>();
        services.AddEricksonLopezMapperSamplesMappers();

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var quickMapper = provider.GetRequiredService<QuickOrderMapper>();
        var ifaceMapper = provider.GetRequiredService<ITransportSummaryMapper>();
        _ = ifaceMapper.Project(LedgerAccountEntity.Create(Guid.NewGuid(), "DI-User", 100m));
        _ = quickMapper.ToDto(new QuickOrder { Id = Guid.NewGuid(), TotalAmount = 10m });

        // 2. EricksonLopez.Mapper.DomainPrimitives (all 4 converters)
        var rawGuid = Guid.NewGuid();
        var valueToStrongId = new ValueToStrongIdConverter<Guid, SampleTenantId>();
        SampleTenantId tenantId = valueToStrongId.Convert(rawGuid);
        var strongIdToValue = new StrongIdToValueConverter<SampleTenantId, Guid>();
        Guid roundTrippedGuid = strongIdToValue.Convert(tenantId);

        var valueToEmail = new ValueToDomainPrimitiveConverter<string, SampleEmail>();
        SampleEmail email = valueToEmail.Convert("architect@ericksonlopez.dev");
        var emailToValue = new DomainPrimitiveToValueConverter<SampleEmail, string>();
        string roundTrippedEmail = emailToValue.Convert(email);

        if (roundTrippedGuid != rawGuid || roundTrippedEmail != "architect@ericksonlopez.dev")
        {
            throw new InvalidOperationException("DomainPrimitives converter round-trip failed.");
        }

        // 3. EricksonLopez.Mapper.Result (Map, MapAsync, MapList, MapListAsync)
        var account = new SatelliteAccount(10, "Grace Hopper", 4200m);
        Result<SatelliteAccountDto> syncMapped = Result<SatelliteAccount>.Success(account).Map(SatelliteAccountMapper.ToDto);
        Result<SatelliteAccountDto> taskMapped = await Task.FromResult(Result<SatelliteAccount>.Success(account))
            .MapAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<SatelliteAccountDto> valueTaskMapped = await ValueTask.FromResult(Result<SatelliteAccount>.Success(account))
            .MapAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);

        IEnumerable<SatelliteAccount> sequence = [account];
        Result<IReadOnlyList<SatelliteAccountDto>> listMapped = Result<IEnumerable<SatelliteAccount>>.Success(sequence)
            .MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> taskListMapped = await Task.FromResult(Result<IEnumerable<SatelliteAccount>>.Success(sequence))
            .MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> valueTaskListMapped = await ValueTask.FromResult(Result<IEnumerable<SatelliteAccount>>.Success(sequence))
            .MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);

        if (syncMapped.IsFailure || taskMapped.IsFailure || valueTaskMapped.IsFailure ||
            listMapped.Value.Count != 1 || taskListMapped.Value.Count != 1 || valueTaskListMapped.Value.Count != 1)
        {
            throw new InvalidOperationException("Result mapping extensions validation failed.");
        }

        // 4. EricksonLopez.Mapper.Mapster (Explicitly non-AOT legacy migration bridge)
        RunMapsterBridge();

        Console.WriteLine($"  DI Auto-Reg        : AddEricksonLopezMapperSamplesMappers() resolved class + interface mappers.");
        Console.WriteLine($"  DomainPrimitives   : TenantId={tenantId.Value}, Email={roundTrippedEmail}");
        Console.WriteLine($"  Result Extensions  : Map, MapAsync(Task/ValueTask), MapList, MapListAsync(Task/ValueTask) passed.");
        Console.WriteLine();
    }

#pragma warning disable IL2026, IL3050 // Mapster is explicitly non-AOT by design (AOT-002).
    private static void RunMapsterBridge()
    {
        var config = new TypeAdapterConfig();
        config.NewConfig<MapsterLegacyCustomer, MapsterModernCustomer>()
            .Map(d => d.DisplayName, s => s.Name.Trim().ToUpperInvariant());

        IConverter<MapsterLegacyCustomer, MapsterModernCustomer> converter =
            new MapsterConverter<MapsterLegacyCustomer, MapsterModernCustomer>(config);

        MapsterModernCustomer adapted = converter.Convert(new MapsterLegacyCustomer("  Ada  "));

        var customConfig = new TypeAdapterConfig();
        customConfig.UseConverter(new MapsterCustomCustomerConverter());
        MapsterModernCustomer customAdapted = new MapsterLegacyCustomer("  Grace  ").Adapt<MapsterModernCustomer>(customConfig);

        if (adapted.DisplayName != "ADA" || customAdapted.DisplayName != "GRACE")
        {
            throw new InvalidOperationException("Mapster bridge validation failed.");
        }

        Console.WriteLine($"  Mapster Bridge     : '{adapted.DisplayName}' & '{customAdapted.DisplayName}' (isolated TypeAdapterConfig)");
    }
#pragma warning restore IL2026, IL3050
}

/// <summary>Strongly-typed tenant ID implementing <see cref="IStrongId{TSelf,TValue}"/>.</summary>
public readonly record struct SampleTenantId(Guid Value) : IStrongId<SampleTenantId, Guid>
{
    public bool IsDefault => Value == Guid.Empty;
    public static string PrimitiveName => "TenantId";
    public static SampleTenantId Empty => new(Guid.Empty);
    public static SampleTenantId Create() => new(Guid.NewGuid());
    public static SampleTenantId Create(Guid value) => new(value);
    public static bool TryCreate(Guid value, out SampleTenantId result, out PrimitiveError validationError)
    {
        result = new SampleTenantId(value);
        validationError = default;
        return true;
    }
    public int CompareTo(SampleTenantId other) => Value.CompareTo(other.Value);
}

/// <summary>Email domain primitive implementing <see cref="IDomainPrimitive{TSelf,TValue}"/>.</summary>
public readonly record struct SampleEmail(string Value) : IDomainPrimitive<SampleEmail, string>
{
    public bool IsDefault => string.IsNullOrEmpty(Value);
    public static string PrimitiveName => "Email";
    public static SampleEmail Create(string value) => new(value);
    public static bool TryCreate(string value, out SampleEmail result, out PrimitiveError validationError)
    {
        result = new SampleEmail(value);
        validationError = default;
        return true;
    }
    public int CompareTo(SampleEmail other) => string.Compare(Value, other.Value, StringComparison.Ordinal);
}

/// <summary>Source account for Result mapping extensions.</summary>
public sealed record SatelliteAccount(int Id, string Owner, decimal Balance);

/// <summary>Destination DTO for Result mapping extensions.</summary>
public sealed record SatelliteAccountDto(int Id, string Owner, decimal Balance);

/// <summary>Static mapper used by Result projection extensions.</summary>
[Mapper]
public static partial class SatelliteAccountMapper
{
    /// <summary>Projects a <see cref="SatelliteAccount"/> to <see cref="SatelliteAccountDto"/>.</summary>
    public static partial SatelliteAccountDto ToDto(SatelliteAccount source);
}

/// <summary>Legacy customer model for Mapster bridge.</summary>
public sealed record MapsterLegacyCustomer(string Name);

/// <summary>Modern customer model for Mapster bridge.</summary>
public sealed record MapsterModernCustomer(string DisplayName)
{
    /// <summary>Parameterless constructor for Mapster adapter instantiation.</summary>
    public MapsterModernCustomer() : this(string.Empty) { }
}

/// <summary>Custom AOT-safe converter registered into Mapster's <see cref="TypeAdapterConfig"/>.</summary>
public sealed class MapsterCustomCustomerConverter : IConverter<MapsterLegacyCustomer, MapsterModernCustomer>
{
    public MapsterModernCustomer Convert(MapsterLegacyCustomer source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new MapsterModernCustomer(source.Name.Trim().ToUpperInvariant());
    }
}
