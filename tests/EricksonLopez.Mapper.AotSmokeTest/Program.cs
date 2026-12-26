// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.DomainPrimitives.Validation;
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.DomainPrimitives;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;

[assembly: GenerateMapperRegistration]

namespace EricksonLopez.Mapper.AotSmokeTest;

// 1. Core POCO / Record / Constructor / required / init / Dotted-Path & VO

[ValueObject]
internal readonly record struct UserId(Guid Value);

[ValueObject]
internal readonly record struct Money(decimal Amount);

internal sealed class CustomerAddress
{
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
}

internal sealed class CustomerDetails
{
    public CustomerAddress Address { get; set; } = new();
}

internal sealed record PersonRecord(string FirstName, string LastName);

internal sealed record PersonDtoRecord(string FirstName, string LastName);

internal sealed class OrderInput
{
    public Guid Id { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string? CouponCode { get; set; }
    public CustomerDetails Details { get; set; } = new();
    public PersonRecord Owner { get; set; } = new(string.Empty, string.Empty);
}

internal sealed class OrderSummaryDto
{
    public OrderSummaryDto(string customerName)
    {
        CustomerName = customerName;
    }

    public UserId Id { get; init; }
    public string CustomerName { get; }
    public Money Total { get; init; }
    public string CouponCode { get; init; } = string.Empty;
    public string SourceTag { get; init; } = string.Empty;
    public required string BillingCity { get; init; }
    public required string PostalCode { get; init; }
    public PersonDtoRecord Owner { get; init; } = new(string.Empty, string.Empty);
}

internal sealed class FactoryProductInput
{
    public string Sku { get; set; } = string.Empty;
    public decimal Price { get; set; }
}

internal sealed class FactoryProductEntity
{
    public string Sku { get; }
    public Money Price { get; }

    private FactoryProductEntity(string sku, Money price)
    {
        Sku = sku;
        Price = price;
    }

    public static FactoryProductEntity Create(string sku, Money price) => new(sku, price);
}

[Mapper(StrictMapping = true)]
internal sealed partial class OrderMapper
{
    [MapProperty("Details.Address.City", nameof(OrderSummaryDto.BillingCity))]
    [MapProperty("Details.Address.PostalCode", nameof(OrderSummaryDto.PostalCode))]
    [MapValue(nameof(OrderSummaryDto.SourceTag), "\"AOT-VERIFIED\"")]
    [MapNullFallback(nameof(OrderSummaryDto.CouponCode), "\"NONE\"")]
    public partial OrderSummaryDto MapOrder(OrderInput source);

    public partial PersonDtoRecord MapPerson(PersonRecord source);

    [MapFactory("Create")]
    public partial FactoryProductEntity MapProduct(FactoryProductInput source);

    public partial decimal UnwrapMoney(Money money);
}

// 2. Polymorphic 3-Level Hierarchy ([MapDerivedType])

internal class VehicleSource
{
    public string Manufacturer { get; set; } = string.Empty;
}

internal class CarSource : VehicleSource
{
    public int Doors { get; set; }
}

internal sealed class ElectricCarSource : CarSource
{
    public int BatteryKwh { get; set; }
}

internal class VehicleDto
{
    public string Manufacturer { get; set; } = string.Empty;
}

internal class CarDto : VehicleDto
{
    public int Doors { get; set; }
}

internal sealed class ElectricCarDto : CarDto
{
    public int BatteryKwh { get; set; }
}

[Mapper(StrictMapping = true)]
internal sealed partial class VehicleMapper
{
    [MapDerivedType(typeof(ElectricCarSource), typeof(ElectricCarDto))]
    [MapDerivedType(typeof(CarSource), typeof(CarDto))]
    public partial VehicleDto MapVehicle(VehicleSource source);

    public partial CarDto MapCar(CarSource source);

    public partial ElectricCarDto MapElectricCar(ElectricCarSource source);
}

// 3. Enums ([Flags] ByName / ByValue, StringToEnum IgnoreCase, Enum -> string)
//    & Comprehensive Collections (Deep-Clone Isolation + Immutable/Frozen/Jagged)

[Flags]
internal enum SourcePermissions
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 4
}

[Flags]
internal enum TargetPermissions
{
    None = 0,
    Read = 10,
    Write = 20,
    Execute = 40
}

[Flags]
internal enum BitPermissions
{
    None = 0,
    Read = 1,
    Write = 2,
    Execute = 4
}

internal enum WorkflowStatus
{
    Pending = 0,
    Active = 1,
    Archived = 2
}

internal sealed class EnumSource
{
    public SourcePermissions PermissionsByName { get; set; }
    public SourcePermissions PermissionsByValue { get; set; }
    public string ParsedStatus { get; set; } = string.Empty;
    public WorkflowStatus StatusText { get; set; }
}

internal sealed class EnumDestByName
{
    public TargetPermissions PermissionsByName { get; set; }
    public WorkflowStatus ParsedStatus { get; set; }
    public string StatusText { get; set; } = string.Empty;
}

internal sealed class EnumDestByValue
{
    public BitPermissions PermissionsByValue { get; set; }
}

internal sealed class CollectionSource
{
    public List<int> IntList { get; set; } = [];
    public int[] IntArray { get; set; } = [];
    public HashSet<string> StringSet { get; set; } = [];
    public Dictionary<string, int> IntDict { get; set; } = [];
    public ImmutableArray<int> ImmutableArr { get; set; } = [];
    public FrozenSet<string> FrozenStrings { get; set; } = FrozenSet<string>.Empty;
    public FrozenDictionary<string, int> FrozenDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public ImmutableHashSet<string> ImmutableSet { get; set; } = [];
    public ImmutableDictionary<string, int> ImmutableDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public int[][] JaggedMatrix { get; set; } = [];
}

internal sealed class CollectionDest
{
    public List<int> IntList { get; set; } = [];
    public int[] IntArray { get; set; } = [];
    public HashSet<string> StringSet { get; set; } = [];
    public Dictionary<string, int> IntDict { get; set; } = [];
    public ImmutableArray<int> ImmutableArr { get; set; } = [];
    public FrozenSet<string> FrozenStrings { get; set; } = FrozenSet<string>.Empty;
    public FrozenDictionary<string, int> FrozenDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public ImmutableHashSet<string> ImmutableSet { get; set; } = [];
    public ImmutableDictionary<string, int> ImmutableDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public int[][] JaggedMatrix { get; set; } = [];
}

[Mapper(StrictMapping = true)]
internal sealed partial class EnumAndCollectionMapper
{
#pragma warning disable ELM016
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapIgnoreSource(nameof(EnumSource.PermissionsByValue))]
    public partial EnumDestByName MapEnumsByName(EnumSource source);
#pragma warning restore ELM016

    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    [MapIgnoreSource(nameof(EnumSource.PermissionsByName))]
    [MapIgnoreSource(nameof(EnumSource.ParsedStatus))]
    [MapIgnoreSource(nameof(EnumSource.StatusText))]
    public partial EnumDestByValue MapEnumsByValue(EnumSource source);

    public partial CollectionDest MapCollections(CollectionSource source);
}

// 4. [UseConverter(typeof(...))] & [UseConverter(nameof(_field))]

internal sealed class CustomDate(int year, int month, int day)
{
    public int Year { get; } = year;
    public int Month { get; } = month;
    public int Day { get; } = day;
}

internal sealed class CustomString
{
    public string Value { get; set; } = string.Empty;
}

internal sealed class DateStringConverter : IConverter<CustomDate, CustomString>
{
    public CustomString Convert(CustomDate source)
        => new() { Value = $"{source.Year:D4}-{source.Month:D2}-{source.Day:D2}" };
}

internal sealed record TaggedText(string Value);

internal sealed class PrefixTagConverter(string prefix) : IConverter<string, TaggedText>
{
    public TaggedText Convert(string source) => new($"{prefix}:{source}");
}

[Mapper(StrictMapping = true)]
internal sealed partial class ConverterMapper
{
    [UseConverter(typeof(DateStringConverter))]
    public partial CustomString MapDate(CustomDate source);
}

[Mapper(StrictMapping = true)]
internal sealed partial class InjectedPrefixMapper
{
    private readonly IConverter<string, TaggedText> _prefixConverter;

    public InjectedPrefixMapper(IConverter<string, TaggedText> prefixConverter)
    {
        _prefixConverter = prefixConverter ?? throw new ArgumentNullException(nameof(prefixConverter));
    }

    [UseConverter(nameof(_prefixConverter))]
    public partial TaggedText MapTag(string source);
}

// 5. DomainPrimitives (readonly record struct IDs & primitives)

internal readonly record struct StructOrderId(Guid Value) : IStrongId<StructOrderId, Guid>
{
    public bool IsDefault => Value == Guid.Empty;
    public static string PrimitiveName => "StructOrderId";
    public static StructOrderId Create() => new(Guid.NewGuid());
    public static StructOrderId Empty => new(Guid.Empty);
    public static StructOrderId Create(Guid value) => new(value);

    public static bool TryCreate(Guid value, out StructOrderId result, out PrimitiveError validationError)
    {
        result = new StructOrderId(value);
        validationError = default;
        return true;
    }

    public int CompareTo(StructOrderId other) => Value.CompareTo(other.Value);
}

internal readonly record struct StructSku(string Value) : IDomainPrimitive<StructSku, string>
{
    public bool IsDefault => string.IsNullOrEmpty(Value);
    public static string PrimitiveName => "StructSku";
    public static StructSku Create(string value) => new(value);

    public static bool TryCreate(string value, out StructSku result, out PrimitiveError validationError)
    {
        result = new StructSku(value);
        validationError = default;
        return true;
    }

    public int CompareTo(StructSku other) => string.Compare(Value, other.Value, StringComparison.Ordinal);
}

[Mapper(StrictMapping = true)]
internal sealed partial class DomainPrimitivesMapper
{
    [UseConverter(typeof(StrongIdToValueConverter<StructOrderId, Guid>))]
    public partial Guid ToGuid(StructOrderId source);

    [UseConverter(typeof(ValueToStrongIdConverter<Guid, StructOrderId>))]
    public partial StructOrderId ToOrderId(Guid source);

    [UseConverter(typeof(DomainPrimitiveToValueConverter<StructSku, string>))]
    public partial string ToSkuString(StructSku source);

    [UseConverter(typeof(ValueToDomainPrimitiveConverter<string, StructSku>))]
    public partial StructSku ToSku(string source);
}

// 6. Strict Runtime Oracle Entry Point

internal sealed class Program
{
    private static int _failures;
    private static int _checks;

    private static void Assert(bool condition, string message)
    {
        _checks++;
        if (!condition)
        {
            _failures++;
            Console.Error.WriteLine($"ASSERTION FAILED: {message}");
        }
    }

    private static void AssertEqual<T>(T actual, T expected, string label)
    {
        _checks++;
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
        {
            _failures++;
            Console.Error.WriteLine($"ASSERTION FAILED [{label}]: expected '{expected}', actual '{actual}'.");
        }
    }

    private static async Task<int> Main()
    {
        try
        {
            RunDiAndCoreAssertions(out var vehicleMapper);
            RunPolymorphicAssertions(vehicleMapper);
            RunEnumAndCollectionAssertions();
            RunConverterAssertions();
            RunDomainPrimitivesAssertions();
            await RunResultAssertionsAsync(vehicleMapper);
        }
        catch (Exception ex)
        {
            _failures++;
            Console.Error.WriteLine($"UNHANDLED EXCEPTION: {ex}");
        }

        if (_failures > 0)
        {
            Console.Error.WriteLine($"AOT smoke oracle FAILED with {_failures} failure(s) out of {_checks} check(s).");
            return 1;
        }

        Console.WriteLine($"AOT smoke oracle PASSED all {_checks} strict assertions!");
        return 0;
    }

    private static void RunDiAndCoreAssertions(out VehicleMapper resolvedVehicleMapper)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConverter<string, TaggedText>>(new PrefixTagConverter("AOT"));
        services.AddEricksonLopezMapperAotSmokeTestMappers();

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var orderMapper1 = provider.GetRequiredService<OrderMapper>();
        var orderMapper2 = provider.GetRequiredService<OrderMapper>();
        Assert(ReferenceEquals(orderMapper1, orderMapper2), "OrderMapper must resolve as Singleton in DI.");

        resolvedVehicleMapper = provider.GetRequiredService<VehicleMapper>();
        var enumColMapper = provider.GetRequiredService<EnumAndCollectionMapper>();
        var converterMapper = provider.GetRequiredService<ConverterMapper>();
        var domainPrimitivesMapper = provider.GetRequiredService<DomainPrimitivesMapper>();
        var injectedMapper = provider.GetRequiredService<InjectedPrefixMapper>();

        Assert(enumColMapper is not null, "EnumAndCollectionMapper must resolve from DI.");
        Assert(converterMapper is not null, "ConverterMapper must resolve from DI.");
        Assert(domainPrimitivesMapper is not null, "DomainPrimitivesMapper must resolve from DI.");
        AssertEqual(injectedMapper.MapTag("ok").Value, "AOT:ok", "DI InjectedPrefixMapper");

        using (var scope = provider.CreateScope())
        {
            var scopedOrderMapper = scope.ServiceProvider.GetRequiredService<OrderMapper>();
            Assert(ReferenceEquals(orderMapper1, scopedOrderMapper), "Singleton OrderMapper must match across scopes.");
        }

        var expectedId = Guid.NewGuid();
        var orderInput = new OrderInput
        {
            Id = expectedId,
            CustomerName = "Ada Lovelace",
            Total = 199.95m,
            CouponCode = null,
            Details = new CustomerDetails
            {
                Address = new CustomerAddress
                {
                    City = "London",
                    PostalCode = "SW1A 1AA"
                }
            },
            Owner = new PersonRecord("Ada", "Lovelace")
        };

        var orderDto = orderMapper1.MapOrder(orderInput);
        AssertEqual(orderDto.Id.Value, expectedId, "UserId ValueObject wrapping");
        AssertEqual(orderDto.CustomerName, "Ada Lovelace", "Constructor parameter mapping");
        AssertEqual(orderDto.Total.Amount, 199.95m, "Money ValueObject wrapping");
        AssertEqual(orderDto.CouponCode, "NONE", "MapNullFallback expression");
        AssertEqual(orderDto.SourceTag, "AOT-VERIFIED", "MapValue expression");
        AssertEqual(orderDto.BillingCity, "London", "Dotted path + required/init BillingCity");
        AssertEqual(orderDto.PostalCode, "SW1A 1AA", "Dotted path + required/init PostalCode");
        AssertEqual(orderDto.Owner.FirstName, "Ada", "Nested record FirstName");
        AssertEqual(orderDto.Owner.LastName, "Lovelace", "Nested record LastName");

        var unwrapped = orderMapper1.UnwrapMoney(new Money(42.50m));
        AssertEqual(unwrapped, 42.50m, "Money ValueObject unwrapping");

        var product = orderMapper1.MapProduct(new FactoryProductInput { Sku = "SKU-42", Price = 12.34m });
        AssertEqual(product.Sku, "SKU-42", "MapFactory Sku");
        AssertEqual(product.Price.Amount, 12.34m, "MapFactory Price VO");
    }

    private static void RunPolymorphicAssertions(VehicleMapper mapper)
    {
        VehicleSource baseSrc = new() { Manufacturer = "GenericMotors" };
        VehicleSource carSrc = new CarSource { Manufacturer = "Toyota", Doors = 4 };
        VehicleSource evSrc = new ElectricCarSource { Manufacturer = "Rivian", Doors = 4, BatteryKwh = 135 };

        var baseDto = mapper.MapVehicle(baseSrc);
        var carDto = mapper.MapVehicle(carSrc);
        var evDto = mapper.MapVehicle(evSrc);

        Assert(baseDto.GetType() == typeof(VehicleDto), "Base VehicleSource must map to VehicleDto.");
        AssertEqual(baseDto.Manufacturer, "GenericMotors", "Base VehicleDto.Manufacturer");

        Assert(carDto.GetType() == typeof(CarDto), "CarSource must map polymorphically to CarDto.");
        var typedCar = (CarDto)carDto;
        AssertEqual(typedCar.Manufacturer, "Toyota", "CarDto.Manufacturer");
        AssertEqual(typedCar.Doors, 4, "CarDto.Doors");

        Assert(evDto.GetType() == typeof(ElectricCarDto), "ElectricCarSource must map polymorphically to ElectricCarDto.");
        var typedEv = (ElectricCarDto)evDto;
        AssertEqual(typedEv.Manufacturer, "Rivian", "ElectricCarDto.Manufacturer");
        AssertEqual(typedEv.Doors, 4, "ElectricCarDto.Doors");
        AssertEqual(typedEv.BatteryKwh, 135, "ElectricCarDto.BatteryKwh");
    }

    private static void RunEnumAndCollectionAssertions()
    {
        var mapper = new EnumAndCollectionMapper();
        var enumSource = new EnumSource
        {
            PermissionsByName = SourcePermissions.Read | SourcePermissions.Execute,
            PermissionsByValue = SourcePermissions.Read | SourcePermissions.Write,
            ParsedStatus = "active",
            StatusText = WorkflowStatus.Archived
        };

        var byName = mapper.MapEnumsByName(enumSource);
        AssertEqual(
            byName.PermissionsByName,
            TargetPermissions.Read | TargetPermissions.Execute,
            "Flags enum ByName");
        AssertEqual(byName.ParsedStatus, WorkflowStatus.Active, "StringToEnum IgnoreCase");
        AssertEqual(byName.StatusText, "Archived", "Enum to string");

        var byValue = mapper.MapEnumsByValue(enumSource);
        AssertEqual(
            byValue.PermissionsByValue,
            BitPermissions.Read | BitPermissions.Write,
            "Flags enum ByValue");

        var colSource = new CollectionSource
        {
            IntList = [1, 2, 3],
            IntArray = [10, 20, 30],
            StringSet = ["alpha", "beta"],
            IntDict = new Dictionary<string, int> { ["k1"] = 100, ["k2"] = 200 },
            ImmutableArr = [7, 8],
            FrozenStrings = new[] { "f1", "f2" }.ToFrozenSet(),
            FrozenDict = new Dictionary<string, int> { ["fd"] = 9 }.ToFrozenDictionary(),
            ImmutableSet = ["is1", "is2"],
            ImmutableDict = new Dictionary<string, int> { ["id"] = 11 }.ToImmutableDictionary(),
            JaggedMatrix = [[1, 2], [3, 4]]
        };

        var colDest = mapper.MapCollections(colSource);

        // Deep-clone isolation assertions (ReferenceEquals == false + post-map source mutation)
        Assert(!ReferenceEquals(colSource.IntList, colDest.IntList), "List<T> must be cloned.");
        Assert(!ReferenceEquals(colSource.IntArray, colDest.IntArray), "T[] must be cloned.");
        Assert(!ReferenceEquals(colSource.StringSet, colDest.StringSet), "HashSet<T> must be cloned.");
        Assert(!ReferenceEquals(colSource.IntDict, colDest.IntDict), "Dictionary<K,V> must be cloned.");
        Assert(!ReferenceEquals(colSource.JaggedMatrix, colDest.JaggedMatrix), "Jagged T[][] outer array must be cloned.");
        Assert(!ReferenceEquals(colSource.JaggedMatrix[0], colDest.JaggedMatrix[0]), "Jagged T[][] inner array must be cloned.");

        colSource.IntList.Add(999);
        colSource.IntArray[0] = -1;
        colSource.StringSet.Add("mutated");
        colSource.IntDict["k1"] = -999;
        colSource.JaggedMatrix[0][0] = -777;

        AssertEqual(colDest.IntList.Count, 3, "List<T> mutation isolation count");
        AssertEqual(colDest.IntArray[0], 10, "T[] mutation isolation [0]");
        Assert(!colDest.StringSet.Contains("mutated"), "HashSet<T> mutation isolation");
        AssertEqual(colDest.IntDict["k1"], 100, "Dictionary<K,V> mutation isolation");
        AssertEqual(colDest.JaggedMatrix[0][0], 1, "Jagged T[][] mutation isolation [0][0]");
        AssertEqual(colDest.JaggedMatrix[1][1], 4, "Jagged T[][] value [1][1]");

        AssertEqual(colDest.ImmutableArr.Length, 2, "ImmutableArray<T>.Length");
        AssertEqual(colDest.ImmutableArr[1], 8, "ImmutableArray<T>[1]");
        Assert(colDest.FrozenStrings.Contains("f2"), "FrozenSet<T> contains f2");
        AssertEqual(colDest.FrozenDict["fd"], 9, "FrozenDictionary<K,V>[fd]");
        Assert(colDest.ImmutableSet.Contains("is1"), "ImmutableHashSet<T> contains is1");
        AssertEqual(colDest.ImmutableDict["id"], 11, "ImmutableDictionary<K,V>[id]");
    }

    private static void RunConverterAssertions()
    {
        var converterMapper = new ConverterMapper();
        var customStr = converterMapper.MapDate(new CustomDate(2026, 12, 10));
        AssertEqual(customStr.Value, "2026-12-10", "[UseConverter(typeof(DateStringConverter))]");

        var injectedMapper = new InjectedPrefixMapper(new PrefixTagConverter("DIRECT"));
        var tagged = injectedMapper.MapTag("payload");
        AssertEqual(tagged.Value, "DIRECT:payload", "[UseConverter(nameof(_prefixConverter))]");
    }

    private static void RunDomainPrimitivesAssertions()
    {
        var mapper = new DomainPrimitivesMapper();
        var guid = Guid.NewGuid();

        // Mapper-mediated conversions
        var strongId = mapper.ToOrderId(guid);
        AssertEqual(strongId.Value, guid, "Mapper ValueToStrongIdConverter");
        AssertEqual(mapper.ToGuid(strongId), guid, "Mapper StrongIdToValueConverter");

        var sku = mapper.ToSku("WIDGET-01");
        AssertEqual(sku.Value, "WIDGET-01", "Mapper ValueToDomainPrimitiveConverter");
        AssertEqual(mapper.ToSkuString(sku), "WIDGET-01", "Mapper DomainPrimitiveToValueConverter");

        // Direct DomainPrimitives converter instantiation & invocation under Native AOT
        var toStrongId = new ValueToStrongIdConverter<Guid, StructOrderId>();
        var fromStrongId = new StrongIdToValueConverter<StructOrderId, Guid>();
        var toPrimitive = new ValueToDomainPrimitiveConverter<string, StructSku>();
        var fromPrimitive = new DomainPrimitiveToValueConverter<StructSku, string>();

        AssertEqual(fromStrongId.Convert(toStrongId.Convert(guid)), guid, "Direct StrongId roundtrip");
        AssertEqual(fromPrimitive.Convert(toPrimitive.Convert("SKU-99")), "SKU-99", "Direct DomainPrimitive roundtrip");
    }

    private static async Task RunResultAssertionsAsync(VehicleMapper vehicleMapper)
    {
        var singleSuccess = Result<VehicleSource>.Success(new CarSource { Manufacturer = "Mazda", Doors = 2 });
        var singleMapped = singleSuccess.Map(vehicleMapper.MapVehicle);
        Assert(singleMapped.IsSuccess && singleMapped.Value is CarDto { Doors: 2 }, "Result.Map success");

        var error = Error.Validation("Vehicle.Invalid", "Invalid vehicle.");
        var singleFailure = Result<VehicleSource>.Failure(error).Map(vehicleMapper.MapVehicle);
        Assert(singleFailure.IsFailure && singleFailure.Error == error, "Result.Map failure preservation");

        var listResult = Result<List<CarSource>>.Success([new CarSource { Manufacturer = "Honda", Doors = 4 }]);
        var mappedList = listResult.MapList(vehicleMapper.MapCar);
        Assert(mappedList.IsSuccess && mappedList.Value.Count == 1 && mappedList.Value[0].Manufacturer == "Honda", "Result.MapList<List<T>>");

        IReadOnlyList<CarSource> roItems = [new CarSource { Manufacturer = "Subaru", Doors = 4 }];
        var mappedRoList = Result<IReadOnlyList<CarSource>>.Success(roItems).MapList(vehicleMapper.MapCar);
        Assert(mappedRoList.IsSuccess && mappedRoList.Value.Count == 1 && mappedRoList.Value[0].Manufacturer == "Subaru", "Result.MapList<IReadOnlyList<T>>");

        CarSource[] arrayItems = [new CarSource { Manufacturer = "Volvo", Doors = 4 }];
        var mappedArray = Result<CarSource[]>.Success(arrayItems).MapList(vehicleMapper.MapCar);
        Assert(mappedArray.IsSuccess && mappedArray.Value.Count == 1 && mappedArray.Value[0].Manufacturer == "Volvo", "Result.MapList<T[]>");

        var mappedTask = await Task.FromResult(listResult).MapListAsync(vehicleMapper.MapCar);
        Assert(mappedTask.IsSuccess && mappedTask.Value.Count == 1 && mappedTask.Value[0].Manufacturer == "Honda", "Result.MapListAsync(Task)");

        var mappedValueTask = await ValueTask.FromResult(Result<CarSource[]>.Success(arrayItems)).MapListAsync(vehicleMapper.MapCar);
        Assert(mappedValueTask.IsSuccess && mappedValueTask.Value.Count == 1 && mappedValueTask.Value[0].Manufacturer == "Volvo", "Result.MapListAsync(ValueTask)");

        var failedTask = await Task.FromResult(Result<List<CarSource>>.Failure(error)).MapListAsync(vehicleMapper.MapCar);
        Assert(failedTask.IsFailure && failedTask.Error == error, "Result.MapListAsync failure preservation");
    }
}
