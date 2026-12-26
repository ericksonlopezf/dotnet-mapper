// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using AutoMapper;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using EricksonLopez.Mapper;
using Mapster;

namespace Benchmarks;

// Value Object / Strongly Typed ID types
[ValueObject]
public readonly record struct UserId(Guid Value);
[ValueObject]
public readonly record struct Money(decimal Amount);
[ValueObject]
public readonly record struct Email(string Value);

// Polymorphic types
public abstract class Animal
{
    public string Name { get; set; } = "";
}
public class Dog : Animal
{
    public string Breed { get; set; } = "";
}
public class Cat : Animal
{
    public bool IsIndoor { get; set; }
}
public class Fish : Animal
{
    public string Species { get; set; } = "";
}

public class AnimalDto
{
    public string Name { get; set; } = "";
}
public class DogDto : AnimalDto
{
    public string Breed { get; set; } = "";
}
public class CatDto : AnimalDto
{
    public bool IsIndoor { get; set; }
}
public class FishDto : AnimalDto
{
    public string Species { get; set; } = "";
}

// Simple POCO
public class SimplePocoSource
{
    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
}
public class SimplePocoTarget
{
    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
}

// Record Type
public record RecordSource(string Name, int Age);
public record RecordTarget(string Name, int Age);

// Collection
public class CollectionSource
{
    public List<string> Items { get; set; } = new();
}
public class CollectionTarget
{
    public List<string> Items { get; set; } = new();
}

// Deep Nested
public class Nested5
{
    public string Val { get; set; } = string.Empty;
}
public class Nested4
{
    public Nested5 Level5 { get; set; } = null!;
}
public class Nested3
{
    public Nested4 Level4 { get; set; } = null!;
}
public class Nested2
{
    public Nested3 Level3 { get; set; } = null!;
}
public class Nested1
{
    public Nested2 Level2 { get; set; } = null!;
}

public class Dto5
{
    public string Val { get; set; } = string.Empty;
}
public class Dto4
{
    public Dto5 Level5 { get; set; } = null!;
}
public class Dto3
{
    public Dto4 Level4 { get; set; } = null!;
}
public class Dto2
{
    public Dto3 Level3 { get; set; } = null!;
}
public class Dto1
{
    public Dto2 Level2 { get; set; } = null!;
}

public class SourceModel
{
    public Guid Id { get; set; }
    public Nested1 Nested { get; set; } = null!;
    public List<string> LargeCollection { get; set; } = new();
}

public class TargetModel
{
    public UserId Id { get; set; } = default;
    public Dto1 Nested { get; set; } = null!;
    public List<string> LargeCollection { get; set; } = new();
}

// Value Object source/dest
public class OrderSource
{
    public Guid Id { get; set; }
    public decimal Amount { get; set; }
    public string Email { get; set; } = "";
}

public class OrderDto
{
    public UserId Id { get; set; } = default;
    public Money Amount { get; set; } = default;
    public Email Email { get; set; } = default;
}

// Enum -> string (Zero-Alloc switch)
public enum OrderStatus
{
    /// <summary>Order is pending.</summary>
    Pending,
    /// <summary>Order is confirmed.</summary>
    Confirmed,
    /// <summary>Order has shipped.</summary>
    Shipped,
    /// <summary>Order has been delivered.</summary>
    Delivered,
    /// <summary>Order was cancelled.</summary>
    Cancelled
}

public readonly record struct EnumSource(OrderStatus Status);

public readonly record struct EnumTarget(string Status);

// Mapper definitions
[EricksonLopez.Mapper.Mapper(StrictMapping = false)]
public partial class BenchmarkMapper
{
    /// <summary>Maps a <see cref="SourceModel"/> to a <see cref="TargetModel"/>.</summary>
    public partial TargetModel ToTarget(SourceModel source);
    /// <summary>Maps a <see cref="Nested1"/> to a <see cref="Dto1"/>.</summary>
    public partial Dto1 Map(Nested1 source);
    /// <summary>Maps a <see cref="Nested2"/> to a <see cref="Dto2"/>.</summary>
    public partial Dto2 Map(Nested2 source);
    /// <summary>Maps a <see cref="Nested3"/> to a <see cref="Dto3"/>.</summary>
    public partial Dto3 Map(Nested3 source);
    /// <summary>Maps a <see cref="Nested4"/> to a <see cref="Dto4"/>.</summary>
    public partial Dto4 Map(Nested4 source);
    /// <summary>Maps a <see cref="Nested5"/> to a <see cref="Dto5"/>.</summary>
    public partial Dto5 Map(Nested5 source);

    /// <summary>Maps a <see cref="SimplePocoSource"/> to a <see cref="SimplePocoTarget"/>.</summary>
    public partial SimplePocoTarget Map(SimplePocoSource source);
    /// <summary>Maps a <see cref="RecordSource"/> to a <see cref="RecordTarget"/>.</summary>
    public partial RecordTarget Map(RecordSource source);
    /// <summary>Maps a <see cref="CollectionSource"/> to a <see cref="CollectionTarget"/>.</summary>
    public partial CollectionTarget Map(CollectionSource source);
    /// <summary>Maps an <see cref="EnumSource"/> to an <see cref="EnumTarget"/> using zero-alloc nameof switch.</summary>
    public partial EnumTarget MapEnum(EnumSource source);

    // Value Objects / Strongly Typed IDs
    /// <summary>Maps an <see cref="OrderSource"/> to an <see cref="OrderDto"/>, wrapping primitive fields in value objects.</summary>
    public partial OrderDto MapOrder(OrderSource source);

    // Polymorphism
    /// <summary>Maps an <see cref="Animal"/> to the correct <see cref="AnimalDto"/> subtype based on the runtime type.</summary>
    [MapDerivedType(typeof(Dog), typeof(DogDto))]
    [MapDerivedType(typeof(Cat), typeof(CatDto))]
    [MapDerivedType(typeof(Fish), typeof(FishDto))]
    public partial AnimalDto MapAnimal(Animal source);
    /// <summary>Maps a <see cref="Dog"/> to a <see cref="DogDto"/>.</summary>
    public partial DogDto Map(Dog source);
    /// <summary>Maps a <see cref="Cat"/> to a <see cref="CatDto"/>.</summary>
    public partial CatDto Map(Cat source);
    /// <summary>Maps a <see cref="Fish"/> to a <see cref="FishDto"/>.</summary>
    public partial FishDto Map(Fish source);
}

[Riok.Mapperly.Abstractions.Mapper(UseDeepCloning = true)]
public partial class MapperlyBenchmarkMapper
{
    /// <summary>Maps a <see cref="SourceModel"/> to a <see cref="TargetModel"/>.</summary>
    public partial TargetModel ToTarget(SourceModel source);
    /// <summary>Maps a <see cref="SimplePocoSource"/> to a <see cref="SimplePocoTarget"/>.</summary>
    public partial SimplePocoTarget Map(SimplePocoSource source);
    /// <summary>Maps a <see cref="RecordSource"/> to a <see cref="RecordTarget"/>.</summary>
    public partial RecordTarget Map(RecordSource source);
    /// <summary>Maps a <see cref="CollectionSource"/> to a <see cref="CollectionTarget"/>.</summary>
    public partial CollectionTarget Map(CollectionSource source);
    /// <summary>Maps an <see cref="EnumSource"/> to an <see cref="EnumTarget"/>.</summary>
    public partial EnumTarget MapEnum(EnumSource source);

    /// <summary>Maps an <see cref="OrderSource"/> to an <see cref="OrderDto"/>.</summary>
    public partial OrderDto MapOrder(OrderSource source);

    /// <summary>Converts a <see cref="Guid"/> to a <see cref="UserId"/> value object.</summary>
    public UserId MapUserId(Guid id) => new UserId(id);
    /// <summary>Converts a <see cref="decimal"/> to a <see cref="Money"/> value object.</summary>
    public Money MapMoney(decimal amount) => new Money(amount);
    /// <summary>Converts a <see cref="string"/> to an <see cref="Email"/> value object.</summary>
    public Email MapEmail(string email) => new Email(email);
    /// <summary>Extracts the underlying <see cref="Guid"/> from a <see cref="UserId"/> value object.</summary>
    public Guid MapGuid(UserId id) => id.Value;
    /// <summary>Extracts the underlying <see cref="decimal"/> amount from a <see cref="Money"/> value object.</summary>
    public decimal MapDecimal(Money money) => money.Amount;
    /// <summary>Extracts the underlying <see cref="string"/> from an <see cref="Email"/> value object.</summary>
    public string MapString(Email email) => email.Value;

    /// <summary>Maps an <see cref="Animal"/> to the correct <see cref="AnimalDto"/> subtype based on the runtime type.</summary>
    [Riok.Mapperly.Abstractions.MapDerivedType(typeof(Dog), typeof(DogDto))]
    [Riok.Mapperly.Abstractions.MapDerivedType(typeof(Cat), typeof(CatDto))]
    [Riok.Mapperly.Abstractions.MapDerivedType(typeof(Fish), typeof(FishDto))]
    public partial AnimalDto MapAnimal(Animal source);
}

// Benchmark classes

[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class MappingBenchmarks
{
    private SourceModel _source = null!;
    private SimplePocoSource _poco = null!;
    private RecordSource _record = null!;
    private CollectionSource _collection = null!;

    private BenchmarkMapper _mapper = null!;
    private AutoMapper.IMapper _autoMapper = null!;
    private MapperlyBenchmarkMapper _mapperly = null!;
    private Func<SourceModel, TargetModel> _mapsterComplex = null!;
    private Func<SimplePocoSource, SimplePocoTarget> _mapsterPoco = null!;
    private Func<RecordSource, RecordTarget> _mapsterRecord = null!;
    private Func<CollectionSource, CollectionTarget> _mapsterCollection = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = new SourceModel
        {
            Id = Guid.NewGuid(),
            Nested = new Nested1 { Level2 = new Nested2 { Level3 = new Nested3 { Level4 = new Nested4 { Level5 = new Nested5 { Val = "Deep" } } } } },
            LargeCollection = Enumerable.Range(0, 1000).Select(i => "Item" + i.ToString()).ToList()
        };
        _poco = new SimplePocoSource { Name = "John", Age = 30 };
        _record = new RecordSource("Jane", 25);
        _collection = new CollectionSource { Items = Enumerable.Range(0, 1000).Select(i => "Item" + i.ToString()).ToList() };

        _mapper = new BenchmarkMapper();
        _mapperly = new MapperlyBenchmarkMapper();

        var config = new AutoMapper.MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Guid, UserId>().ConstructUsing(g => new UserId(g));
            cfg.CreateMap<Nested5, Dto5>();
            cfg.CreateMap<Nested4, Dto4>();
            cfg.CreateMap<Nested3, Dto3>();
            cfg.CreateMap<Nested2, Dto2>();
            cfg.CreateMap<Nested1, Dto1>();
            cfg.CreateMap<SourceModel, TargetModel>();

            cfg.CreateMap<SimplePocoSource, SimplePocoTarget>();
            cfg.CreateMap<RecordSource, RecordTarget>();
            cfg.CreateMap<CollectionSource, CollectionTarget>();
        }, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        _autoMapper = config.CreateMapper();

        var mapsterConfig = new TypeAdapterConfig();
        mapsterConfig.NewConfig<Guid, UserId>().MapWith(g => new UserId(g));
        mapsterConfig.NewConfig<Nested5, Dto5>();
        mapsterConfig.NewConfig<Nested4, Dto4>();
        mapsterConfig.NewConfig<Nested3, Dto3>();
        mapsterConfig.NewConfig<Nested2, Dto2>();
        mapsterConfig.NewConfig<Nested1, Dto1>();
        mapsterConfig.NewConfig<SourceModel, TargetModel>();
        mapsterConfig.NewConfig<SimplePocoSource, SimplePocoTarget>();
        mapsterConfig.NewConfig<RecordSource, RecordTarget>();
        mapsterConfig.NewConfig<CollectionSource, CollectionTarget>();
        mapsterConfig.Compile();

        _mapsterComplex = mapsterConfig.GetMapFunction<SourceModel, TargetModel>();
        _mapsterPoco = mapsterConfig.GetMapFunction<SimplePocoSource, SimplePocoTarget>();
        _mapsterRecord = mapsterConfig.GetMapFunction<RecordSource, RecordTarget>();
        _mapsterCollection = mapsterConfig.GetMapFunction<CollectionSource, CollectionTarget>();
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Complex")]
    public TargetModel Manual_Complex()
    {
        var target = new TargetModel
        {
            Id = new UserId(_source.Id),
            Nested = new Dto1
            {
                Level2 = new Dto2
                {
                    Level3 = new Dto3
                    {
                        Level4 = new Dto4
                        {
                            Level5 = new Dto5
                            {
                                Val = _source.Nested.Level2.Level3.Level4.Level5.Val
                            }
                        }
                    }
                }
            }
        };

        if (_source.LargeCollection != null)
        {
            target.LargeCollection = new List<string>(_source.LargeCollection.Count);
            foreach (var item in _source.LargeCollection)
            {
                target.LargeCollection.Add(item);
            }
        }

        return target;
    }

    [Benchmark]
    [BenchmarkCategory("Complex")]
    public TargetModel Generator_Complex() => _mapper.ToTarget(_source);

    [Benchmark]
    [BenchmarkCategory("Complex")]
    public TargetModel Mapperly_Complex() => _mapperly.ToTarget(_source);

    [Benchmark]
    [BenchmarkCategory("Complex")]
    public TargetModel Mapster_Complex() => _mapsterComplex(_source);

    [Benchmark]
    [BenchmarkCategory("Complex")]
    public TargetModel AutoMapper_Complex() => _autoMapper.Map<TargetModel>(_source);

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Poco")]
    public SimplePocoTarget Manual_Poco() => new SimplePocoTarget { Name = _poco.Name, Age = _poco.Age };

    [Benchmark]
    [BenchmarkCategory("Poco")]
    public SimplePocoTarget Generator_Poco() => _mapper.Map(_poco);

    [Benchmark]
    [BenchmarkCategory("Poco")]
    public SimplePocoTarget Mapperly_Poco() => _mapperly.Map(_poco);

    [Benchmark]
    [BenchmarkCategory("Poco")]
    public SimplePocoTarget Mapster_Poco() => _mapsterPoco(_poco);

    [Benchmark]
    [BenchmarkCategory("Poco")]
    public SimplePocoTarget AutoMapper_Poco() => _autoMapper.Map<SimplePocoTarget>(_poco);

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Record")]
    public RecordTarget Manual_Record() => new RecordTarget(_record.Name, _record.Age);

    [Benchmark]
    [BenchmarkCategory("Record")]
    public RecordTarget Generator_Record() => _mapper.Map(_record);

    [Benchmark]
    [BenchmarkCategory("Record")]
    public RecordTarget Mapperly_Record() => _mapperly.Map(_record);

    [Benchmark]
    [BenchmarkCategory("Record")]
    public RecordTarget Mapster_Record() => _mapsterRecord(_record);

    [Benchmark]
    [BenchmarkCategory("Record")]
    public RecordTarget AutoMapper_Record() => _autoMapper.Map<RecordTarget>(_record);

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Collection")]
    public CollectionTarget Manual_Collection()
    {
        var items = new List<string>(_collection.Items.Count);
        foreach (var item in _collection.Items)
        {
            items.Add(item);
        }

        return new CollectionTarget { Items = items };
    }

    [Benchmark]
    [BenchmarkCategory("Collection")]
    public CollectionTarget Generator_Collection() => _mapper.Map(_collection);

    [Benchmark]
    [BenchmarkCategory("Collection")]
    public CollectionTarget Mapperly_Collection() => _mapperly.Map(_collection);

    [Benchmark]
    [BenchmarkCategory("Collection")]
    public CollectionTarget Mapster_Collection() => _mapsterCollection(_collection);

    [Benchmark]
    [BenchmarkCategory("Collection")]
    public CollectionTarget AutoMapper_Collection() => _autoMapper.Map<CollectionTarget>(_collection);
}

[MemoryDiagnoser]
public class ValueObjectBenchmarks
{
    private OrderSource _order = null!;
    private BenchmarkMapper _mapper = null!;
    private MapperlyBenchmarkMapper _mapperly = null!;
    private Func<OrderSource, OrderDto> _mapsterOrder = null!;
    private AutoMapper.IMapper _autoMapper = null!;

    [GlobalSetup]
    public void Setup()
    {
        _order = new OrderSource
        {
            Id = Guid.NewGuid(),
            Amount = 99.99m,
            Email = "user@example.com"
        };
        _mapper = new BenchmarkMapper();
        _mapperly = new MapperlyBenchmarkMapper();

        var mapsterConfig = new TypeAdapterConfig();
        mapsterConfig.NewConfig<Guid, UserId>().MapWith(g => new UserId(g));
        mapsterConfig.NewConfig<decimal, Money>().MapWith(g => new Money(g));
        mapsterConfig.NewConfig<string, Email>().MapWith(g => new Email(g));
        mapsterConfig.NewConfig<OrderSource, OrderDto>();
        mapsterConfig.Compile();
        _mapsterOrder = mapsterConfig.GetMapFunction<OrderSource, OrderDto>();

        var amConfig = new AutoMapper.MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Guid, UserId>().ConstructUsing(g => new UserId(g));
            cfg.CreateMap<decimal, Money>().ConstructUsing(m => new Money(m));
            cfg.CreateMap<string, Email>().ConstructUsing(e => new Email(e));
            cfg.CreateMap<OrderSource, OrderDto>();
        }, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        _autoMapper = amConfig.CreateMapper();
    }

    [Benchmark(Baseline = true)]
    public OrderDto Manual_ValueObjects() => new OrderDto
    {
        Id = new UserId(_order.Id),
        Amount = new Money(_order.Amount),
        Email = new Email(_order.Email)
    };

    [Benchmark]
    public OrderDto Generator_ValueObjects() => _mapper.MapOrder(_order);

    [Benchmark]
    public OrderDto Mapperly_ValueObjects() => _mapperly.MapOrder(_order);

    [Benchmark]
    public OrderDto Mapster_ValueObjects() => _mapsterOrder(_order);

    [Benchmark]
    public OrderDto AutoMapper_ValueObjects() => _autoMapper.Map<OrderDto>(_order);
}

[MemoryDiagnoser]
public class PolymorphicBenchmarks
{
    private Animal[] _animals = null!;
    private BenchmarkMapper _mapper = null!;
    private MapperlyBenchmarkMapper _mapperly = null!;
    private Func<Animal, AnimalDto> _mapsterAnimal = null!;
    private AutoMapper.IMapper _autoMapper = null!;

    [GlobalSetup]
    public void Setup()
    {
        _animals = new Animal[]
        {
            new Dog  { Name = "Rex",  Breed = "Labrador" },
            new Cat  { Name = "Luna", IsIndoor = true },
            new Fish { Name = "Nemo", Species = "Clownfish" },
            new Dog  { Name = "Max",  Breed = "Beagle" }
        };
        _mapper = new BenchmarkMapper();
        _mapperly = new MapperlyBenchmarkMapper();

        var mapsterConfig = new TypeAdapterConfig();
        mapsterConfig.NewConfig<Animal, AnimalDto>()
            .Include<Dog, DogDto>()
            .Include<Cat, CatDto>()
            .Include<Fish, FishDto>();
        mapsterConfig.NewConfig<Dog, DogDto>();
        mapsterConfig.NewConfig<Cat, CatDto>();
        mapsterConfig.NewConfig<Fish, FishDto>();
        mapsterConfig.Compile();
        _mapsterAnimal = mapsterConfig.GetMapFunction<Animal, AnimalDto>();

        var amConfig = new AutoMapper.MapperConfiguration(cfg =>
        {
            cfg.CreateMap<Animal, AnimalDto>()
                .Include<Dog, DogDto>()
                .Include<Cat, CatDto>()
                .Include<Fish, FishDto>();
            cfg.CreateMap<Dog, DogDto>();
            cfg.CreateMap<Cat, CatDto>();
            cfg.CreateMap<Fish, FishDto>();
        }, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance);
        _autoMapper = amConfig.CreateMapper();
    }

    [Benchmark(Baseline = true)]
    public AnimalDto[] Manual_Polymorphic()
    {
        var result = new AnimalDto[_animals.Length];
        for (int i = 0; i < _animals.Length; i++)
        {
            result[i] = _animals[i] switch
            {
                Dog d => new DogDto { Name = d.Name, Breed = d.Breed },
                Cat c => new CatDto { Name = c.Name, IsIndoor = c.IsIndoor },
                Fish f => new FishDto { Name = f.Name, Species = f.Species },
                _ => throw new InvalidOperationException()
            };
        }
        return result;
    }

    [Benchmark]
    public AnimalDto[] Generator_Polymorphic()
    {
        var result = new AnimalDto[_animals.Length];
        for (int i = 0; i < _animals.Length; i++)
            result[i] = _mapper.MapAnimal(_animals[i]);
        return result;
    }

    [Benchmark]
    public AnimalDto[] Mapperly_Polymorphic()
    {
        var result = new AnimalDto[_animals.Length];
        for (int i = 0; i < _animals.Length; i++)
            result[i] = _mapperly.MapAnimal(_animals[i]);
        return result;
    }

    [Benchmark]
    public AnimalDto[] Mapster_Polymorphic()
    {
        var result = new AnimalDto[_animals.Length];
        for (int i = 0; i < _animals.Length; i++)
            result[i] = _mapsterAnimal(_animals[i]);
        return result;
    }

    [Benchmark]
    public AnimalDto[] AutoMapper_Polymorphic()
    {
        var result = new AnimalDto[_animals.Length];
        for (int i = 0; i < _animals.Length; i++)
            result[i] = _autoMapper.Map<AnimalDto>(_animals[i]);
        return result;
    }
}

[MemoryDiagnoser]
public class EnumToStringBenchmarks
{
    private EnumSource _source;
    private BenchmarkMapper _mapper = null!;
    private MapperlyBenchmarkMapper _mapperly = null!;

    [GlobalSetup]
    public void Setup()
    {
        _source = new EnumSource(OrderStatus.Shipped);
        _mapper = new BenchmarkMapper();
        _mapperly = new MapperlyBenchmarkMapper();
    }

    [Benchmark(Baseline = true)]
    public EnumTarget Manual_ZeroAlloc_EnumToString()
    {
        var status = _source.Status switch
        {
            OrderStatus.Pending => nameof(OrderStatus.Pending),
            OrderStatus.Confirmed => nameof(OrderStatus.Confirmed),
            OrderStatus.Shipped => nameof(OrderStatus.Shipped),
            OrderStatus.Delivered => nameof(OrderStatus.Delivered),
            OrderStatus.Cancelled => nameof(OrderStatus.Cancelled),
            _ => _source.Status.ToString()
        };
        return new EnumTarget(status);
    }

    [Benchmark]
    public EnumTarget Generator_ZeroAlloc_EnumToString() => _mapper.MapEnum(_source);

    [Benchmark]
    public EnumTarget Mapperly_EnumToString() => _mapperly.MapEnum(_source);
}

public class Program
{
    public static void Main(string[] args)
    {
        BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
    }
}



