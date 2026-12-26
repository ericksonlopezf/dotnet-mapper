# Migration Guide (`v2.0.0` to `v3.0.0` & AutoMapper / Mapster)

This guide covers upgrading existing `EricksonLopez.Mapper` `v2.0.0` applications to **`v3.0.0`** and migrating from **AutoMapper** or **Mapster**.

---

## 1. Upgrading from `v2.0.0` to `v3.0.0`

NuGet baseline prior to `v3.0.0` was **`2.0.0`**. `v3.0.0` consolidates all source-, binary-, and behavioral-breaking improvements across the ecosystem:

### 1.0 Pure `.NET 10 LTS` (`net10.0`) Runtime Floor
- **Breaking Change:** All runtime and metapackage distributions (`EricksonLopez.Mapper`, `EricksonLopez.Mapper.Abstractions`, `EricksonLopez.Mapper.DomainPrimitives`, `EricksonLopez.Mapper.Mapster`, and `EricksonLopez.Mapper.Result`) target pure `net10.0` (`LangVersion 14.0`) with zero legacy `netstandard2.0`, `net8.0`, or `net9.0` assets. `netstandard2.0` is preserved exclusively on `EricksonLopez.Mapper.Analyzers` and `EricksonLopez.Mapper.Generator` for Roslyn compiler host compatibility.
- **Action:** Target `net10.0` (or later) in consuming projects; projects remaining on `.NET 8` / `.NET 9` should stay on `EricksonLopez.Mapper 2.x`.

### 1.1 `GenerateMapperRegistration` Multi-Assembly DI (`DI-001`)
- **Breaking Change:** The default generated DI registration method changed from `AddGeneratedMappers()` to assembly-scoped `Add{SanitizedAssemblyName}Mappers()` on `{SanitizedAssemblyName}MapperServiceCollectionExtensions`, registering mappers with `TryAddSingleton` / `TryAddScoped` / `TryAddTransient` (configured via `MapperServiceLifetime`).
- **Action:** Call `builder.Services.AddMyAppMappers();` or set `[assembly: GenerateMapperRegistration(MethodName = "AddGeneratedMappers")]` to keep the legacy method name.

### 1.2 `EricksonLopez.Mapper.Abstractions` NRT & Variance (`ABS-001`, `ABS-002`)
- **Breaking Change:** `UseConverterAttribute.ConverterType` changed from `Type` (`= null!`) to `Type?` (to honestly reflect `UseConverterAttribute(string)`). All attribute constructors validate non-null / non-whitespace arguments (`ArgumentNullException` / `ArgumentException`). `MapperIgnoreAttribute` now sets `Inherited = true` and targets `Property | Field | Parameter`.
- **Action:** Add null checks before dereferencing `UseConverterAttribute.ConverterType`. Contravariant/covariant `IConverter<in TSource, out TDestination>` implementations now assign polymorphically.

### 1.3 `MapsterConverter` Requires Explicit `TypeAdapterConfig` (`MAPS-001`)
- **Breaking Change:** Removed parameterless `MapsterConverter()` constructor (`TypeAdapterConfig.GlobalSettings` fallback) to eliminate cross-tenant configuration contamination; package marked `IsAotCompatible=false` / `IsTrimmable=false` with `[RequiresUnreferencedCode]` / `[RequiresDynamicCode]`.
- **Action:** Pass an isolated `TypeAdapterConfig`: `new MapsterConverter<TSource, TDestination>(config)`.

### 1.4 `EricksonLopez.Mapper.DomainPrimitives` Struct Constraint (`v4.0.0` Ecosystem Alignment)
- **Breaking Change:** Aligned with `EricksonLopez.DomainPrimitives.Abstractions` `4.0.0`: `DomainPrimitiveToValueConverter<TPrimitive, TValue>`, `ValueToDomainPrimitiveConverter<TValue, TPrimitive>`, `StrongIdToValueConverter<TStrongId, TValue>`, and `ValueToStrongIdConverter<TValue, TStrongId>` constrain `TPrimitive : struct, ...` and `TStrongId : struct, ...`.
- **Action:** Declare custom `IDomainPrimitive<TSelf, TValue>` and `IStrongId<TSelf, TValue>` types as `readonly record struct` (or `struct`).

### 1.5 `EricksonLopez.Mapper.Result` Dependency Floor (`v4.0.0` Ecosystem Alignment)
- **Breaking Change:** Minimum dependency updated to `EricksonLopez.Result` `4.0.0`. Added type-inferable `MapList` / `MapListAsync` overloads for concrete and interface collections.

### 1.6 Engine & Safety Semantics (`BC-009`–`BC-016`, `SEC-002`)
- **Narrowing Numerics (`BC-009`):** Narrowing numeric conversions emit `checked(...)` and throw `OverflowException` on out-of-range inputs (`ELM015`).
- **`decimal` to `float`/`double` (`BC-010`):** Emits `ELM025` warning.
- **`DateTime -> DateTimeOffset` (`BC-011`):** `DateTimeKind.Unspecified` normalizes deterministically to UTC (`TimeSpan.Zero`); `DateTimeOffset -> DateTime` emits `ELM030` and normalizes via `.UtcDateTime`.
- **`EnumMappingStrategy.ByValue` (`BC-012`):** Validates `Enum.IsDefined<TTarget>` and throws `InvalidOperationException` on undefined underlying integers unless a fallback is configured.
- **Non-Nullable Collections (`BC-013`):** Non-nullable destination `List<T>`, `HashSet<T>`, and `FrozenSet<T>` initialize to empty collections on `null` sources.
- **Interface Mappers (`BC-014`):** `[Mapper] public partial interface IMyMapper` generates `MyMapperImpl : IMyMapper`.
- **Attribute AST Validation (`SEC-002`):** `[MapValue]`, `[MapNullFallback]`, `[MapFactory]`, and `[UseConverter(string)]` enforce strict single-expression / valid-identifier validation (`ELM026`).

---

## 2. Migrating from AutoMapper

### Step 1: Remove AutoMapper Dependencies

```bash
dotnet remove package AutoMapper
dotnet remove package AutoMapper.Extensions.Microsoft.DependencyInjection
```

Delete all profile classes inheriting from `Profile`.

### Step 2: Add EricksonLopez.Mapper

```bash
dotnet add package EricksonLopez.Mapper
```

### Step 3: Convert Mapping Profiles to `[Mapper]` Partial Classes

**Before (AutoMapper Profile):**

```csharp
public class OrderProfile : Profile
{
    public OrderProfile()
    {
        CreateMap<Order, OrderDto>()
            .ForMember(dest => dest.CustomerName, opt => opt.MapFrom(src => src.Customer.Name))
            .ForMember(dest => dest.InternalSecret, opt => opt.Ignore());
    }
}
```

**After (EricksonLopez.Mapper):**

```csharp
using EricksonLopez.Mapper;

[Mapper]
public partial class OrderMapper
{
    [MapProperty("Customer.Name", nameof(OrderDto.CustomerName))]
    [MapIgnore(nameof(OrderDto.InternalSecret))]
    public partial OrderDto Map(Order source);
}
```

### Step 4: Convert Call Sites & DI Registration

```csharp
// Direct call site
public class OrderService(OrderMapper mapper)
{
    public OrderDto GetOrder(Order order) => mapper.Map(order);
}
```

```csharp
// AssemblyInfo.cs
[assembly: GenerateMapperRegistration]
```

```csharp
// Program.cs DI registration
builder.Services.AddMyAppMappers();
```

---

## 3. Migrating from Mapster

```bash
dotnet remove package Mapster
dotnet remove package Mapster.DependencyInjection
dotnet add package EricksonLopez.Mapper
```

Replace dynamic `order.Adapt<OrderDto>()` calls with compile-time static/partial mappers:

```csharp
var dto = OrderMapper.Map(order);

[Mapper]
public static partial class OrderMapper
{
    public static partial OrderDto Map(Order source);
}
```

---

## 4. Architectural Comparison

| Capability | AutoMapper | Mapster | EricksonLopez.Mapper |
|---|---|---|---|
| **Compilation Errors for Missing Mappings** | ❌ Runtime assert | ❌ None | ✅ Compile-time `ELM001` |
| **Native AOT Trimming Safety** | ❌ Trimming issues | ⚠️ Partial | ✅ 100% Zero-warning AOT |
| **Execution Performance** | Reflection-based | Dynamic IL | **Static pure C# (hand-written parity)** |
| **Heap Allocations** | Allocates closures | Modest allocations | **0 B framework overhead** |
| **Implicit Flattening** | ✅ Automatic | ✅ Configurable | ❌ Explicit (`ADR-D03`) |
| **In-Place Mutation (`Map(src, dest)`)** | ✅ Supported | ✅ Supported | ❌ Immutable return (`ADR-D05`) |
| **`IQueryable.ProjectTo<T>()`** | ✅ Supported | ✅ Supported | ❌ Materialize first (`ADR-D11`) |
