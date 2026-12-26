# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [3.0.0] - 2026-12-26
### Breaking Changes

- **BC-009: Narrowing Numeric Conversions Emit `checked(...)` Casts and Throw `OverflowException` at Runtime (`ISSUE-CORRUPT-01`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/ConversionStrategyFactory.cs:750-765`)
  - **Previous State**: Narrowing numeric mappings (`long` to `int`, `int` to `short`, `int` to `byte`, `double` to `int`, `ulong` to `long`) emitted unchecked C# casts `({targetType})({source})`, silently truncating high-order bits and wrapping numbers on overflow.
  - **Current State**: All narrowing numeric conversions emit `checked(({targetType})({source}))` in addition to compile-time warning `ELM015`, throwing `System.OverflowException` at runtime when a source value exceeds the target numeric type's bounds.
  - **Impact**: Runtime behavioral breaking change. Mappers converting out-of-range numeric values across narrowing integer or floating-point types now throw `OverflowException` instead of silently corrupting values.
  - **Migration**: Widen the destination property type, validate bounds prior to mapping, or register a custom clamping `IConverter<TSource, TDestination>`.
    ```csharp
    using System;
    using EricksonLopez.Mapper;

    // Before: Narrowing casts overflowed silently with data corruption
    long sourceValue = long.MaxValue;
    int truncated = (int)sourceValue; // Silently wrapped to -1

    // After: Narrowing conversions emit checked casts throwing OverflowException
    try
    {
        var dto = mapper.Map(source);
    }
    catch (OverflowException)
    {
        // Handle out-of-range numeric value explicitly
    }
    ```

- **BC-010: `ELM025` Compiler Warning Added for `decimal` to Binary Floating-Point (`double` / `float`) Mappings (`ISSUE-CORRUPT-03`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/DiagnosticDescriptors.cs:142-148`, `src/EricksonLopez.Mapper.Generator/ConversionStrategyFactory.cs:745-755`)
  - **Previous State**: Mapping 128-bit base-10 `decimal` properties to IEEE 754 binary floating-point (`double` or `float`) emitted `(double)source` silently without any compile-time diagnostic.
  - **Current State**: Emits compiler diagnostic `ELM025` (`DecimalToFloatingPointPrecisionLoss`, `Warning` severity, enabled by default).
  - **Impact**: Compile-time breaking change in projects configured with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
  - **Migration**: Change the destination property type to `decimal` to preserve exact base-10 financial representation, or implement a custom `IConverter<decimal, double>`.
    ```csharp
    // Before: Base-10 decimal to floating-point mapped silently without warning
    public sealed class LegacyOrderDto
    {
        public double Amount { get; set; } // Mapped from decimal Amount
    }

    // After: Retain decimal for exact financial precision
    public sealed class OrderDto
    {
        public decimal Amount { get; set; } // Preserves exact base-10 precision
    }
    ```

- **BC-011: Built-in `DateTime` to `DateTimeOffset` Mapping Normalizes `DateTimeKind.Unspecified` to UTC (`TimeSpan.Zero`) (`ISSUE-CORRUPT-04`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/ConversionStrategyFactory.cs:1056-1065`)
  - **Previous State**: Emitted `new DateTimeOffset(source)`, which treated `DateTimeKind.Unspecified` as the host machine's ambient local timezone (`TimeZoneInfo.Local`), causing timezone drift across servers.
  - **Current State**: Emits `source.Kind == DateTimeKind.Unspecified ? new DateTimeOffset(source, TimeSpan.Zero) : ...`, deterministically normalizing `Unspecified` values to UTC (`+00:00`) while preserving `DateTimeKind.Utc` and converting `DateTimeKind.Local` via `.ToUniversalTime()`.
  - **Impact**: Runtime behavioral breaking change for callers passing `DateTimeKind.Unspecified` or `DateTimeKind.Local` values and expecting ambient local-offset preservation.
  - **Migration**: Convert or adjust `DateTimeOffset` explicitly via an `IConverter<DateTime, DateTimeOffset>` if non-UTC offset preservation is required.
    ```csharp
    using System;
    using EricksonLopez.Mapper;

    // Before: Unspecified DateTime resolved offset using local server timezone
    var source = new DateTime(2026, 9, 22, 12, 0, 0, DateTimeKind.Unspecified);

    // After: Specify UTC explicitly or supply custom converter for local offsets
    var explicitUtc = DateTime.SpecifyKind(source, DateTimeKind.Utc);
    var mapped = mapper.Map(explicitUtc);
    ```

- **BC-012: `EnumMappingStrategy.ByValue` Validates `Enum.IsDefined<TTarget>` and Throws `InvalidOperationException` on Undefined Enum Values (`ISSUE-CORRUPT-06`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/ConversionStrategyFactory.cs:825-840`)
  - **Previous State**: Numeric enum mappings (`ByValue` or `int` to `TTargetEnum`) emitted an unchecked cast `(TTargetEnum)source`, permitting arbitrary undefined integer values into domain enum properties.
  - **Current State**: Emits `Enum.IsDefined<TTargetEnum>((TTargetEnum)source) ? (TTargetEnum)source : throw new InvalidOperationException(...)` for non-flags enums when no fallback is configured.
  - **Impact**: Runtime behavioral breaking change. Casting undefined integer values to target enums without a fallback now throws `InvalidOperationException`.
  - **Migration**: Ensure source values map to defined target enum members or validate boundary inputs with `Enum.IsDefined` prior to mapping.
    ```csharp
    using System;
    using EricksonLopez.Mapper;

    // Before: Undefined underlying integer cast directly into target enum
    // source.StatusId = 999 -> (OrderStatus)999 succeeded without validation

    // After: ByValue emits Enum.IsDefined guard throwing InvalidOperationException
    [Mapper]
    public partial class OrderMapper
    {
        [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
        public partial OrderStatus MapStatus(int statusCode);
    }
    ```

- **BC-013: Non-Nullable Destination `List<T>`, `HashSet<T>`, and `FrozenSet<T>` Initialize to Empty Collections When Source Is `null` (`ISSUE-CHAOS-01`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/CodeEmitter.cs:633-680`)
  - **Previous State**: When the source collection was `null` and the target collection property was non-nullable (`IsTargetNullable = false`), `List<T>`, `HashSet<T>`, and `FrozenSet<T>` targets emitted `null!`, violating C# NRT guarantees (whereas `T[]` and `ImmutableArray<T>` initialized to empty).
  - **Current State**: Non-nullable `List<T>`, `HashSet<T>`, and `FrozenSet<T>` properties initialize to `new List<T>()`, `new HashSet<T>()`, and `FrozenSet<T>.Empty` when the source collection is `null` (nullable targets continue to receive `null` per `BC-008`).
  - **Impact**: Runtime behavioral breaking change for code expecting `null` on a non-nullable `List<T>`, `HashSet<T>`, or `FrozenSet<T>` destination property when the source is `null`.
  - **Migration**: Declare the destination property as nullable (`List<T>?`) if `null` preservation is desired.
    ```csharp
    using System.Collections.Generic;
    using EricksonLopez.Mapper;

    // Before: Non-nullable target received null! on null source collection
    public sealed class LegacyOrderDto { public List<string> Tags { get; set; } = default!; }

    // After: Declare nullable if null preservation is required; non-nullable initializes empty
    public sealed class OrderDto { public List<string>? Tags { get; set; } }
    ```

- **BC-014: Interface Mappers (`[Mapper] public interface IMyMapper`) Emit Concrete `{NameWithoutI}Impl` Implementation Class (`ISSUE-IFACE-01`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/CodeEmitter.cs:115-136`, `src/EricksonLopez.Mapper.Generator/DependencyInjectionEmitter.cs:85-100`)
  - **Previous State**: Annotating an `interface` with `[Mapper]` emitted `partial class IMyMapper`, failing compilation with `CS0101` / `CS0260` (conflicting type kind).
  - **Current State**: Emits a concrete class `{InterfaceNameWithoutI}Impl : IMyMapper` and registers `services.TryAddSingleton<IMyMapper, MyMapperImpl>()` in `Add{SanitizedAssemblyName}Mappers()`.
  - **Impact**: Generated implementation class name for interface mappers is `{InterfaceNameWithoutI}Impl` rather than a partial type sharing the interface identifier.
  - **Migration**: Resolve `[Mapper]` interfaces via `services.Add{SanitizedAssemblyName}Mappers()` or instantiate the generated `*Impl` class.
    ```csharp
    using EricksonLopez.Mapper;
    using Microsoft.Extensions.DependencyInjection;

    // Before: Interface mapper required manual instantiation or collided as partial class
    [Mapper]
    public partial interface IOrderMapper { OrderDto Map(Order source); }

    // After: Generates OrderMapperImpl : IOrderMapper and registers in DI
    [Mapper]
    public interface IOrderMapper { OrderDto Map(Order source); }

    // Registration: services.AddMyAppMappers();
    ```

- **BC-015: `ELM012` Analyzer Inspects Symbol-Backed `class` / `record` Declarations (`TypeKind.Class`) and Exempts Non-Nested Interfaces**
  - **Component**: `EricksonLopez.Mapper.Analyzers` (`src/EricksonLopez.Mapper.Analyzers/MapperAnalyzer.cs:175-208`, `src/EricksonLopez.Mapper.Analyzers/MakePartialCodeFixProvider.cs:17-60`)
  - **Previous State**: `MapperAnalyzer` (`ELM012`) inspected syntax nodes directly for `ClassDeclarationSyntax` and `InterfaceDeclarationSyntax`, rejecting non-partial interfaces and ignoring `record` declarations.
  - **Current State**: `MapperAnalyzer` inspects `NamedType` symbols where `TypeKind == TypeKind.Class` (enforcing `partial` via `TypeDeclarationSyntax` on both `class` and `record` mappers and enclosing containing types), while exempting non-nested `interface` mappers (which emit `{NameWithoutI}Impl`).
  - **Impact**: Compile-time breaking change (`ELM012` error) for non-partial `record` types decorated with `[Mapper]`, and behavioral relaxation for non-partial `[Mapper]` interfaces.
  - **Migration**: Add the `partial` modifier to all `[Mapper]` `class` and `record` declarations (and any enclosing types).
    ```csharp
    using EricksonLopez.Mapper;

    // Before: Non-partial record with [Mapper] bypassed ELM012 check
    [Mapper]
    public record OrderMapper { }

    // After: Add partial modifier to class and record mappers
    [Mapper]
    public partial record OrderMapper { }
    ```

- **BC-016: Internalized Generator Pipeline Types (`ConstructionStrategy`, `ConversionStrategy`, `MemberResolutionEngine`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/Models/ConstructionStrategy.cs:11-32`, `src/EricksonLopez.Mapper.Generator/Models/ConversionStrategy.cs:1-55`, `src/EricksonLopez.Mapper.Generator/MemberResolutionEngine.cs:1-20`)
  - **Previous State**: `ConstructionStrategy`, `ConversionStrategy`, and `MemberResolutionEngine` were declared `public` inside the Roslyn generator assembly.
  - **Current State**: Restricted to `internal` (`internal abstract record ConstructionStrategy`, `internal abstract record ConversionStrategy`, `internal static class MemberResolutionEngine`) to prevent leaking internal compiler pipeline types.
  - **Impact**: Binary and source breaking change for external tools or test harnesses referencing `EricksonLopez.Mapper.Generator` internal strategy types directly.
  - **Migration**: Interact with the mapper generator exclusively via `EricksonLopez.Mapper.Abstractions` attributes (`[Mapper]`, `[MapProperty]`, `[UseConverter]`).
    ```csharp
    using EricksonLopez.Mapper;

    // Before: Direct reference to internal generator pipeline strategies
    // var strategy = EricksonLopez.Mapper.Generator.Models.ConversionStrategy.DirectAssignment;

    // After: Configure mapping behavior via high-level Abstractions attributes
    [Mapper]
    [MapProperty(nameof(Order.Id), nameof(OrderDto.OrderId))]
    public partial class OrderMapper { }
    ```

- **BC-017: Pure `.NET 10 LTS` (`net10.0`) Runtime Target Floor & Roslyn `5.9.0` Host Requirement**
  - **Component**: All runtime packages and Roslyn tooling (`src/EricksonLopez.Mapper.Abstractions/EricksonLopez.Mapper.Abstractions.csproj:1-10`, `src/EricksonLopez.Mapper/EricksonLopez.Mapper.csproj:1-15`, `Directory.Packages.props:13-19`)
  - **Previous State**: Runtime packages multi-targeted `net8.0;net9.0;net10.0` (plus `netstandard2.0` on `Abstractions`) and generator/analyzer packages referenced `Microsoft.CodeAnalysis.CSharp` `4.8.0`.
  - **Current State**: All five runtime packages target `net10.0` exclusively (`LangVersion 14.0`); `netstandard2.0` is retained strictly on `EricksonLopez.Mapper.Analyzers` and `EricksonLopez.Mapper.Generator`, which now target Roslyn `5.9.0`.
  - **Impact**: Consumers targeting `netstandard2.0`, `net8.0`, or `net9.0`, or building with older Roslyn SDK toolchains incompatible with Roslyn `5.9.0`, cannot upgrade to `3.0.0`.
  - **Migration**: Upgrade consuming applications and build toolchains to `.NET 10 LTS` (`net10.0` / SDK `10.0.100+`).
    ```xml
    <!-- Before: Multi-targeted legacy framework -->
    <TargetFrameworks>net8.0;net9.0;net10.0</TargetFrameworks>

    <!-- After: Pure .NET 10 LTS target -->
    <TargetFramework>net10.0</TargetFramework>
    ```

- **BC-018: `UseConverterAttribute.ConverterType` Changed to `Type?` and Non-Null/Whitespace Attribute Constructor Validation (`ABS-001`)**
  - **Component**: `EricksonLopez.Mapper.Abstractions` (`src/EricksonLopez.Mapper.Abstractions/UseConverterAttribute.cs:16-54`, `src/EricksonLopez.Mapper.Abstractions/MapPropertyAttribute.cs:28-50`)
  - **Previous State**: `UseConverterAttribute.ConverterType` had non-nullable return type `Type` (`= null!`) even when constructed via `UseConverterAttribute(string)`, and attribute constructors accepted `null` or whitespace strings without validation.
  - **Current State**: Changed `UseConverterAttribute.ConverterType` to `Type?` (`CS8602`/`CS8604` on unguarded dereference), added `ArgumentNullException.ThrowIfNull` and `string.IsNullOrWhiteSpace` guards (`ArgumentException`) across all attribute constructors, and enabled `Inherited = true` plus `AttributeTargets.Parameter` on `MapperIgnoreAttribute`.
  - **Impact**: Source/nullable breaking change for callers dereferencing `UseConverterAttribute.ConverterType` without a null check, and runtime breaking change for reflection/code passing null or whitespace arguments to mapping attribute constructors.
  - **Migration**: Check `attr.ConverterType is not null` before dereferencing and pass valid non-empty strings to attribute constructors.
    ```csharp
    using System;
    using EricksonLopez.Mapper;

    // Before: ConverterType assumed non-null even for string-based UseConverterAttribute
    Type converter = useConverterAttr.ConverterType;

    // After: Handle nullable Type? returned when ConverterFieldName is used
    if (useConverterAttr.ConverterType is { } converterType)
    {
        Console.WriteLine(converterType.FullName);
    }
    ```

- **BC-019: Generic Variance (`in TSource, out TDestination`) on `IConverter<in TSource, out TDestination>` (`ABS-002`)**
  - **Component**: `IConverter<in TSource, out TDestination>` (`src/EricksonLopez.Mapper.Abstractions/IConverter.cs:17-24`)
  - **Previous State**: Declared as invariant `public interface IConverter<TSource, TDestination>`.
  - **Current State**: Declared with contravariant `in TSource` and covariant `out TDestination` type parameters (`public interface IConverter<in TSource, out TDestination>`).
  - **Impact**: Binary metadata breaking change in CLR generic parameter variance flags; pre-compiled assemblies referencing `IConverter<TSource, TDestination>` from `2.0.0` must be recompiled against `3.0.0`.
  - **Migration**: Recompile consuming assemblies referencing `EricksonLopez.Mapper.Abstractions` `3.0.0`.
    ```csharp
    using EricksonLopez.Mapper;

    // Before: Invariant generic parameters prevented base/derived converter assignment
    // public interface IConverter<TSource, TDestination>

    // After: Contravariant TSource and covariant TDestination require recompilation against v3.0.0
    public sealed class BaseToDerivedConverter : IConverter<object, string>
    {
        public string Convert(object source) => source?.ToString() ?? string.Empty;
    }
    ```

- **BC-020: Assembly-Scoped Multi-Project DI Registration (`Add{SanitizedAssemblyName}Mappers`) Using `TryAdd*` (`DI-001`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/DependencyInjectionEmitter.cs:25-105`), `GenerateMapperRegistrationAttribute` (`src/EricksonLopez.Mapper.Abstractions/GenerateMapperRegistrationAttribute.cs:13-34`)
  - **Previous State**: `[assembly: GenerateMapperRegistration]` emitted a hardcoded `AddGeneratedMappers()` method on `GeneratedMapperServiceCollectionExtensions` using `AddSingleton`, causing `CS0121` ambiguous call errors when multiple referenced assemblies emitted registrations.
  - **Current State**: Emits assembly-scoped `Add{SanitizedAssemblyName}Mappers()` on `{SanitizedAssemblyName}MapperServiceCollectionExtensions` using `TryAddSingleton` / `TryAddScoped` / `TryAddTransient` (controlled via `MapperServiceLifetime`), skips inaccessible (`private`/`protected`/`file`) mappers, and emits `ELM028` when `IServiceCollection` is missing.
  - **Impact**: Compile-time breaking change (`CS1061` / `CS0103`) for callers invoking `services.AddGeneratedMappers()` or relying on `AddSingleton` overwrite semantics.
  - **Migration**: Invoke `services.Add{SanitizedAssemblyName}Mappers()`, or configure `[assembly: GenerateMapperRegistration(MethodName = "AddGeneratedMappers")]` explicitly.
    ```csharp
    using EricksonLopez.Mapper;
    using Microsoft.Extensions.DependencyInjection;

    // Before: Hardcoded global method name collided across multi-assembly solutions
    // [assembly: GenerateMapperRegistration]
    // services.AddGeneratedMappers();

    // After: Assembly-scoped registration method (or explicit MethodName override)
    // [assembly: GenerateMapperRegistration(Lifetime = MapperServiceLifetime.Singleton)]
    services.AddMyApplicationMappers();
    ```

- **BC-021: Strict Roslyn AST Validation for Mapping Attribute Expressions & Identifiers (`ELM026`, `SEC-002`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/Pipeline/AttributeValidator.cs:13-96`, `src/EricksonLopez.Mapper.Generator/DiagnosticDescriptors.cs:154-160`)
  - **Previous State**: Raw strings supplied to `[MapValue]`, `[MapNullFallback]`, `[MapFactory]`, and `[UseConverter(string)]` were interpolated directly without full-span Roslyn syntax or identifier verification.
  - **Current State**: Validates expressions with `SyntaxFactory.ParseExpression` (full-span single expression without trailing tokens or `ExpressionStatementSyntax` errors) and validates identifiers with `SyntaxFacts.IsValidIdentifier`, emitting compile-time error `ELM026`.
  - **Impact**: Compile-time breaking change (`ELM026`) for attribute arguments containing malformed C# expressions, semicolons, statements, or invalid member identifiers.
  - **Migration**: Supply valid single C# expressions in `[MapValue]` / `[MapNullFallback]` and valid C# member identifiers in `[MapFactory]` / `[UseConverter(string)]`.
    ```csharp
    using EricksonLopez.Mapper;

    // Before: Unchecked string expression or semicolon payload accepted prior to emission
    // [MapValue(nameof(OrderDto.Tag), "1; Console.WriteLine(2)")]

    // After: Valid single C# expression required (ELM026 enforced)
    [Mapper]
    public partial class OrderMapper
    {
        [MapValue(nameof(OrderDto.Tag), "\"default\"")]
        public partial OrderDto Map(Order source);
    }
    ```

- **BC-022: New Compile-Time Error Diagnostics `ELM027` and `ELM028` for Unresolvable Dotted Paths, Open Generics, `void` Update Methods, and Omitted `required` Members**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/DiagnosticDescriptors.cs:165-184`, `src/EricksonLopez.Mapper.Generator/Pipeline/MethodSignatureCollector.cs:55-95`, `src/EricksonLopez.Mapper.Generator/Pipeline/MemberMappingResolver.cs:143-177`)
  - **Previous State**: Unresolvable dotted path segments in `[MapProperty]`, open generic mappers/methods, 2-parameter `void` update methods, omitted `required` destination members, and missing `IServiceCollection` emitted generic fallbacks (`ELM001`/`ELM003`) or failed downstream in generated code.
  - **Current State**: Emits targeted compile-time errors `ELM027` (`UnresolvablePropertyPath`) and `ELM028` (`UnsupportedMapperDeclaration`, enforcing `ADR-D05` immutable return semantics and `required` member completeness).
  - **Impact**: Compile-time breaking change for invalid `[MapProperty]` nested paths, open generic mapper declarations, `void Map(src, dest)` signatures, and unmapped `required` members.
  - **Migration**: Replace 2-parameter `void` update methods with value-returning `partial TDest Map(TSource source)` methods, close generic type arguments, and map all `required` destination members.
    ```csharp
    using EricksonLopez.Mapper;

    // Before: In-place void update or unresolvable nested path
    // public partial void Map(Order source, OrderDto destination);

    // After: Value-returning partial mapping method (ADR-D05)
    [Mapper]
    public partial class OrderMapper
    {
        public partial OrderDto Map(Order source);
    }
    ```

- **BC-023: New Compile-Time Warning `ELM029` for Unknown Ignore Targets and Conflicting Mapping Attributes**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/DiagnosticDescriptors.cs:189-195`, `src/EricksonLopez.Mapper.Generator/Pipeline/AttributeValidator.cs:184-224`)
  - **Previous State**: Unknown member names in `[MapIgnore]`/`[MapIgnoreSource]`, duplicate `[MapValue]`/`[MapNullFallback]` declarations, and conflicting `[MapIgnore]` + `[MapProperty]` attributes on the same target member were silently ignored.
  - **Current State**: Emits default-enabled compiler warning `ELM029` (`InvalidOrContradictoryAttribute`).
  - **Impact**: Compile-time breaking change in projects configured with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
  - **Migration**: Remove stale `[MapIgnore]` / `[MapIgnoreSource]` attributes referencing non-existent members and resolve duplicate or conflicting mapping attributes.
    ```csharp
    using EricksonLopez.Mapper;

    // Before: Conflicting [MapIgnore] and [MapProperty] on the same target compiled silently
    // [MapIgnore(nameof(OrderDto.Code))]
    // [MapProperty(nameof(Order.Reference), nameof(OrderDto.Code))]

    // After: Keep a single unambiguous attribute declaration per destination member
    [Mapper]
    public partial class OrderMapper
    {
        [MapProperty(nameof(Order.Reference), nameof(OrderDto.Code))]
        public partial OrderDto Map(Order source);
    }
    ```

- **BC-024: Implicit `DateTimeOffset` to `DateTime` Mapping Emits `ELM030` Warning and Normalizes via `.UtcDateTime`**
  - **Component**: `EricksonLopez.Mapper.Generator` (`src/EricksonLopez.Mapper.Generator/ConversionStrategyFactory.cs:1074-1082`, `src/EricksonLopez.Mapper.Generator/DiagnosticDescriptors.cs:201-207`)
  - **Previous State**: Implicit `DateTimeOffset` to `DateTime` mappings emitted `source.DateTime` (dropping the offset without converting to UTC and producing `DateTimeKind.Unspecified`) with no compile-time diagnostic.
  - **Current State**: Emits default-enabled compiler warning `ELM030` (`TemporalPrecisionLoss`) and generates `source.UtcDateTime` (`DateTimeKind.Utc`).
  - **Impact**: Compile-time breaking change under `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` and runtime behavioral breaking change for callers expecting `.DateTime` wall-clock components rather than `.UtcDateTime`.
  - **Migration**: Provide an explicit `IConverter<DateTimeOffset, DateTime>` if local wall-clock time without UTC conversion is required, or map to `DateTimeOffset` directly.
    ```csharp
    using System;
    using EricksonLopez.Mapper;

    // Before: Implicit DateTimeOffset -> DateTime emitted source.DateTime silently
    // target.Timestamp == source.Timestamp.DateTime (DateTimeKind.Unspecified)

    // After: Emits ELM030 and normalizes via .UtcDateTime, or use custom IConverter
    public sealed class WallClockDateTimeConverter : IConverter<DateTimeOffset, DateTime>
    {
        public DateTime Convert(DateTimeOffset source) => source.DateTime;
    }
    ```

- **BC-025: Removed Parameterless `MapsterConverter()` (`GlobalSettings`) Constructor in `EricksonLopez.Mapper.Mapster` (`MAPS-001`)**
  - **Component**: `EricksonLopez.Mapper.Mapster` (`src/EricksonLopez.Mapper.Mapster/MapsterConverter.cs:22-50`)
  - **Previous State**: Exposed a parameterless `public MapsterConverter()` constructor that implicitly bound to mutable `TypeAdapterConfig.GlobalSettings`, risking cross-tenant configuration contamination.
  - **Current State**: Removed the parameterless constructor (requiring explicit `MapsterConverter(TypeAdapterConfig config)`), added null checks on reference `TSource` inputs in `Convert(TSource)`, and explicitly configured `<EnableTrimAnalyzer>false</EnableTrimAnalyzer>`.
  - **Impact**: Compile-time and binary breaking change (`CS1729` / `MissingMethodException`) for callers instantiating `new MapsterConverter<TSource, TDestination>()` without arguments.
  - **Migration**: Construct and pass an isolated `TypeAdapterConfig` instance to `MapsterConverter<TSource, TDestination>(config)`.
    ```csharp
    using EricksonLopez.Mapper.Mapster;
    using Mapster;

    // Before: Parameterless constructor bound implicitly to TypeAdapterConfig.GlobalSettings
    // var converter = new MapsterConverter<Order, OrderDto>();

    // After: Pass an isolated TypeAdapterConfig instance explicitly
    var config = new TypeAdapterConfig();
    var converter = new MapsterConverter<Order, OrderDto>(config);
    ```

- **BC-026: `EricksonLopez.Mapper.DomainPrimitives` Enforces `struct` Type Constraints and Upgrades `EricksonLopez.DomainPrimitives.Abstractions` to `4.0.0`**
  - **Component**: `EricksonLopez.Mapper.DomainPrimitives` (`src/EricksonLopez.Mapper.DomainPrimitives/DomainPrimitiveToValueConverter.cs:12-18`, `src/EricksonLopez.Mapper.DomainPrimitives/StrongIdToValueConverter.cs:12-18`, `Directory.Packages.props:8`)
  - **Previous State**: Converters targeted `EricksonLopez.DomainPrimitives.Abstractions` `3.0.0` without `struct` generic constraints (`where TPrimitive : IDomainPrimitive<TPrimitive, TValue>`).
  - **Current State**: Pinned `EricksonLopez.DomainPrimitives.Abstractions` `4.0.0` and constrained `DomainPrimitiveToValueConverter<TPrimitive, TValue>`, `ValueToDomainPrimitiveConverter<TValue, TPrimitive>`, `StrongIdToValueConverter<TStrongId, TValue>`, and `ValueToStrongIdConverter<TValue, TStrongId>` with `where TPrimitive : struct, ...` and `where TStrongId : struct, ...`.
  - **Impact**: Compile-time and binary breaking change (`CS0453`) for reference-type (`class` / `record class`) domain primitives or strongly-typed IDs and downstream projects pinned to `EricksonLopez.DomainPrimitives.Abstractions` `3.x`.
  - **Migration**: Declare custom `IDomainPrimitive<TSelf, TValue>` and `IStrongId<TSelf, TValue>` types as `readonly record struct` (or `struct`) and upgrade `EricksonLopez.DomainPrimitives.Abstractions` to `4.0.0`.
    ```csharp
    using System;
    using EricksonLopez.DomainPrimitives;
    using EricksonLopez.Mapper.DomainPrimitives;

    // Before: Reference-type IDomainPrimitive could be used with converters under v3.0.0
    // public sealed record OrderId(Guid Value) : IStrongId<OrderId, Guid>;

    var converter = new ValueToStrongIdConverter<Guid, OrderId>();

    // After: Value-type struct constraint enforced per DomainPrimitives 4.0.0
    public readonly record struct OrderId(Guid Value) : IStrongId<OrderId, Guid>
    {
        public static OrderId Create(Guid value) => new(value);
    }
    ```

- **BC-027: `EricksonLopez.Mapper.Result` Upgrades Upstream `EricksonLopez.Result` Dependency Floor from `3.0.0` to `4.0.0`**
  - **Component**: `EricksonLopez.Mapper.Result` (`Directory.Packages.props:9`, `src/EricksonLopez.Mapper.Result/EricksonLopez.Mapper.Result.csproj:1-21`, `src/EricksonLopez.Mapper.Result/ResultMappingExtensions.cs:1-60`)
  - **Previous State**: Depended on `EricksonLopez.Result` `3.0.0` across all `ResultMappingExtensions` projection methods.
  - **Current State**: Upgraded `EricksonLopez.Result` dependency floor to `4.0.0` (incorporating upstream `Result<T>` initialization guards and removal of `Result.Ok`/`Result.Fail` aliases).
  - **Impact**: Binary and transitive dependency breaking change for consumers pinned to `EricksonLopez.Result` `3.x`.
  - **Migration**: Upgrade direct `EricksonLopez.Result` references to `4.0.0` and replace any legacy `Result.Ok` / `Result.Fail` calls with `Result.Success` / `Result.Failure`.
    ```csharp
    using EricksonLopez.Mapper.Result;
    using EricksonLopez.Result;

    // Before: Used EricksonLopez.Result 3.0.0 factory aliases
    // var mapped = Result<Order>.Ok(order).Map(mapper.Map);

    // After: Aligned with EricksonLopez.Result 4.0.0
    var mapped = Result<Order>.Success(order).Map(mapper.Map);
    ```

### Added
- `ELM025` (Warning): Converting 128-bit `decimal` to binary floating-point (`double` / `float`) risks precision loss (`ISSUE-CORRUPT-03`).
- `ELM026` (Error): Invalid C# expression or identifier in mapping attribute (`SEC-002`).
- `ELM027` (Error): Unresolvable dotted path segment in `[MapProperty]`.
- `ELM028` (Error): Unsupported mapper declaration (`ADR-D05` update method, open generic mapper/method, omitted `required` destination member, or missing `IServiceCollection`).
- `ELM029` (Warning): Unknown member in `[MapIgnore]`/`[MapIgnoreSource]`, duplicate `[MapValue]`/`[MapNullFallback]`, or `[MapIgnore]` + `[MapProperty]` conflict.
- `ELM030` (Warning): Temporal offset loss on implicit `DateTimeOffset` to `DateTime` conversion.
- Added `ValueToStrongIdConverter<TValue, TStrongId>` and zero-boxing `Unsafe.As` null checks in `EricksonLopez.Mapper.DomainPrimitives`.
- Added type-inferable `MapList` and `MapListAsync` (`Task` and `ValueTask`) overloads for `List<T>`, `T[]`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `IList<T>`, and `ICollection<T>` in `EricksonLopez.Mapper.Result`.
- Enabled `Microsoft.CodeAnalysis.PublicApiAnalyzers` (`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`) across all six code-bearing packages and added 1:1 diagnostic rule documentation (`docs/rules/elm025.md`–`elm030.md`) plus [docs/migration-v3.md](docs/migration-v3.md) and [docs/api-reference.md](docs/api-reference.md).
- Added concrete `*Impl` class generation and DI registration for `[Mapper]` interfaces (`ISSUE-IFACE-01`).

### Changed
- Refactored `MapperGenerator` into modular `Pipeline/` extractors/resolvers and converted `CycleDetector` to iterative heap-allocated DFS traversal (`3f7086b`).
- Standardized build tooling on `.NET 10 SDK` (`10.0.100`), `LangVersion 14.0`, `AnalysisLevel 10.0-recommended`, `ImplicitUsings=disable`, and centralized `Directory.Build.props` strong-name signing with `STRYKER_MUTATION_RUN` guard.

### Fixed
- Escaped C# keywords and supported global-namespace mappers in `DependencyInjectionEmitter`.
- Emitted `checked(...)` casts on narrowing numeric conversions (`ISSUE-CORRUPT-01`), normalized `DateTimeKind.Unspecified` to UTC (`ISSUE-CORRUPT-04`), validated `Enum.IsDefined` on numeric enum conversions (`ISSUE-CORRUPT-06`), and initialized non-nullable `List<T>`/`HashSet<T>`/`FrozenSet<T>` targets to empty instances on `null` source (`ISSUE-CHAOS-01`).

---

## [2.0.0] - 2026-09-22

### Breaking Changes

- **BC-001: Native AOT & Trimming Revocation on `EricksonLopez.Mapper.Mapster`**
  - **Component**: `EricksonLopez.Mapper.Mapster` (`EricksonLopez.Mapper.Mapster.csproj`, `MapsterConverter.cs`, `MapsterMapperExtensions.cs`)
  - **Previous State**: The package inherited `<IsAotCompatible>true</IsAotCompatible>` and `<IsTrimmable>true</IsTrimmable>` from `Directory.Build.props`. `MapsterConverter` constructors and `MapsterMapperExtensions.UseConverter` had no trimming or AOT warning attributes.
  - **Current State**: Package declares `<IsAotCompatible>false</IsAotCompatible>` and `<IsTrimmable>false</IsTrimmable>`. Decorated public constructors and `UseConverter` extension with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`.
  - **Impact**: Consuming projects compiling with `<PublishAot>true</PublishAot>` or `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` will fail compilation with analyzer errors `IL2026` and `IL3050`. Projects requiring end-to-end Native AOT compliance cannot consume this package.
  - **Migration**: For Native AOT scenarios, replace `MapsterConverter` with source-generated mappers using `[Mapper]` and compile-time generated `IConverter<TSource, TDestination>`. If Mapster dynamic mapping is required in non-AOT projects with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, suppress warnings `IL2026` and `IL3050` at the registration call site.

- **BC-002: Built-in `DateOnly` to `DateTimeOffset` Mapping Forces UTC `DateTimeKind.Utc`**
  - **Component**: `EricksonLopez.Mapper.Generator` (`ConversionStrategyFactory.cs`)
  - **Previous State**: The built-in conversion emitted `new DateTimeOffset(source.Date.ToDateTime(TimeOnly.MinValue))`. Because `DateTimeKind` was `Unspecified`, `DateTimeOffset` resolved the offset using the host machine's local timezone offset (e.g. `-04:00`, `+02:00`).
  - **Current State**: Emits `new DateTimeOffset(source.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc))`. The mapped `DateTimeOffset` is now guaranteed to have offset `+00:00` (UTC).
  - **Impact**: Runtime behavioral breaking change. Applications running in non-UTC environments will observe different offset values and instant representations. Database persistence, JSON serialization (ISO 8601 UTC representation), and equality checks asserting local offsets will produce different results.
  - **Migration**: If local timezone representation was expected, implement a custom converter via `IConverter<DateOnly, DateTimeOffset>` or use `[MapValue]` to explicitly specify timezone conversion using `TimeZoneInfo`.

- **BC-003: `ELM017` Compile-Time Error for Unresolved `[MapFactory]` Methods**
  - **Component**: `EricksonLopez.Mapper.Generator` (`Diagnostics.cs`, `MapperGenerator.cs`)
  - **Previous State**: If `[MapFactory("MethodName")]` referenced a method name that did not exist on the destination type or lacked matching accessibility/parameters, the generator silently ignored the attribute and fell back to public constructors.
  - **Current State**: The generator emits compile-time error `ELM017` (`MapFactoryMethodNotFound`) and halts mapping code generation for that method.
  - **Impact**: Compile-time breaking change. Codebases that had invalid, mistyped, or non-static `[MapFactory]` attribute arguments that previously compiled via fallback constructors will now fail compilation.
  - **Migration**: Ensure the factory method specified in `[MapFactory]` is a `public static` method on the destination type returning the destination type. Use `nameof(DestinationType.FactoryMethod)` to ensure compile-time symbol accuracy. If constructor instantiation was intended, remove the `[MapFactory]` attribute.

- **BC-004: `ELM012` Compiler Error Extended to Non-Partial `[Mapper]` Interfaces**
  - **Component**: `EricksonLopez.Mapper.Analyzers` (`MapperAnalyzer.cs`)
  - **Previous State**: `MapperAnalyzer` only inspected `ClassDeclarationSyntax` for the `partial` modifier. Interfaces decorated with `[Mapper]` without `partial` were ignored by the analyzer.
  - **Current State**: `MapperAnalyzer` now inspects `InterfaceDeclarationSyntax` and reports compile-time error `ELM012` (`MustBePartial`) if the interface lacks the `partial` modifier.
  - **Impact**: Compile-time breaking change. Any project declaring `[Mapper] public interface IMyMapper` without the `partial` keyword will fail compilation with error `ELM012`.
  - **Migration**: Add the `partial` modifier to all interface declarations decorated with `[Mapper]`, e.g., `[Mapper] public partial interface IMyMapper`.

- **BC-005: Source Generator HintName File Naming Includes Namespace (`GEN-003`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`MapperGenerator.cs`)
  - **Previous State**: The generator registered source outputs using simple class names: `ClassName.g.cs`.
  - **Current State**: The generator prefixes the hint name with the sanitized namespace: `{Namespace}_{ClassName}.g.cs` (or `{ClassName}.g.cs` only when declared in the global namespace).
  - **Impact**: Integration and configuration breaking change. Projects using `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>` with build targets, CI analyzers, snapshot verification, or gitignore rules targeting specific `ClassName.g.cs` paths will break because the output file path on disk has changed.
  - **Migration**: Update MSBuild scripts, CI pipelines, snapshot test paths, and custom build rules to reference `{Namespace}_{ClassName}.g.cs` instead of `{ClassName}.g.cs`.

- **BC-006: `CycleDetector` Cycle Enforcement Extended to Polymorphic `[MapDerivedType]` Mappings (`ELM010`)**
  - **Component**: `EricksonLopez.Mapper.Generator` (`CycleDetector.cs`)
  - **Previous State**: `CycleDetector` only inspected constructor parameters and property member strategies. Polymorphic dispatch methods defined in `[MapDerivedType]` were not checked in the dependency graph.
  - **Current State**: `CycleDetector` now builds dependency edges for all polymorphic target methods referenced in `[MapDerivedType]`. If a circular dependency chain exists across derived type mappings, `ELM010` (`CircularMappingDependency`) is emitted as a compile error.
  - **Impact**: Compile-time breaking change. Any polymorphic mapping containing circular graph dependencies that previously compiled will now fail compilation with error `ELM010`.
  - **Migration**: Refactor cyclic polymorphic hierarchies into unidirectional mapping flows or resolve cycle nodes using custom `IConverter<TSource, TDestination>` implementations.

- **BC-007: `ELM018` Warning for Duplicate `[MapProperty]` Destination Targets**
  - **Component**: `EricksonLopez.Mapper.Generator` (`Diagnostics.cs`, `MapperGenerator.cs`)
  - **Previous State**: Multiple `[MapProperty]` attributes targeting the same destination property were silently overwritten, with the last attribute taking precedence without notice.
  - **Current State**: The generator emits compile-time warning `ELM018` (`DuplicateMapPropertyDestination`) when a destination member is targeted multiple times.
  - **Impact**: Compile-time breaking in projects configured with `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. The duplicate attribute was previously shadowed silently; now it breaks builds under strict warning policies.
  - **Migration**: Remove redundant or shadowed `[MapProperty]` attributes targeting the same destination property so that only a single unambiguous mapping declaration remains.

- **BC-008: Nullable Target Collection Initialization Returns `null` Instead of Empty Instance**
  - **Component**: `EricksonLopez.Mapper.Generator` (`CodeEmitter.cs`, `Models/ConversionStrategy.cs`)
  - **Previous State**: For array (`T[]?`) and immutable collection (`ImmutableArray<T>?`, `ImmutableList<T>?`) destination properties declared as nullable, generated mapping code unconditionally initialized the target variable to `Array.Empty<T>()` or `ImmutableArray.Empty`.
  - **Current State**: When the target collection property is nullable (`IsTargetNullable = true`), generated code initializes the variable to `null`. Similarly, value object mapping wraps/unwraps with ternary null checks when both source and destination are nullable.
  - **Impact**: Runtime behavioral breaking change. Consumers who relied on nullable collection properties defaulting to non-null empty collections will now observe `null` values when source collections are null/unmapped, potentially causing `NullReferenceException` in un-guarded consumer code.
  - **Migration**: Ensure consumer code accessing nullable collections performs appropriate null-coalescing or null-checking (`mapped.Items ?? []`), or change destination property declarations to non-nullable collections (`T[]` / `List<T>`).

### Added
- `ELM017` (Error): Factory method specified in `[MapFactory]` was not found on destination type.
- `ELM018` (Warning): Duplicate `[MapProperty]` targeting the same destination member.
- Support for unsigned and widening numeric conversions: `uint` to `ulong`, `byte` to `ushort`/`uint`/`ulong`, `ushort` to `uint`/`ulong`.
- Support for `enum` to `decimal`, `enum` to `double`, and `enum` to `float` conversions.
- Support for mapper types declared in the global (empty) namespace without emitting invalid C# syntax.

### Fixed
- **di:** escape C# keywords and support global namespace mappers in `DependencyInjectionEmitter` (`services.AddSingleton(...)`).
- **generator:** prevent hint name collision in source generator by qualifying emitted file names with namespace (`GEN-003`).
- **analyzers:** enforce `partial` modifier on `[Mapper]` interface declarations (`ELM012`).
- **generator:** prevent silent constructor fallback when `[MapFactory]` method does not exist (`ELM017`).
- **generator:** prevent silent overwrite of duplicate `[MapProperty]` attributes by warning developer (`ELM018`).

---

## [1.0.0] - 2026-08-26

### Added

#### Core Library & Attributes (`EricksonLopez.Mapper.Abstractions`)
- `[Mapper]` — attribute enabling compile-time source generation for `partial` classes and interfaces (`StrictMapping = true` by default).
- `[MapProperty(string sourceName, string destinationName)]` — explicit property name remapping and deep nested path navigation (e.g. `"Customer.Address.City"`).
- `[MapIgnore(string destinationName)]` — excludes a destination property from mapping, resolving `ELM001`.
- `[MapIgnoreSource(string sourceName)]` — excludes a source property from participating in member resolution.
- `[MapperIgnore]` — model member attribute to exclude properties/fields across all mappers.
- `[MapValue(string destinationName, string valueExpression)]` — injects constant or computed C# expressions into destination targets.
- `[EnumMappingStrategy(EnumMappingStrategy strategy)]` — configures `ByName` (default) or `ByValue` enum matching with optional `IgnoreCase = true`.
- `[MapEnumValue(object source, object target)]` — explicit member translation between heterogeneous or asymmetric enums.
- `[MapperDefaults]` — assembly-level attribute defining project-wide defaults for strict mapping and enum strategies.
- `[MapFactory(string methodName)]` — delegates instantiation to a static factory method to preserve domain invariants.
- `[MapDerivedType(Type sourceType, Type targetType)]` — polymorphic dispatch via compile-time pattern matching switch expressions with deterministic ordering.
- `[UseConverter(Type converterType)]` and `[UseConverter(string converterFieldName)]` — custom conversion via `IConverter<TSource, TDestination>` instances or injected fields.
- `[MapNullFallback(string destinationName, string fallbackExpression)]` — inline null fallback expressions for nullable source values.
- `[GenerateMapperRegistration]` — triggers compile-time emission of `services.AddGeneratedMappers()` for automatic DI registration.
- `[ValueObject]` — marks types as DDD Value Objects for automatic wrap/unwrap generation.
- `IConverter<TSource, TDestination>` — foundational interface for custom mapping logic.

#### Generator Engine (`EricksonLopez.Mapper.Generator`)
- Roslyn `IIncrementalGenerator` implementation partitioned into 7 modular components:
  - `MapperGenerator` — slim orchestrator pipeline using `ForAttributeWithMetadataName`.
  - `Models` — immutable value-equatable models and `EquatableArray<T>` guaranteeing Roslyn caching efficiency.
  - `MemberResolutionEngine` — property discovery, attribute filtering, case-insensitive matching, and nested path navigation.
  - `ConversionStrategyFactory` — resolution of scalar, enum, temporal, collection, dictionary, converter, and nested object strategies.
  - `CycleDetector` — directed graph cycle detection across mapping chains (`ELM010`).
  - `CodeEmitter` — deterministic C# code generation with null ternary safety and pre-sized builders.
  - `DependencyInjectionEmitter` — emits `AddGeneratedMappers()` DI extension methods.
- Built-in conversions:
  - `enum` to `string`, `string` to `enum`, and `enum` to `enum` (by name or value with case-insensitivity support).
  - `Guid` to `string` and `string` to `Guid`.
  - `DateTime` to `DateOnly`, `DateTime` to `DateTimeOffset`, `DateTimeOffset` to `DateOnly`, and reverse built-in temporal pairs.
  - Numeric widening (automatic) and narrowing (explicit cast with `ELM015` warning).
- Supported collection targets: `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `ImmutableArray<T>`, `ImmutableList<T>`, `HashSet<T>`, `FrozenSet<T>`, `Dictionary<K,V>`, `FrozenDictionary<K,V>`.

#### Roslyn Analyzers & Code Fix Providers (`EricksonLopez.Mapper.Analyzers`)
- `MapperAnalyzer` enforcing zero-reflection and NativeAOT invariants:
  - `ELM008`: prohibits `System.Reflection`, `System.Activator`, `Marshal`, `RuntimeHelpers`, and `FormatterServices` inside mapper classes.
  - `ELM009`: prohibits `dynamic` keyword inside mapper classes.
  - `ELM012`: requires classes annotated with `[Mapper]` to be declared `partial`.
- Code Fix Providers (6 total):
  - `MakePartialCodeFixProvider`: automated quick fix for `ELM012` (adds `partial` keyword).
  - `MapIgnoreCodeFixProvider`: automated quick fix for `ELM001` (adds `[MapIgnore("Member")]`).
  - `MapPropertyCodeFixProvider`: automated quick fix for `ELM001` (adds `[MapProperty("Source", "Destination")]`).
  - `MapNullFallbackCodeFixProvider`: automated quick fix for `ELM004` (adds `[MapNullFallback("Member", "default!")]`).
  - `MapFactoryCodeFixProvider`: automated quick fix for `ELM007` (adds `[MapFactory("Create")]`).
  - `AddPartialMappingMethodCodeFixProvider`: automated quick fix for `ELM003` (adds a typed `partial` mapping method stub).

#### Ecosystem Extensions
- `EricksonLopez.Mapper.DomainPrimitives`: pre-built converters for `IDomainPrimitive<TSelf, TValue>` and `IStrongId<TSelf, TValue>`.
- `EricksonLopez.Mapper.Mapster`: bi-directional bridge adapter between `IConverter` and Mapster `TypeAdapterConfig`.
- `EricksonLopez.Mapper.Result`: functional Railway-Oriented Programming projection extensions (`Map`, `MapAsync`, `MapList`).

#### Diagnostics Catalog
- `ELM001` (Error): Unmapped destination member (StrictMapping violation).
- `ELM002` (Error): Destination type has no accessible constructors or factory methods.
- `ELM003` (Error): Unsupported type conversion between source and destination members.
- `ELM004` (Error): Nullability mismatch (nullable source assigned to non-nullable destination).
- `ELM005` (Error): Ambiguous member match (case-insensitive collision).
- `ELM006` (Error): Missing constructor for mapping.
- `ELM007` (Error): Ambiguous constructor (requires `[MapFactory]`).
- `ELM008` (Error): Forbidden reflection or runtime introspection API used in mapper class.
- `ELM009` (Error): Forbidden `dynamic` keyword used in mapper class.
- `ELM010` (Error): Circular mapping dependency detected.
- `ELM011` (Warning): Incomplete polymorphism warning for abstract base destination types.
- `ELM012` (Error): Mapper class missing `partial` modifier.
- `ELM013` (Error): Invalid converter type referenced in `[UseConverter]`.
- `ELM014` (Error): Unmapped enum member in strict mode.
- `ELM015` (Warning): Narrowing numeric conversion warning (potential precision/overflow loss).
- `ELM016` (Warning): String to enum conversion warning (unconstrained runtime parsing risk).

### Changed
- Multi-targeting: `net8.0`, `net9.0`, `net10.0` for runtime libraries; `netstandard2.0` for Roslyn analyzers and source generators.
- 100% Native AOT compatibility (`PublishAot=true`) validated via `aot-smoke-test.yml` CI gate.
- Zero runtime reflection, zero IL emit, zero allocation overhead beyond destination object creation.
- 9 GitHub Actions CI/CD workflows covering continuous integration, NativeAOT smoke testing, multi-project Stryker mutation matrix, benchmark regression checks, and Sigstore/OIDC package publishing.

[Unreleased]: https://github.com/ericksonlopezf/dotnet-mapper/compare/v3.0.0...HEAD
[3.0.0]: https://github.com/ericksonlopezf/dotnet-mapper/compare/v2.0.0...v3.0.0
[2.0.0]: https://github.com/ericksonlopezf/dotnet-mapper/compare/v1.0.0...v2.0.0
[1.0.0]: https://github.com/ericksonlopezf/dotnet-mapper/releases/tag/v1.0.0
