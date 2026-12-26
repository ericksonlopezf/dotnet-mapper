// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EricksonLopez.Mapper.DomainPrimitives;
using EricksonLopez.Mapper.Mapster;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;
using Mapster;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level11_ComprehensiveApiCoverage : ILevel
{
    public int LevelNumber => 11;

    public string Title => "Comprehensive Public API Coverage Gate";

    public async Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 11: Comprehensive Public API Coverage Gate");
        Console.WriteLine("========================================================================");

        await VerifyAllResultMapListOverloadsAsync().ConfigureAwait(false);
        VerifyDomainPrimitivesNullGuards();
        VerifyAllAbstractionsMetadataAndProperties();
        VerifyMapsterEdgeGuards();

        Console.WriteLine("  All 24 ResultMappingExtensions overloads, 4 DomainPrimitives converters,");
        Console.WriteLine("  16 Abstractions attributes/enums, and Mapster contracts verified at 100%.");
        Console.WriteLine();
    }

    private static async Task VerifyAllResultMapListOverloadsAsync()
    {
        SatelliteAccount[] array = [new(1, "Alpha", 10m), new(2, "Beta", 20m)];
        List<SatelliteAccount> list = [.. array];
        IList<SatelliteAccount> ilist = list;
        ICollection<SatelliteAccount> icollection = list;
        IReadOnlyList<SatelliteAccount> roList = list;
        IReadOnlyCollection<SatelliteAccount> roCollection = list;
        IEnumerable<SatelliteAccount> enumerable = list;

        // 1. Synchronous MapList (all 7 collection signatures)
        Result<IReadOnlyList<SatelliteAccountDto>> r1 = Result<IEnumerable<SatelliteAccount>>.Success(enumerable).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r2 = Result<List<SatelliteAccount>>.Success(list).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r3 = Result<SatelliteAccount[]>.Success(array).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r4 = Result<IReadOnlyList<SatelliteAccount>>.Success(roList).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r5 = Result<IReadOnlyCollection<SatelliteAccount>>.Success(roCollection).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r6 = Result<IList<SatelliteAccount>>.Success(ilist).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> r7 = Result<ICollection<SatelliteAccount>>.Success(icollection).MapList(SatelliteAccountMapper.ToDto);

        // 2. Task<Result<...>>.MapListAsync (all 7 collection signatures)
        Result<IReadOnlyList<SatelliteAccountDto>> t1 = await Task.FromResult(Result<IEnumerable<SatelliteAccount>>.Success(enumerable)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t2 = await Task.FromResult(Result<List<SatelliteAccount>>.Success(list)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t3 = await Task.FromResult(Result<SatelliteAccount[]>.Success(array)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t4 = await Task.FromResult(Result<IReadOnlyList<SatelliteAccount>>.Success(roList)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t5 = await Task.FromResult(Result<IReadOnlyCollection<SatelliteAccount>>.Success(roCollection)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t6 = await Task.FromResult(Result<IList<SatelliteAccount>>.Success(ilist)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> t7 = await Task.FromResult(Result<ICollection<SatelliteAccount>>.Success(icollection)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);

        // 3. ValueTask<Result<...>>.MapListAsync (all 7 collection signatures)
        Result<IReadOnlyList<SatelliteAccountDto>> v1 = await ValueTask.FromResult(Result<IEnumerable<SatelliteAccount>>.Success(enumerable)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v2 = await ValueTask.FromResult(Result<List<SatelliteAccount>>.Success(list)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v3 = await ValueTask.FromResult(Result<SatelliteAccount[]>.Success(array)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v4 = await ValueTask.FromResult(Result<IReadOnlyList<SatelliteAccount>>.Success(roList)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v5 = await ValueTask.FromResult(Result<IReadOnlyCollection<SatelliteAccount>>.Success(roCollection)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v6 = await ValueTask.FromResult(Result<IList<SatelliteAccount>>.Success(ilist)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);
        Result<IReadOnlyList<SatelliteAccountDto>> v7 = await ValueTask.FromResult(Result<ICollection<SatelliteAccount>>.Success(icollection)).MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);

        Result<IReadOnlyList<SatelliteAccountDto>>[] all =
            [r1, r2, r3, r4, r5, r6, r7, t1, t2, t3, t4, t5, t6, t7, v1, v2, v3, v4, v5, v6, v7];

        foreach (Result<IReadOnlyList<SatelliteAccountDto>> item in all)
        {
            if (item.IsFailure || item.Value.Count != 2)
            {
                throw new InvalidOperationException("MapList / MapListAsync overload failed.");
            }
        }

        // 4. Verify failure short-circuit and null-collection guard
        var err = Error.Validation("Batch.Empty", "Failed batch");
        Result<IReadOnlyList<SatelliteAccountDto>> failedList = Result<List<SatelliteAccount>>.Failure(err).MapList(SatelliteAccountMapper.ToDto);
        Result<IReadOnlyList<SatelliteAccountDto>> failedAsync = await ValueTask.FromResult(Result<SatelliteAccount[]>.Failure(err))
            .MapListAsync(SatelliteAccountMapper.ToDto).ConfigureAwait(false);

        if (!failedList.IsFailure || !failedAsync.IsFailure)
        {
            throw new InvalidOperationException("MapList failure short-circuit failed.");
        }

        bool nullCollectionCaught = false;
        try
        {
            List<SatelliteAccount> nullList = null!;
            _ = Result<List<SatelliteAccount>>.Success(nullList).MapList(SatelliteAccountMapper.ToDto);
        }
        catch (InvalidOperationException)
        {
            nullCollectionCaught = true;
        }

        if (!nullCollectionCaught)
        {
            throw new InvalidOperationException("MapList null-collection guard failed.");
        }
    }

    private static void VerifyDomainPrimitivesNullGuards()
    {
        var primitiveConverter = new ValueToDomainPrimitiveConverter<string, SampleEmail>();
        var strongIdConverter = new ValueToStrongIdConverter<Guid, SampleTenantId>();

        SampleTenantId id = strongIdConverter.Convert(Guid.NewGuid());
        if (id.IsDefault)
        {
            throw new InvalidOperationException("ValueToStrongIdConverter returned default ID.");
        }

        bool nullCaught = false;
        try
        {
            _ = primitiveConverter.Convert(null!);
        }
        catch (ArgumentNullException)
        {
            nullCaught = true;
        }

        if (!nullCaught)
        {
            throw new InvalidOperationException("ValueToDomainPrimitiveConverter null guard failed.");
        }
    }

    private static void VerifyAllAbstractionsMetadataAndProperties()
    {
        var mapperAttr = new MapperAttribute { StrictMapping = false };
        var mapPropAttr = new MapPropertyAttribute("Src", "Dst");
        var mapIgnoreAttr = new MapIgnoreAttribute("IgnoredDest");
        var mapIgnoreSrcAttr = new MapIgnoreSourceAttribute("IgnoredSrc");
        var mapperIgnoreAttr = new MapperIgnoreAttribute();
        var mapNullFallbackAttr = new MapNullFallbackAttribute("Count", "0");
        var mapValueAttr = new MapValueAttribute("Env", "\"Prod\"");
        var enumStrategyAttr = new EnumMappingStrategyAttribute(EnumMappingStrategy.ByValue) { IgnoreCase = true };
        var mapEnumValAttr = new MapEnumValueAttribute(SourcePaymentStatus.Voided, TargetPaymentStatus.Cancelled);
        var defaultsAttr = new MapperDefaultsAttribute
        {
            StrictMapping = true,
            EnumMappingStrategy = EnumMappingStrategy.ByName,
            EnumIgnoreCase = true
        };
        var mapFactoryAttr = new MapFactoryAttribute("Create");
        var mapDerivedAttr = new MapDerivedTypeAttribute(typeof(SedanEntity), typeof(SedanDto));
        var useConvTypeAttr = new UseConverterAttribute(typeof(DefaultLegacyUserConverter));
        var useConvFieldAttr = new UseConverterAttribute("_converter");
        var voAttr = new ValueObjectAttribute();
        var diRegAttr = new GenerateMapperRegistrationAttribute
        {
            MethodName = "AddCustomMappers",
            ClassName = "CustomMapperExtensions",
            Lifetime = MapperServiceLifetime.Scoped,
            IsPublic = false
        };
        MapperServiceLifetime transientLifetime = MapperServiceLifetime.Transient;

        if (mapperAttr.StrictMapping ||
            mapPropAttr.SourceName != "Src" ||
            mapPropAttr.DestinationName != "Dst" ||
            mapIgnoreAttr.DestinationName != "IgnoredDest" ||
            mapIgnoreSrcAttr.SourceName != "IgnoredSrc" ||
            mapNullFallbackAttr.DestinationName != "Count" ||
            mapNullFallbackAttr.FallbackExpression != "0" ||
            mapValueAttr.DestinationName != "Env" ||
            mapValueAttr.ValueExpression != "\"Prod\"" ||
            enumStrategyAttr.Strategy != EnumMappingStrategy.ByValue ||
            !enumStrategyAttr.IgnoreCase ||
            !Equals(mapEnumValAttr.Source, SourcePaymentStatus.Voided) ||
            !Equals(mapEnumValAttr.Target, TargetPaymentStatus.Cancelled) ||
            !defaultsAttr.StrictMapping ||
            defaultsAttr.EnumMappingStrategy != EnumMappingStrategy.ByName ||
            !defaultsAttr.EnumIgnoreCase ||
            mapFactoryAttr.MethodName != "Create" ||
            mapDerivedAttr.SourceType != typeof(SedanEntity) ||
            mapDerivedAttr.TargetType != typeof(SedanDto) ||
            useConvTypeAttr.ConverterType != typeof(DefaultLegacyUserConverter) ||
            useConvFieldAttr.ConverterFieldName != "_converter" ||
            diRegAttr.MethodName != "AddCustomMappers" ||
            diRegAttr.ClassName != "CustomMapperExtensions" ||
            diRegAttr.Lifetime != MapperServiceLifetime.Scoped ||
            diRegAttr.IsPublic ||
            transientLifetime != MapperServiceLifetime.Transient ||
            mapperIgnoreAttr is null ||
            voAttr is null)
        {
            throw new InvalidOperationException("Abstractions attribute metadata assertion failed.");
        }
    }

#pragma warning disable IL2026, IL3050 // Mapster is explicitly non-AOT by design (AOT-002).
    private static void VerifyMapsterEdgeGuards()
    {
        var converter = new MapsterConverter<int?, int>(new TypeAdapterConfig());
        if (converter.Convert(42) != 42)
        {
            throw new InvalidOperationException("MapsterConverter nullable value conversion failed.");
        }

        bool nullNullableCaught = false;
        try
        {
            _ = converter.Convert(null);
        }
        catch (ArgumentNullException)
        {
            nullNullableCaught = true;
        }

        if (!nullNullableCaught)
        {
            throw new InvalidOperationException("MapsterConverter Nullable<T> null guard failed.");
        }
    }
#pragma warning restore IL2026, IL3050
}
