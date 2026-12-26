# Invariant-Driven Functional Map: `EricksonLopez.Mapper` (`Archetype I`)

> **Architectural Archetype**: **Archetype I — Functional Primitives, Domain Models & Compile-Time Metaprogramming** (`FEAT006`).
> **Scope**: End-to-end compile-time synthesis and runtime execution lifecycle derived strictly from `docs/showcase/api-inventory.md` and `src/` AST.

---

## 1. Archetype I End-to-End Transition Pipeline

```mermaid
flowchart LR
    S1["1. Declaration and Attribute Trigger"] --> S2["2. Incremental Model Extraction"]
    S2 --> S3["3. Resolution, Cycles and Strategy Binding"]
    S3 --> S4["4. Code Emission and Analyzer Gate"]
    S4 --> S5["5. Native AOT Runtime and Satellite Adaptation"]
    S5 --> S6["6. Consumer Pattern Matching and DI Composition"]
```

---

## 2. Per-Transition Contracts

| Stage | Input Type / Artifact | Responsible Component | Observable Mutation / Effect | Output Type / Artifact |
|---|---|---|---|---|
| **1. Declaration & Attribute Trigger** | User C# `partial class` / `partial record` / `partial interface` + `[Mapper]` / `[assembly: MapperDefaults]` / `[assembly: GenerateMapperRegistration]` | C# Compiler + `EricksonLopez.Mapper.Abstractions` | Validates attribute constructor invariants (`ArgumentNullException` / `ArgumentException`) and exposes syntax nodes to Roslyn. | Annotated syntax trees (`TypeDeclarationSyntax`, `AttributeListSyntax`) |
| **2. Incremental Model Extraction** | `GeneratorAttributeSyntaxContext` + `Compilation` | `MapperGenerator` Stream 1 & Stream 3 (`MapperExtractor`, `AssemblyAttributeExtractor`, `AttributeValidator`) | Extracts value-equatable `TypeMapping` and `DiRegistrationExtraction` models; validates `[MapValue]`/`[MapNullFallback]` ASTs (`ELM026`) and `[UseConverter]` variance (`ELM013`). | `MapperExtractionResult` (`TypeMapping?` + `DiagnosticsModel`) and `DiRegistrationOptions` |
| **3. Resolution, Cycles & Strategy Binding** | `TypeMapping` candidates + `Compilation` symbols | `MemberResolutionEngine`, `ConstructionResolver`, `ConversionStrategyFactory`, `CrossMapperCycleScanner`, `CycleDetector` | Resolves constructor / `[MapFactory]` / property assignments, binds scalar/enum/temporal/collection/ValueObject/sub-mapper strategies, and performs iterative heap-based cycle traversal (`ELM010`). | Resolved `MethodMapping` / `ConversionStrategy` graph + `DiagnosticInfo` entries |
| **4. Code Emission & Analyzer Gate** | `TypeMapping` + `DiRegistrationOptions` + Roslyn `SemanticModel` / `IOperation` | `CodeEmitter`, `DependencyInjectionEmitter`, `MapperAnalyzer` (`ELM008`, `ELM009`, `ELM012`) | Emits deterministic `*.g.cs` files (`{Namespace}.{ClassName}.g.cs`, `*Impl` for interfaces, `Add{Assembly}Mappers()`), reports `ELM001`–`ELM030`, and offers 6 IDE `CodeFixProvider`s. | Compiled IL / Native AOT machine code (or build-halting compiler error) |
| **5. Native AOT Runtime & Satellite Adaptation** | Source domain entities / `Result<T>` / `IDomainPrimitive` / `IStrongId` / `TypeAdapterConfig` | Generated mappers, `DomainPrimitives` converters, `ResultMappingExtensions`, `MapsterConverter` | Executes zero-reflection direct assignments, `checked(...)` narrowing casts, UTC-normalized temporals, pre-sized collection loops, and monadic `Result<T>` projections. | Immutable or newly constructed destination DTOs / `Result<TDest>` |
| **6. Consumer Pattern Matching & DI Composition** | `IServiceProvider`, `Result<TDest>`, polymorphic `VehicleDto` | Application / Presentation consumer + `ShowcaseJsonContext` | Resolves singleton/scoped mappers from DI, pattern-matches `Result` success/failure or polymorphic subtypes, and serializes via AOT `JsonSerializerContext`. | Verified domain responses / HTTP payloads |

---

## 3. Formal Five-Axis Invariant Specification

### Axis (a): Caller Preconditions
1. **Declaration Contract**: Every `[Mapper]` class, record, or enclosing container must carry the `partial` modifier (`ELM012`); mapping methods must take exactly 1 source parameter and return a non-`void` destination type (`ELM028`).
2. **Non-Null Guards**:
   - Generated instance/static mapping methods for reference-type or nullable-value sources throw `ArgumentNullException(nameof(source))` when `source is null`.
   - Attribute constructors (`MapPropertyAttribute`, `MapIgnoreAttribute`, `MapIgnoreSourceAttribute`, `MapNullFallbackAttribute`, `MapValueAttribute`, `MapFactoryAttribute`, `UseConverterAttribute`, `MapDerivedTypeAttribute`, `MapEnumValueAttribute`) reject `null` or whitespace inputs eagerly.
   - `ResultMappingExtensions` validates `mapFunc` (and `Task` `resultTask`) via `ArgumentNullException.ThrowIfNull`.
   - `MapsterConverter<TSource, TDestination>` requires an explicit, non-null `TypeAdapterConfig` (no `GlobalSettings` fallback).

### Axis (b): Atomicity & Consistency Boundary
1. **Pure Projection Semantics (`ADR-D05`)**: Every generated mapping produces a **brand-new destination instance**; existing target instances are never mutated in-place, preserving aggregate invariants and preventing partial-mutation corruption on exception.
2. **Collection Isolation**: Mutable target collections (`List<T>`, `T[]`, `HashSet<T>`, `Dictionary<K, V>`) are cloned into newly allocated, pre-sized containers rather than aliasing mutable source references.
3. **Compile-Time Cache Consistency**: `MapperGenerator` isolates `CodeGenerationModel` (`TypeMapping` with `EquatableArray<T>`) from `DiagnosticsModel` and `CompilationProvider` so Roslyn incremental caching remains deterministic.

### Axis (c): Failure Model (`Result`/`Error` vs Contract Exceptions)
1. **Build-Time Rejection First**: Unmapped members (`ELM001`), missing constructors/factories (`ELM002`, `ELM006`, `ELM007`, `ELM017`), unsupported conversions (`ELM003`), nullability mismatches (`ELM004`), cycles (`ELM010`), reflection/dynamic (`ELM008`, `ELM009`), and expression injection (`ELM026`) fail compilation before deployment.
2. **Runtime Contract Exceptions**: Guard violations (`ArgumentNullException`), narrowing numeric overflows (`checked` `OverflowException`), undefined `ByValue` enums (`InvalidOperationException`), and `Result<List<T>>` with null inner collection (`InvalidOperationException`) fail explicitly with zero silent corruption.
3. **Monadic Error Preservation**: `ResultMappingExtensions.Map`, `MapAsync`, and `MapList`/`MapListAsync` propagate `Result.Failure(Error)` untouched without invoking `mapFunc` or throwing exceptions for domain failures.

### Axis (d): Temporal & Ordering Semantics
1. **Deterministic Temporal Normalization**:
   - `DateTime -> DateTimeOffset`: `DateTimeKind.Unspecified` normalizes deterministically to UTC (`TimeSpan.Zero`); `Local` converts via `.ToUniversalTime()`; `Utc` preserves `+00:00`.
   - `DateOnly -> DateTimeOffset`: normalizes to `TimeOnly.MinValue` with `DateTimeKind.Utc` (`+00:00`).
   - `DateTimeOffset -> DateTime`: normalizes via `.UtcDateTime` with compile-time warning `ELM030`.
2. **Stateless Execution**: Generated mappers hold no mutable state, timers, or leases; execution order of independent mapping calls is purely functional.

### Axis (e): Safety & Liveness Under Concurrency
1. **Thread-Safe Reentrancy**: Generated static and instance mappers are pure, lock-free functions safe for concurrent invocation across PLINQ, `Parallel.ForEach`, and ASP.NET Core request threads (except when a caller injects a stateful scoped `IConverter` via `[UseConverter(nameof(_field))]`, which must use `MapperServiceLifetime.Scoped` or `Transient`).
2. **Compile-Time Termination (`Liveness`)**: `CycleDetector` and `CrossMapperCycleScanner` use iterative heap-based graph traversal with `ELM010` to guarantee both compile-time termination and absence of runtime `StackOverflowException`.
3. **Native AOT & Trimming Safety**: `EricksonLopez.Mapper`, `Abstractions`, `DomainPrimitives`, and `Result` declare `IsAotCompatible=true` and `IsTrimmable=true` with zero `IL2026`/`IL3050` warnings. Only `EricksonLopez.Mapper.Mapster` opts out (`IsAotCompatible=false`, `IsTrimmable=false`) with explicit `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]` annotations.

---

## 4. State Lifecycle Diagram (Mermaid 12)

```mermaid
stateDiagram-v2
    [*] --> Declared : "Type annotated with [Mapper]"
    Declared --> Extracted : "ForAttributeWithMetadataName transforms syntax"
    Extracted --> DiagnosticBlocked : "ELM001-ELM018 or ELM026-ELM028 Error"
    DiagnosticBlocked --> [*] : "Compilation aborted with CodeFix hint"
    Extracted --> Synthesized : "All members, factories, and strategies valid"
    Synthesized --> CompiledBinary : "CodeEmitter and DependencyInjectionEmitter emit *.g.cs"
    CompiledBinary --> RuntimeExecution : "Caller invokes Map / Result.Map / IConverter.Convert"
    RuntimeExecution --> GuardFailure : "Null source or OverflowException or InvalidOperationException"
    RuntimeExecution --> MappedOutput : "New DTO or Result<TDest> returned"
    GuardFailure --> [*]
    MappedOutput --> [*]
```
