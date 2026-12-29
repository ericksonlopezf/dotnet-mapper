# EricksonLopez.Mapper

High-performance, compile-time, reflection-free, Native AOT-first Object Mapping ecosystem built on Roslyn Incremental Source Generators for modern .NET.

[![CI](https://img.shields.io/github/actions/workflow/status/ericksonlopezf/dotnet-mapper/ci.yml?branch=main&style=for-the-badge&logo=githubactions&logoColor=white&label=CI)](https://github.com/ericksonlopezf/dotnet-mapper/actions)
[![Coverage](https://img.shields.io/codecov/c/github/ericksonlopezf/dotnet-mapper?style=for-the-badge&logo=codecov&logoColor=white)](https://codecov.io/gh/ericksonlopezf/dotnet-mapper)
[![Quality Gate](https://img.shields.io/sonar/quality_gate/ericksonlopezf_dotnet-mapper?server=https%3A%2F%2Fsonarcloud.io&style=for-the-badge&logo=sonarcloud&logoColor=white)](https://sonarcloud.io/summary/new_code?id=ericksonlopezf_dotnet-mapper)
[![Mutation Score](https://img.shields.io/badge/Mutation_Gate-Stryker.NET-brightgreen?style=for-the-badge&logo=stryker&logoColor=white)](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/quality-gates.md)
[![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper?style=for-the-badge&logo=nuget&logoColor=white&color=512BD4)](https://www.nuget.org/packages/EricksonLopez.Mapper)
[![NuGet Downloads](https://img.shields.io/nuget/dt/EricksonLopez.Mapper?style=for-the-badge&logo=nuget&logoColor=white&color=004880)](https://www.nuget.org/packages/EricksonLopez.Mapper)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg?style=for-the-badge)](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET_10_LTS-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com)
[![NativeAOT](https://img.shields.io/badge/NativeAOT-Partial_(Core_100%25)-yellowgreen?style=for-the-badge)](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot)

---

`EricksonLopez.Mapper` is a compile-time Object Mapping library for **.NET 10 LTS** (`net10.0`). Powered exclusively by **Roslyn Incremental Source Generators**, it synthesizes strongly-typed, reflection-free C# mapping code directly during compilation. It eliminates runtime reflection (`System.Reflection`), dynamic IL emission, and startup lookup penalties while offering native support for Domain-Driven Design (DDD) Value Objects, Strongly Typed IDs, static domain factories (`[MapFactory]`), immutable collections, and compile-time error diagnostics.

---

## Table of Contents

- [What Problem It Solves](#-what-problem-it-solves)
- [Key Features](#-key-features)
- [Ecosystem](#-ecosystem)
- [Documentation](#-documentation)
  - [Executable C# Showcase (Samples: Levels 00 to 11)](#-executable-c-showcase-samples-levels-00-to-11)
  - [Technical Reference & Architecture Guides](#-technical-reference--architecture-guides)
- [Installation](#-installation)
- [Quick Start](#-quick-start)
- [Core Use Cases](#-core-use-cases)
- [Configuration & Integrations](#-configuration--integrations)
  - [Dependency Injection & Assembly Scanning](#dependency-injection--assembly-scanning)
  - [ASP.NET Core Minimal APIs & OpenAPI Metadata](#aspnet-core-minimal-apis--openapi-metadata)
  - [Native AOT & JSON Serialization](#native-aot--json-serialization)
  - [Assembly-Wide Defaults](#assembly-wide-defaults)
  - [Functional Result Pattern Integration](#functional-result-pattern-integration)
  - [DDD Domain Primitives Integration](#ddd-domain-primitives-integration)
  - [Mapster Interoperability Bridge](#mapster-interoperability-bridge)
  - [Roslyn Diagnostic Analyzers & Code Fixes](#roslyn-diagnostic-analyzers--code-fixes)
- [Testing & Quality](#-testing--quality)
  - [Fluent Assertions & Living Specifications](#fluent-assertions--living-specifications)
  - [Deterministic Snapshot Testing](#deterministic-snapshot-testing)
  - [Mutation Testing Quality Gates (Stryker.NET)](#mutation-testing-quality-gates-strykernet)
  - [Native AOT CI Smoke Gate](#native-aot-ci-smoke-gate)
- [Performance Benchmarks](#-performance-benchmarks)
- [Compatibility & Technical Matrix](#-compatibility--technical-matrix)
- [Architecture & Design Principles](#-architecture--design-principles)
  - [When to Use vs. When NOT to Use](#when-to-use-vs-when-not-to-use)
- [Best Practices & Anti-Patterns](#-best-practices--anti-patterns)
- [Troubleshooting & Common Pitfalls](#-troubleshooting--common-pitfalls)
- [Part of the EricksonLopez Ecosystem](#-part-of-the-ericksonlopez-ecosystem)
- [Contributing](#-contributing)
- [License](#-license)

---

## 🎯 What Problem It Solves

### The Traditional Mapping Pitfalls

1. **The Hidden Cost of Runtime Reflection & Dynamic IL**: Legacy mapping frameworks (such as AutoMapper and default Mapster modes) rely on runtime reflection, dynamic expression tree compilation, and global lookup dictionaries. This incurs measurable JIT warm-up pauses, continuous boxing allocations, and high latency overhead compared to handwritten C#.
2. **Incompatibility with Native AOT & IL Trimming**: Cloud-native architectures increasingly mandate Ahead-of-Time compilation (`PublishAot=true`) and aggressive tree trimming (`PublishTrimmed=true`). Runtime reflection and dynamic code emission trigger fatal trim warnings (`IL2026`, `IL3050`) or crash unpredictably in production when required metadata or parameterless constructors are stripped.
3. **Domain-Driven Design (DDD) Invariant Violations**: Conventional mappers frequently bypass encapsulation by using uninitialized object allocation (`FormatterServices.GetUninitializedObject`) or mutating existing entity instances in-place (`Map(source, target)`). This invalidates domain invariants, bypasses business validation rules, breaks value objects, and creates race conditions in concurrent pipelines.
4. **Silent Runtime Mapping Failures**: Permissive mapping defaults silently ignore unmapped, renamed, or nullability-mismatched properties. Bugs that should be caught at build time surface weeks later as production `NullReferenceException` crashes or corrupted persistence models.

### How EricksonLopez.Mapper Solves This

- **100% Compile-Time Synthesis**: Synthesizes pure, readable C# code directly into `*.g.cs` files during compilation. Zero runtime reflection, zero dynamic dispatch, and runtime performance matching hand-optimized C#.
- **Native AOT & Trimming-First Architecture**: 100% verified with `PublishAot=true` and `PublishTrimmed=true` on `.NET 10 LTS` (`net10.0`). Generates zero trim warnings and requires no runtime code emission.
- **DDD & Invariant Safety**: Enforces domain boundaries through first-class static factory methods (`[MapFactory]`), explicit wrap/unwrap for `[ValueObject]` and `IStrongId`, and strict constructor parameter matching.
- **Strict-by-Default Compilation Gate**: Every unmapped destination property, nullability mismatch, ambiguous constructor, or cyclic reference fails compilation immediately via diagnostic codes (`ELM001`–`ELM030`) equipped with automated Roslyn CodeFix providers.

---

## ⚡ Key Features

- ⚡ **Hand-Written C# Parity**: Emitted mapping code compiles to direct property and constructor assignments with zero reflection or framework dispatch overhead.
- 🛡️ **Zero Reflection Invariant**: Strictly prohibited from using `System.Reflection`, `Activator`, `Marshal`, `FormatterServices`, `[UnsafeAccessor]`, or `dynamic` inside mappers, enforced by Roslyn Analyzer `ELM008`/`ELM009`.
- 🌲 **NativeAOT & IL Trimming Native**: Designed from inception for `PublishAot=true` and `PublishTrimmed=true`, generating zero trim or dynamic code warnings (`IL2026`, `IL3050`).
- 🧱 **First-Class Domain-Driven Design Support**: Explicit opt-in wrap/unwrap for `[ValueObject]` and `IDomainPrimitive`/`IStrongId`, factory method dispatch via `[MapFactory]`, and immutability preservation.
- 🚦 **Strict-by-Default Diagnostic Engine**: Emits immediate compile-time diagnostics (`ELM001`–`ELM030`) for unmapped properties, nullability mismatches, AST injection attempts, and cycles, with automated Roslyn CodeFixes.
- 📦 **Zero-Allocation Modern Collections**: Pre-sized loops with mutable collection cloning and native support for `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableHashSet<T>`, `ImmutableDictionary<K,V>`, `FrozenSet<T>`, `FrozenDictionary<K,V>`, and spans.
- 🔌 **DI & Ecosystem Integration**: Optional assembly-level DI code generation via `[assembly: GenerateMapperRegistration]` (`Add{Assembly}Mappers()`), plus official extensions for `Result<T>`, `DomainPrimitives`, and `Mapster`.

---

## 📦 Ecosystem

`EricksonLopez.Mapper` is distributed as a suite of 7 specialized NuGet packages:

| Package | Version | Description |
|---|---|---|
| [`EricksonLopez.Mapper`](https://www.nuget.org/packages/EricksonLopez.Mapper) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper) | Umbrella metapackage referencing Abstractions (runtime) and Generator (build-time analyzer) |
| [`EricksonLopez.Mapper.Abstractions`](https://www.nuget.org/packages/EricksonLopez.Mapper.Abstractions) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.Abstractions?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.Abstractions) | Core declarative attributes (`[Mapper]`, `[MapProperty]`, `[MapValue]`, etc.) and `IConverter<S, D>` |
| [`EricksonLopez.Mapper.DomainPrimitives`](https://www.nuget.org/packages/EricksonLopez.Mapper.DomainPrimitives) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.DomainPrimitives?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.DomainPrimitives) | Pre-built converters for DDD `IDomainPrimitive<TSelf, TValue>` and `IStrongId<TSelf, TValue>` |
| [`EricksonLopez.Mapper.Result`](https://www.nuget.org/packages/EricksonLopez.Mapper.Result) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.Result?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.Result) | Railway-Oriented Programming functional projection extensions (`Map`, `MapAsync`, `MapList`) for `Result<T>` |
| [`EricksonLopez.Mapper.Mapster`](https://www.nuget.org/packages/EricksonLopez.Mapper.Mapster) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.Mapster?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.Mapster) | Bi-directional adapter bridge between `IConverter<S, D>` and Mapster `TypeAdapterConfig` |
| [`EricksonLopez.Mapper.Generator`](https://www.nuget.org/packages/EricksonLopez.Mapper.Generator) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.Generator?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.Generator) | Roslyn Incremental Source Generator synthesizing C# mapping code at build time |
| [`EricksonLopez.Mapper.Analyzers`](https://www.nuget.org/packages/EricksonLopez.Mapper.Analyzers) | [![NuGet](https://img.shields.io/nuget/v/EricksonLopez.Mapper.Analyzers?style=flat-square)](https://www.nuget.org/packages/EricksonLopez.Mapper.Analyzers) | Roslyn Diagnostic Analyzers (`ELM008`, `ELM009`, `ELM012`) and automated CodeFix providers |

---

## 📚 Documentation

> 🌐 **Official Portal & Landing:** [ericksonlopez.dev/libraries/mapper](https://ericksonlopez.dev/libraries/mapper/) · [Conceptual Docs](https://ericksonlopez.dev/docs/mapper/) · [API Reference](https://ericksonlopez.dev/api-reference/mapper/)  
> 📚 **Repository Documentation Hub:** [https://github.com/ericksonlopezf/dotnet-mapper/tree/main/docs](https://github.com/ericksonlopezf/dotnet-mapper/tree/main/docs)

### 🎓 Executable C# Showcase (Samples: Levels 00 to 11)

The repository includes a fully compilable, progressive 12-level showcase project under [`samples/EricksonLopez.Mapper.Samples`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/README.md) (executable non-interactively via `dotnet run --project samples/EricksonLopez.Mapper.Samples/EricksonLopez.Mapper.Samples.csproj -c Release -- --all`):

| Level | Topic | Description | Source File |
|---|---|---|---|
| [**Level 00**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level00_ConceptualFoundation.cs) | **Conceptual & Invariant Foundation** | Conceptual foundations, compile-time Roslyn pipeline, and Native AOT rationale | [`Level00_ConceptualFoundation.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level00_ConceptualFoundation.cs) |
| [**Level 01**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level01_QuickStart.cs) | **Quick Start** | Installation, minimal setup, and convention-based partial method mapping | [`Level01_QuickStart.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level01_QuickStart.cs) |
| [**Level 02**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level02_CompleteConfiguration.cs) | **Complete Configuration & AOT JSON** | `[MapProperty]`, `[MapIgnore]`, `[MapNullFallback]`, `[ValueObject]`, `[MapValue]`, `[EnumMappingStrategy]`, `ShowcaseJsonContext` | [`Level02_CompleteConfiguration.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level02_CompleteConfiguration.cs) |
| [**Level 03**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level03_RealWorldScenarios.cs) | **Real-World Scenarios** | Nested object hierarchies, collections (`ImmutableArray`, `FrozenSet`, `FrozenDictionary`), and built-in type conversions | [`Level03_RealWorldScenarios.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level03_RealWorldScenarios.cs) |
| [**Level 04**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level04_AdvancedPipelinesAndTooling.cs) | **Advanced Pipelines & Tooling** | Positional records, `[MapFactory]`, `[MapDerivedType]`, `[Mapper] partial interface` (`*Impl`), and Roslyn Analyzers | [`Level04_AdvancedPipelinesAndTooling.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level04_AdvancedPipelinesAndTooling.cs) |
| [**Level 05**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level05_ExecutionMechanicsAndConcurrency.cs) | **Execution Mechanics & Concurrency** | Stateless thread safety, PLINQ batching, `CancellationToken`, and `ValueTask` projections | [`Level05_ExecutionMechanicsAndConcurrency.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level05_ExecutionMechanicsAndConcurrency.cs) |
| [**Level 06**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level06_FaultModelsAndRecovery.cs) | **Fault Models & Error Handling** | `ArgumentNullException`, `checked()` `OverflowException`, `Enum.IsDefined`, and `Result<T>` propagation | [`Level06_FaultModelsAndRecovery.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level06_FaultModelsAndRecovery.cs) |
| [**Level 07**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level07_HighThroughputAndScalability.cs) | **High-Throughput & Zero-Allocation** | Sustained throughput, `0 B` `Enum -> string` switch, and pre-sized `ImmutableArray<T>` builders | [`Level07_HighThroughputAndScalability.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level07_HighThroughputAndScalability.cs) |
| [**Level 08**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level08_CustomExtensibility.cs) | **Custom Extensibility** | `IConverter<in S, out D>` variance, `[UseConverter(Type)]`, `[UseConverter(FieldName)]`, DI seam replacement | [`Level08_CustomExtensibility.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level08_CustomExtensibility.cs) |
| [**Level 09**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level09_SatelliteAdapters.cs) | **Satellite Packages & Adapters** | `AddEricksonLopezMapperSamplesMappers()`, `DomainPrimitives`, `Result`, and `Mapster` bridge | [`Level09_SatelliteAdapters.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level09_SatelliteAdapters.cs) |
| [**Level 10**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level10_EnterpriseArchitecture.cs) | **Enterprise Architecture** | Clean Architecture boundaries, `[MapFactory]`, `[MapIgnoreSource]`, `Result<T>`, and AOT `JsonSerializerContext` | [`Level10_EnterpriseArchitecture.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level10_EnterpriseArchitecture.cs) |
| [**Level 11**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level11_ComprehensiveApiCoverage.cs) | **Comprehensive API Coverage Gate** | All 24 `ResultMappingExtensions` overloads, 4 `DomainPrimitives` converters, and all attribute metadata | [`Level11_ComprehensiveApiCoverage.cs`](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/samples/EricksonLopez.Mapper.Samples/Levels/Level11_ComprehensiveApiCoverage.cs) |

### 📖 Technical Reference & Architecture Guides

- [**Public API Inventory**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/showcase/api-inventory.md) — Exhaustive 9-column AST inventory of all 7 `src/` packages.
- [**Functional Map (Archetype I)**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/showcase/functional-map.md) — Formal 5-axis invariants and end-to-end compile/runtime transitions.
- [**Architecture & Mermaid Diagrams**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/architecture.md) — 6 AST-grounded Mermaid 12 diagrams (`flowchart`, `sequenceDiagram`, `stateDiagram-v2`, `classDiagram`).
- [**Architecture Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/architecture-guide.md) — Clean Architecture, CQRS, VSA, 3-stream Roslyn pipeline, and DI lifetimes.
- [**QuickStart Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/quickstart.md) — 5-minute introduction to static and DI mappers.
- [**Getting Started Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/getting-started.md) — Installation, `.csproj` setup, and generated code inspection.
- [**Best Practices Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/best-practices.md) — Canonical design and Native AOT recommendations.
- [**Architectural Decision Records (ADRs)**](https://github.com/ericksonlopezf/dotnet-mapper/tree/main/docs/adr) — 35 ADRs documenting architecture rationale (`ADR-000` to `ADR-022`) and permanent non-goals (`ADR-D01` to `ADR-D12`).
- [**Diagnostic Rules Reference**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/index.md) — Complete catalog of active rules (`ELM001`–`ELM030`) and retired IDs (`ELM019`–`ELM024`).
- [**Master Feature Matrix**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/master-feature-matrix.md) — Complete feature status, classification, and AOT/reflection compliance matrix.
- [**Feature Gaps & Rejections**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/feature-gaps.md) — Intentional boundaries and architectural non-goals.
- [**Cookbook & Practical Recipes**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/cookbook.md) — 29 production-ready recipes covering simple mappings to Native AOT pipelines.
- [**API Reference**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/api-reference.md) — 12-section Microsoft Learn specifications for all public attributes, interfaces, and extension methods.
- [**Performance & Tuning Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/performance.md) — Zero-allocation emission, collection pre-sizing, and Native AOT footprint.
- [**Benchmark Results & Methodology**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/benchmark-results.md) — BenchmarkDotNet methodology and reproduction instructions.
- [**Quality Gates & Mutation Testing**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/quality-gates.md) — 6-profile Stryker.NET thresholds, Roslyn diagnostic layers, and Native AOT validation ([mutation-score.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/mutation-score.md)).
- [**CI/CD Pipelines & Workflows**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/cicd.md) — GitHub Actions workflows, benchmark regression gate, and Sigstore/OIDC supply chain security.
- [**Troubleshooting**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/troubleshooting.md) & [**FAQ**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/faq.md) — Solutions for common compilation issues (`ELM001`–`ELM030`, `CS8795`, emitting files).
- [**Migration Guide**](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/migration-v3.md) — Step-by-step migration guide from AutoMapper, Mapster, and v2.x to v3.0.0.

---

## 📥 Installation

Install the main umbrella metapackage into your application or library project:

### 1. Core Package (Required)

```bash
# Umbrella package (Includes Abstractions and Roslyn Source Generator)
dotnet add package EricksonLopez.Mapper
```

### 2. Optional Framework & Domain Extensions

```bash
# DDD Domain Primitives converters (IDomainPrimitive, IStrongId)
dotnet add package EricksonLopez.Mapper.DomainPrimitives

# Functional Railway-Oriented Programming Result<T> extensions
dotnet add package EricksonLopez.Mapper.Result

# Bi-directional Mapster adapter bridge
dotnet add package EricksonLopez.Mapper.Mapster
```

### 3. Specialized Abstractions & Diagnostic Analyzers

```bash
# Standalone attributes and IConverter interface (for domain/contracts projects)
dotnet add package EricksonLopez.Mapper.Abstractions

# Roslyn Diagnostic Analyzers and automated CodeFix providers (ELM008, ELM009, ELM012)
dotnet add package EricksonLopez.Mapper.Analyzers
```

---

## 🚀 Quick Start

### 1. By-Convention Mapping & Explicit Nested Path Navigation

Define a `partial class` annotated with `[Mapper]`. The source generator synthesizes the method implementation at compile time:

```csharp
using System;
using EricksonLopez.Mapper;

public class Order
{
    public Guid Id { get; set; }
    public Customer Customer { get; set; } = new();
    public decimal TotalAmount { get; set; }
}

public class Customer
{
    public Address Address { get; set; } = new();
}

public class Address
{
    public string City { get; set; } = string.Empty;
}

public class OrderSummaryDto
{
    public Guid Id { get; set; }
    public string City { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

[Mapper]
public partial class OrderMapper
{
    [MapProperty("Customer.Address.City", nameof(OrderSummaryDto.City))]
    [MapProperty(nameof(Order.TotalAmount), nameof(OrderSummaryDto.Amount))]
    public partial OrderSummaryDto ToDto(Order source);
}

public static class QuickStartExample
{
    public static OrderSummaryDto Run(Order order)
    {
        var mapper = new OrderMapper();
        return mapper.ToDto(order);
    }
}
```

---

### 2. DDD Value Objects & Strongly Typed IDs

Map directly between Strongly Typed IDs / Value Objects and their underlying primitive types without custom converters:

```csharp
using System;
using EricksonLopez.Mapper;

[ValueObject]
public readonly record struct CustomerId(Guid Value);

[ValueObject]
public readonly record struct Money(decimal Amount);

public record CustomerEntity(CustomerId Id, string Name, Money Balance);
public record CustomerDto(Guid Id, string Name, decimal Balance);

[Mapper]
public partial class CustomerMapper
{
    // Automatically unwraps CustomerId.Value -> Guid and Money.Amount -> decimal
    public partial CustomerDto ToDto(CustomerEntity source);

    // Automatically wraps Guid -> CustomerId and decimal -> Money
    public partial CustomerEntity ToEntity(CustomerDto source);
}
```

---

### 3. Factory Method Construction & Invariant Safety

Instantiate rich domain entities with private constructors and validation logic using `[MapFactory]`:

```csharp
using System;
using EricksonLopez.Mapper;

public class AccountEntity
{
    public Guid Id { get; }
    public string Owner { get; }
    public decimal Balance { get; }

    private AccountEntity(Guid id, string owner, decimal balance)
    {
        Id = id;
        Owner = owner;
        Balance = balance;
    }

    public static AccountEntity Create(Guid id, string owner, decimal balance)
    {
        if (balance < 0) throw new ArgumentOutOfRangeException(nameof(balance), "Negative balance disallowed.");
        return new AccountEntity(id, owner, balance);
    }
}

public record CreateAccountRequest(Guid Id, string Owner, decimal Balance);

[Mapper]
public partial class AccountMapper
{
    [MapFactory("Create")]
    public partial AccountEntity MapToEntity(CreateAccountRequest request);
}
```

---

### 4. Enum Mapping Strategies & Explicit Member Overrides

Control enum matching semantics by name, by value, or with explicit member-by-member overrides:

```csharp
using EricksonLopez.Mapper;

public enum OrderState { Created, Processing, Dispatched, Cancelled }
public enum OrderStatusDto { New, InProgress, Shipped, Voided }

[Mapper]
public partial class StatusMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapEnumValue(OrderState.Created, OrderStatusDto.New)]
    [MapEnumValue(OrderState.Processing, OrderStatusDto.InProgress)]
    [MapEnumValue(OrderState.Dispatched, OrderStatusDto.Shipped)]
    [MapEnumValue(OrderState.Cancelled, OrderStatusDto.Voided)]
    public partial OrderStatusDto MapStatus(OrderState source);
}
```

---

### 5. Injected Constant & Computed Values

Inject literal C# expressions or compile-time constants into destination properties using `[MapValue]`:

```csharp
using System;
using EricksonLopez.Mapper;

public class OrderRecord
{
    public Guid Id { get; set; }
}

public class AuditRecord
{
    public Guid EntityId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public string Environment { get; set; } = string.Empty;
}

[Mapper]
public partial class AuditMapper
{
    [MapProperty(nameof(OrderRecord.Id), nameof(AuditRecord.EntityId))]
    [MapValue(nameof(AuditRecord.Operation), "\"ORDER_PROCESSED\"")]
    [MapValue(nameof(AuditRecord.Timestamp), "System.DateTime.UtcNow")]
    [MapValue(nameof(AuditRecord.Environment), "\"Production\"")]
    public partial AuditRecord ToAuditRecord(OrderRecord order);
}
```

---

## 💡 Core Use Cases

### Use Case 1: Clean Architecture / CQRS Handlers

Translate input DTOs into domain commands and aggregate roots into clean response view models inside `EricksonLopez.Mediator` command and query handlers:

```csharp
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mediator;

public sealed class CreateProductCommandHandler : ICommandHandler<CreateProductCommand, ProductResponseDto>
{
    private readonly ProductMapper _mapper;
    private readonly IProductRepository _repository;

    public CreateProductCommandHandler(ProductMapper mapper, IProductRepository repository)
    {
        _mapper = mapper;
        _repository = repository;
    }

    public async ValueTask<ProductResponseDto> Handle(CreateProductCommand command, CancellationToken ct)
    {
        Product product = _mapper.ToDomain(command);
        await _repository.SaveAsync(product, ct);
        return _mapper.ToResponseDto(product);
    }
}
```

---

### Use Case 2: Multi-Step Domain Aggregate Reconstitution

Reconstitute complex domain aggregates containing child entity collections and strongly typed identities without bypassing private constructor invariants:

```csharp
public class OrderAggregate
{
    public OrderId Id { get; }
    public CustomerId CustomerId { get; }
    public ImmutableArray<OrderLine> Lines { get; }

    private OrderAggregate(OrderId id, CustomerId customerId, ImmutableArray<OrderLine> lines)
    {
        Id = id;
        CustomerId = customerId;
        Lines = lines;
    }

    public static OrderAggregate Reconstitute(OrderId id, CustomerId customerId, ImmutableArray<OrderLine> lines)
        => new(id, customerId, lines);
}

[Mapper]
public partial class OrderReconstitutionMapper
{
    [MapFactory("Reconstitute")]
    public partial OrderAggregate Reconstitute(OrderPersistenceModel model);
    public partial OrderLine MapLine(OrderLineModel lineModel);
}
```

---

### Use Case 3: High-Throughput Batch Processing & PLINQ Pipelines

Leverage `static partial class` mappers for zero-allocation, thread-safe parallel processing across massive collections without DI container locks or delegate heap allocations:

```csharp
[Mapper]
public static partial class TelemetryDataMapper
{
    public static partial MetricTelemetryDto MapMetric(RawSensorReading reading);
}

// Zero-allocation parallel processing pipeline
public sealed class TelemetryPipeline
{
    public List<MetricTelemetryDto> ProcessBatch(IEnumerable<RawSensorReading> readings)
    {
        return readings
            .AsParallel()
            .WithDegreeOfParallelism(Environment.ProcessorCount)
            .Select(TelemetryDataMapper.MapMetric)
            .ToList();
    }
}
```

---

### Use Case 4: Entity Framework Core — Materialize First, Then Map in Memory (`ADR-D11`)

Per **[ADR-D11](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d11-no-iqueryable-projection.md)**, `EricksonLopez.Mapper` transforms objects **in memory** and is **NOT** an `IQueryable` SQL expression tree translator (`ProjectTo<T>()`). Never pass compiled `[Mapper]` methods inside EF Core `IQueryable<T>.Select(...)` queries, because EF Core cannot translate arbitrary C# methods into SQL.

Instead, select or materialize rows with `.AsNoTracking().ToListAsync(ct)` first, then map in memory with zero reflection or expression compilation overhead:

```csharp
[Mapper]
public static partial class CustomerProjectionMapper
{
    [MapProperty("Address.City", nameof(CustomerSummaryDto.City))]
    public static partial CustomerSummaryDto ToSummaryDto(Customer customer);
}

// In EF Core repository / query handler:
public sealed class CustomerRepository
{
    public async Task<List<CustomerSummaryDto>> GetSummariesAsync(MyDbContext context, CancellationToken ct)
    {
        // 1. Materialize entities from SQL first (or project scalar columns in SQL)
        List<Customer> customers = await context.Customers
            .AsNoTracking()
            .Include(c => c.Address)
            .ToListAsync(ct);

        // 2. Map materialized objects in memory using the compile-time static mapper
        var summaries = new List<CustomerSummaryDto>(customers.Count);
        foreach (Customer customer in customers)
        {
            summaries.Add(CustomerProjectionMapper.ToSummaryDto(customer));
        }

        return summaries;
    }
}
```

---

### Use Case 5: Polymorphic Hierarchy Mapping

Dispatch abstract base types and inheritance hierarchies to concrete DTOs at compile time using pattern-matching switch expressions:

```csharp
using EricksonLopez.Mapper;

public abstract record VehicleEntity(string Vin, decimal BasePrice);
public record CarEntity(string Vin, decimal BasePrice, int PassengerCount) : VehicleEntity(Vin, BasePrice);
public record TruckEntity(string Vin, decimal BasePrice, decimal CargoCapacityTons) : VehicleEntity(Vin, BasePrice);

public abstract record VehicleDto(string Vin, decimal BasePrice);
public record CarDto(string Vin, decimal BasePrice, int PassengerCount) : VehicleDto(Vin, BasePrice);
public record TruckDto(string Vin, decimal BasePrice, decimal CargoCapacityTons) : VehicleDto(Vin, BasePrice);

[Mapper]
public partial class FleetMapper
{
    [MapDerivedType(typeof(CarEntity), typeof(CarDto))]
    [MapDerivedType(typeof(TruckEntity), typeof(TruckDto))]
    public partial VehicleDto MapVehicle(VehicleEntity source);

    public partial CarDto MapCar(CarEntity source);
    public partial TruckDto MapTruck(TruckEntity source);
}
```

---

### Use Case 6: Railway-Oriented Programming (ROP) Result Monad Pipelines

Transform domain entities encapsulated inside `Result<T>` monads using functional projection extensions:

```csharp
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public async Task<Result<CustomerDto>> GetCustomerAsync(Guid id, CancellationToken ct)
{
    // Map synchronously or asynchronously across Result<T>, Task<Result<T>>, and ValueTask<Result<T>>
    Task<Result<CustomerEntity>> entityResultTask = _repository.FindByIdAsync(id, ct);
    
    return await entityResultTask.MapAsync(_customerMapper.ToDto);
}
```

---

## 🔌 Configuration & Integrations

### Dependency Injection & Assembly Scanning

Add `[assembly: GenerateMapperRegistration]` to any file in your project (e.g. `Program.cs` or `AssemblyInfo.cs`):

```csharp
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration]
```

In your ASP.NET Core `Program.cs`:

```csharp
var builder = WebApplication.CreateBuilder(args);

// Automatically registers accessible non-static [Mapper] classes in this assembly
// via TryAddSingleton (default) using an assembly-scoped method name (e.g. MyApp -> AddMyAppMappers)
// to prevent CS0121 collisions across multi-assembly Clean Architecture solutions.
builder.Services.AddMyAppMappers();
```

You can also customize the generated method name, class name, lifetime (`Singleton`, `Scoped`, `Transient`), or visibility (`IsPublic = false`):

```csharp
[assembly: GenerateMapperRegistration(
    MethodName = "AddApplicationMappers",
    Lifetime = MapperServiceLifetime.Scoped)]
```

---

### ASP.NET Core Minimal APIs & OpenAPI Metadata

Inject generated mappers directly into route handlers with full OpenAPI schema discovery:

```csharp
app.MapPost("/orders", (CreateOrderRequest request, OrderMapper mapper) =>
{
    Order order = mapper.ToEntity(request);
    // Persist and project to response DTO
    OrderSummaryDto response = mapper.ToSummaryDto(order);
    return Results.Ok(response);
})
.WithName("CreateOrder")
.Produces<OrderSummaryDto>(StatusCodes.Status200OK)
.ProducesProblem(StatusCodes.Status400BadRequest);
```

---

### Native AOT & JSON Serialization

Pair compile-time source-generated mappers with trim-safe `System.Text.Json` source generation for 100% Native AOT zero-warning deployments:

```csharp
using System.Text.Json.Serialization;

// In Program.cs:
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

[JsonSerializable(typeof(CreateOrderRequest))]
[JsonSerializable(typeof(OrderSummaryDto))]
public partial class AppJsonSerializerContext : JsonSerializerContext
{
}
```

---

### Assembly-Wide Defaults

Configure consistent mapping defaults across your entire assembly with `[assembly: MapperDefaults]`:

```csharp
using EricksonLopez.Mapper;

[assembly: MapperDefaults(
    StrictMapping = true,
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    EnumIgnoreCase = true
)]
```

---

### Functional Result Pattern Integration

The `EricksonLopez.Mapper.Result` package provides high-performance extensions for `EricksonLopez.Result`:

```csharp
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

Result<Order> orderResult = orderService.GetOrder(id);
Result<OrderDto> dtoResult = orderResult.Map(_mapper.ToDto);

// Asynchronous Task and ValueTask projection
Task<Result<Order>> asyncTask = orderService.GetOrderAsync(id);
Result<OrderDto> asyncDto = await asyncTask.MapAsync(_mapper.ToDto);

// Collection mapping
Result<IEnumerable<Order>> ordersResult = orderService.ListOrders();
Result<IReadOnlyList<OrderDto>> dtosResult = ordersResult.MapList(_mapper.ToDto);
```

---

### DDD Domain Primitives Integration

The `EricksonLopez.Mapper.DomainPrimitives` package integrates directly with `EricksonLopez.DomainPrimitives`:

```csharp
using EricksonLopez.Mapper.DomainPrimitives;

// Built-in converters automatically handle conversions:
var idConverter = new StrongIdToValueConverter<CustomerId, Guid>();
Guid rawGuid = idConverter.Convert(customerId);

var valueToPrimitive = new ValueToDomainPrimitiveConverter<string, EmailAddress>();
EmailAddress email = valueToPrimitive.Convert("user@example.com");
```

---

### Mapster Interoperability Bridge

The `EricksonLopez.Mapper.Mapster` package enables interop between `IConverter<S, D>` and Mapster:

> ⚠️ **Native AOT Note (ADR-007 / AOT-002):** Because Mapster relies on reflection and runtime dynamic code compilation internally, `EricksonLopez.Mapper.Mapster` is explicitly configured with `IsAotCompatible=false` and `IsTrimmable=false`. Its converters carry `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`. For 100% Native AOT zero-warning deployments, use pure compile-time source generated mappers.

```csharp
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.Mapster;
using Mapster;

public class SourceModel { public string Name { get; set; } = string.Empty; }
public class TargetModel { public string Name { get; set; } = string.Empty; }

public class CustomConverterImplementation : IConverter<SourceModel, TargetModel>
{
    public TargetModel Convert(SourceModel source) => new() { Name = source.Name.Trim() };
}

public static class MapsterInteropDemo
{
    public static TargetModel Run(SourceModel source)
    {
        // 1. Always pass an explicit, isolated TypeAdapterConfig instance (no GlobalSettings fallback)
        var config = new TypeAdapterConfig();
        IConverter<SourceModel, TargetModel> converter = new MapsterConverter<SourceModel, TargetModel>(config);
        TargetModel target = converter.Convert(source);

        // 2. Register an EricksonLopez.Mapper IConverter into Mapster's TypeAdapterConfig
        config.UseConverter(new CustomConverterImplementation());
        return target;
    }
}
```

---

### Roslyn Diagnostic Analyzers & Code Fixes

`EricksonLopez.Mapper` provides exhaustive compile-time diagnostics (`ELM001`–`ELM030`, with `ELM019`–`ELM024` permanently retired/reserved; see [Diagnostic Rules Reference](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/index.md)):

| Diagnostic ID | Severity | Category | Description | Automated Code Fix |
|---|---|---|---|---|
| **`ELM001`** | Error | Generator | Unmapped destination member under strict mapping | `[MapIgnore]` / `[MapProperty]` |
| **`ELM002`** | Error | Generator | Destination type has no accessible constructor or factory | — |
| **`ELM003`** | Error | Generator | Unsupported type conversion between source and destination | `AddPartialMappingMethodCodeFixProvider` |
| **`ELM004`** | Error | Generator | Nullable source (or element) mapped to non-nullable target | `[MapNullFallback]` |
| **`ELM005`** | Error | Generator | Ambiguous case-insensitive or diamond interface member match | `[MapProperty]` |
| **`ELM006`** | Error | Generator | Destination type lacks accessible constructor or settable properties | — |
| **`ELM007`** | Error | Generator | Ambiguous parameterized constructors | `[MapFactory]` |
| **`ELM008`** | Error | Analyzer | Prohibited reflection API (`System.Reflection`, `Activator`, `Marshal`, `FormatterServices`, `[UnsafeAccessor]`) | Manual removal |
| **`ELM009`** | Error | Analyzer | Prohibited C# `dynamic` keyword usage | Manual removal |
| **`ELM010`** | Error | Generator | Recursive circular mapping dependency detected | Restructure DTOs |
| **`ELM011`** | Warning | Generator | Abstract base type with potentially uncovered derived types | `[MapDerivedType]` |
| **`ELM012`** | Error | Analyzer | `[Mapper]` class/record (or enclosing type) is missing `partial` | `MakePartialCodeFixProvider` |
| **`ELM013`** | Error | Generator | Converter in `[UseConverter]` fails variance-aware `IConverter<S, D>` or ctor check | — |
| **`ELM014`** | Error / Warn | Generator | Enum member has no destination equivalent | `[MapEnumValue]` |
| **`ELM015`** | Warning | Generator | Narrowing numeric conversion potential overflow or precision loss | Explicit converter / widen type |
| **`ELM016`** | Warning | Generator | String-to-enum conversion runtime parsing risk (suppressible with `#pragma`) | Typed enums / `IConverter` |
| **`ELM017`** | Error | Generator | Factory method in `[MapFactory]` not found or incompatible | Verify method name / parameters |
| **`ELM018`** | Warning | Generator | Destination member targeted by duplicate `[MapProperty]` | Remove redundant attribute |
| **`ELM025`** | Warning | Generator | `decimal` to `float`/`double`/`Half` destroys base-10 precision | Keep `decimal` / `IConverter` |
| **`ELM026`** | Error | Generator | Invalid C# expression or identifier in mapping attribute | Supply valid expression / identifier |
| **`ELM027`** | Error | Generator | Unresolvable dotted path segment in `[MapProperty]` | Fix property path |
| **`ELM028`** | Error | Generator | Unsupported declaration (2-param `void` update, open generic, omitted `required` member, missing `IServiceCollection`) | Follow declaration contract |
| **`ELM029`** | Warning | Generator | Invalid or contradictory attribute usage (`[MapIgnore]`, `[MapValue]`, `[MapProperty]`) | Fix attribute configuration |
| **`ELM030`** | Warning | Generator | `DateTimeOffset` to `DateTime` loses offset (normalized via `.UtcDateTime`) | Keep `DateTimeOffset` / `IConverter` |

---

## 🧪 Testing & Quality

`EricksonLopez.Mapper` enforces continuous verification across multiple defensive testing tiers:

### Fluent Assertions & Living Specifications

Test suites verify generated mappers using declarative assertions and strictly adhere to **[ADR-021](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-021-test-naming-convention-and-ide1006.md)** using the Roy Osherove naming pattern:
$$\textbf{UnitOfWork\_StateUnderTest\_ExpectedBehavior}$$

```csharp
using AwesomeAssertions;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;
using Xunit;

public class CustomerMapperTests
{
    [Fact]
    public void ToDto_WhenEntityIsValid_ShouldMapAllProperties()
    {
        // Arrange
        var mapper = new CustomerMapper();
        var entity = new CustomerEntity(new CustomerId(Guid.NewGuid()), "Erickson", new Money(150.00m));

        // Act
        CustomerDto dto = mapper.ToDto(entity);

        // Assert
        dto.Should().NotBeNull();
        dto.Id.Should().Be(entity.Id.Value);
        dto.Name.Should().Be("Erickson");
        dto.Balance.Should().Be(150.00m);
    }

    [Fact]
    public async Task MapAsync_WhenEntityResultIsSuccess_ShouldProjectAsyncWithoutDeadlocks()
    {
        // Arrange
        var mapper = new CustomerMapper();
        Task<Result<CustomerEntity>> entityTask = Task.FromResult(
            Result<CustomerEntity>.Success(new CustomerEntity(new CustomerId(Guid.NewGuid()), "Erickson", new Money(150.00m))));

        // Act - Asynchronous non-blocking functional projection
        Result<CustomerDto> dtoResult = await entityTask.MapAsync(mapper.ToDto);

        // Assert
        dtoResult.IsSuccess.Should().BeTrue();
        dtoResult.Value.Name.Should().Be("Erickson");
    }
}
```

### Deterministic Snapshot Testing

All generated C# code and diagnostic messages are snapshot-tested using `Verify.SourceGenerators` (`Verify.Xunit`) to guarantee zero syntactic regressions and 100% deterministic output across operating systems.

### Mutation Testing Quality Gates (Stryker.NET)

Per [ADR-008](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-008-testing-metrics-and-mutation-exclusions.md), mutation testing runs across all **6 code-bearing packages** (matching the 6 canonical `stryker-*-config.json` profiles at repo root; the 0-code umbrella metapackage `EricksonLopez.Mapper.csproj` declares `<ExcludeFromStryker>true</ExcludeFromStryker>`). Overall measured score: **96.68%** (`3,877 / 4,010` killed — all 6 packages passing the universal `>= 95.00%` break threshold; see [docs/mutation-score.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/mutation-score.md)):

| Package Scope | Tier | High / Low / Break | Measured Score | Killed / Total | Status |
|---|---:|---:|---:|---:|---|
| `EricksonLopez.Mapper.Abstractions` | Tier 2 | `100 / 98 / 95%` | **100.00%** | 79 / 79 | ✅ HIGH |
| `EricksonLopez.Mapper.Result` | Tier 2 | `100 / 98 / 95%` | **100.00%** | 68 / 68 | ✅ HIGH |
| `EricksonLopez.Mapper.DomainPrimitives` | Tier 2 | `100 / 98 / 95%` | **100.00%** | 10 / 10 | ✅ HIGH |
| `EricksonLopez.Mapper.Mapster` | Tier 2 | `100 / 98 / 95%` | **100.00%** | 11 / 11 | ✅ HIGH |
| `EricksonLopez.Mapper.Analyzers` | Tier 3 | `100 / 98 / 95%` | **95.61%** | 806 / 843 | ✅ PASS |
| `EricksonLopez.Mapper.Generator` | Tier 4 | `100 / 98 / 95%` | **96.80%** | 2,903 / 2,999 | ✅ PASS |

### Native AOT CI Smoke Gate

The `aot-smoke-test.yml` workflow executes `dotnet publish -p:PublishAot=true` on `.NET 10 LTS` (`net10.0`) with zero warning tolerance (`TreatWarningsAsErrors=true`) and executes the linked native binary to assert runtime correctness.

---

## ⚡ Performance Benchmarks

> **Environment:** `BenchmarkDotNet v0.15.8`, `Windows 11 (10.0.26300.9974)`, `AMD Ryzen 7 9800X3D 4.70GHz`, `.NET SDK 10.0.403`, `.NET 10.0.14` (`X64 RyuJIT x86-64-v4`), `DefaultJob`.
> Strict equal-work equivalence across Manual, Generator, **Riok.Mapperly 4.3.1** (`[UseDeepCloning = true]`), **Mapster** (`10.0.16` in CPM; baseline reports measured on `10.0.13`/`10.0.16`), and **AutoMapper** (`17.0.0` in CPM; baseline reports measured on `16.3.0`/`17.0.0`). See [docs/benchmark-results.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/benchmark-results.md) for full reports across both `.NET 10.0.14` (Ryzen 7) and `.NET 10.0.16` (EPYC 9V45).

### 1. Core Mapping (`MappingBenchmarks`)

| Method                | Categories | Mean         | Error      | StdDev     | Median       | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------------------- |----------- |-------------:|-----------:|-----------:|-------------:|------:|--------:|-------:|-------:|----------:|------------:|
| Manual_Collection     | Collection | 1,406.155 ns | 15.0575 ns | 13.3481 ns | 1,402.627 ns |  1.00 |    0.01 | 0.1602 | 0.0038 |    8112 B |        1.00 |
| Generator_Collection  | Collection | 1,352.675 ns | 25.7772 ns | 22.8508 ns | 1,353.821 ns |  0.96 |    0.02 | 0.1602 | 0.0038 |    8112 B |        1.00 |
| Mapperly_Collection   | Collection |   214.845 ns |  4.2479 ns |  9.2346 ns |   211.531 ns |  0.15 |    0.01 | 0.1616 |      - |    8112 B |        1.00 |
| Mapster_Collection    | Collection | 1,209.678 ns | 23.3284 ns | 21.8214 ns | 1,203.011 ns |  0.86 |    0.02 | 0.1602 |      - |    8112 B |        1.00 |
| AutoMapper_Collection | Collection | 3,332.843 ns | 37.9120 ns | 31.6583 ns | 3,330.806 ns |  2.37 |    0.03 | 0.3319 |      - |   16656 B |        2.05 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Complex        | Complex    | 1,368.163 ns | 13.8995 ns | 12.3215 ns | 1,364.825 ns |  1.00 |    0.01 | 0.1640 |      - |    8256 B |        1.00 |
| Generator_Complex     | Complex    | 1,260.856 ns | 17.7384 ns | 13.8490 ns | 1,264.289 ns |  0.92 |    0.01 | 0.1640 | 0.0038 |    8256 B |        1.00 |
| Mapperly_Complex      | Complex    |   237.349 ns |  4.7293 ns |  8.6477 ns |   234.871 ns |  0.17 |    0.01 | 0.1645 |      - |    8256 B |        1.00 |
| Mapster_Complex       | Complex    | 1,232.838 ns | 23.3901 ns | 21.8791 ns | 1,227.158 ns |  0.90 |    0.02 | 0.1640 |      - |    8256 B |        1.00 |
| AutoMapper_Complex    | Complex    | 3,216.516 ns | 44.9418 ns | 42.0386 ns | 3,212.715 ns |  2.35 |    0.04 | 0.3319 | 0.0076 |   16800 B |        2.03 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Poco           | Poco       |     2.670 ns |  0.0188 ns |  0.0167 ns |     2.669 ns |  1.00 |    0.01 | 0.0006 |      - |      32 B |        1.00 |
| Generator_Poco        | Poco       |     2.725 ns |  0.0348 ns |  0.0272 ns |     2.717 ns |  1.02 |    0.01 | 0.0006 |      - |      32 B |        1.00 |
| Mapperly_Poco         | Poco       |     2.701 ns |  0.0456 ns |  0.0404 ns |     2.687 ns |  1.01 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapster_Poco          | Poco       |     3.167 ns |  0.0923 ns |  0.0864 ns |     3.138 ns |  1.19 |    0.03 | 0.0006 |      - |      32 B |        1.00 |
| AutoMapper_Poco       | Poco       |    26.021 ns |  0.5405 ns |  0.7399 ns |    26.428 ns |  9.74 |    0.28 | 0.0006 |      - |      32 B |        1.00 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Record         | Record     |     2.725 ns |  0.0423 ns |  0.0375 ns |     2.724 ns |  1.00 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Generator_Record      | Record     |     2.933 ns |  0.0385 ns |  0.0341 ns |     2.928 ns |  1.08 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapperly_Record       | Record     |     2.669 ns |  0.0352 ns |  0.0294 ns |     2.679 ns |  0.98 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapster_Record        | Record     |     5.579 ns |  0.0385 ns |  0.0321 ns |     5.573 ns |  2.05 |    0.03 | 0.0006 |      - |      32 B |        1.00 |
| AutoMapper_Record     | Record     |    24.760 ns |  0.2038 ns |  0.1907 ns |    24.716 ns |  9.09 |    0.14 | 0.0006 |      - |      32 B |        1.00 |

### 2. Value Objects, Polymorphism & Zero-Alloc `Enum -> string`

| Method                  | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------ |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| Manual_ValueObjects     |  3.288 ns | 0.0561 ns | 0.0525 ns |  1.00 |    0.02 | 0.0011 |      56 B |        1.00 |
| Generator_ValueObjects  |  3.100 ns | 0.0775 ns | 0.0725 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapperly_ValueObjects   |  3.099 ns | 0.0794 ns | 0.0743 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapster_ValueObjects    |  3.450 ns | 0.1000 ns | 0.0835 ns |  1.05 |    0.03 | 0.0011 |      56 B |        1.00 |
| AutoMapper_ValueObjects | 25.788 ns | 0.3295 ns | 0.3082 ns |  7.85 |    0.15 | 0.0011 |      56 B |        1.00 |

| Method                 | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| Manual_Polymorphic     |  23.75 ns | 0.201 ns | 0.179 ns |  1.00 |    0.01 | 0.0037 |     184 B |        1.00 |
| Generator_Polymorphic  |  22.42 ns | 0.197 ns | 0.165 ns |  0.94 |    0.01 | 0.0037 |     184 B |        1.00 |
| Mapperly_Polymorphic   |  26.09 ns | 0.380 ns | 0.337 ns |  1.10 |    0.02 | 0.0037 |     184 B |        1.00 |
| Mapster_Polymorphic    |  48.51 ns | 0.632 ns | 0.591 ns |  2.04 |    0.03 | 0.0036 |     184 B |        1.00 |
| AutoMapper_Polymorphic | 120.51 ns | 1.085 ns | 1.015 ns |  5.08 |    0.06 | 0.0036 |     184 B |        1.00 |

| Method                           | Mean      | Error     | StdDev    | Median    | Ratio | RatioSD | Allocated | Alloc Ratio |
|--------------------------------- |----------:|----------:|----------:|----------:|------:|--------:|----------:|------------:|
| Manual_ZeroAlloc_EnumToString    | 0.0038 ns | 0.0059 ns | 0.0055 ns | 0.0000 ns |     ? |       ? |         - |           ? |
| Generator_ZeroAlloc_EnumToString | 0.1965 ns | 0.0078 ns | 0.0073 ns | 0.1983 ns |     ? |       ? |         - |           ? |
| Mapperly_EnumToString            | 1.1903 ns | 0.0162 ns | 0.0152 ns | 1.1889 ns |     ? |       ? |         - |           ? |

---

## 🌐 Compatibility & Technical Matrix

### 1. Framework Support Matrix

| Package | Target Framework | Native AOT | Trimmable | Notes |
|---|:---:|:---:|:---:|---|
| **`EricksonLopez.Mapper`** | `net10.0` | ✅ | ✅ | Umbrella metapackage (`lib/net10.0/_._` + bundled analyzers) |
| **`EricksonLopez.Mapper.Abstractions`** | `net10.0` | ✅ | ✅ | Zero-dependency contracts & attributes (`net10.0`) |
| **`EricksonLopez.Mapper.DomainPrimitives`** | `net10.0` | ✅ | ✅ | Pure `.NET 10 LTS` (`EricksonLopez.DomainPrimitives.Abstractions 4.0.0`) |
| **`EricksonLopez.Mapper.Result`** | `net10.0` | ✅ | ✅ | Pure `.NET 10 LTS` (`EricksonLopez.Result 4.0.0`) |
| **`EricksonLopez.Mapper.Mapster`** | `net10.0` | ❌ No (Reflection) | ❌ No (Reflection) | Pure `.NET 10 LTS` dynamic migration bridge |
| **`EricksonLopez.Mapper.Generator`** | `netstandard2.0` | N/A | N/A | Build-time Roslyn Incremental Generator (`netstandard2.0` host contract) |
| **`EricksonLopez.Mapper.Analyzers`** | `netstandard2.0` | N/A | N/A | Build-time Roslyn Diagnostic Analyzer & CodeFix (`netstandard2.0` host contract) |

---

### 2. Built-in Type Conversion Matrix

| Source Type | Destination Type | Conversion Mechanism | Diagnostic Code |
|---|---|---|---|
| `T` | `T` (Same scalar/immutable type) | Direct C# assignment (`dest.Prop = source.Prop;`) | — |
| `int`, `short`, `byte` | `long`, `double`, `int` | Implicit numeric widening | — |
| `long`, `double` | `int`, `float` | `checked((int)source.Prop)` for integers / `(float)source.Prop` | `ELM015` (Warning) |
| `decimal` | `float`, `double`, `Half` | Explicit floating-point cast | `ELM025` (Warning) |
| `TEnum` | `string` | Zero-alloc exhaustive `nameof(...)` `switch` (`.ToString()` for `[Flags]`) | — |
| `string` | `TEnum` | `Enum.Parse<TEnum>(source.Prop, ignoreCase)` + `Enum.IsDefined` guard | `ELM016` (Warning) |
| `SourceEnum` | `TargetEnum` | `ByName` (`[Flags]` decomposition / `switch` / Gate 1) or `ByValue` (`Enum.IsDefined`) | `ELM014` (Strict) |
| `Guid` | `string` / `string` → `Guid` | `.ToString()` / `Guid.Parse(source.Prop)` | — |
| `DateTime` | `DateOnly` / `DateOnly` → `DateTime` | `DateOnly.FromDateTime(src)` / `.ToDateTime(TimeOnly.MinValue)` | — |
| `DateTime` | `DateTimeOffset` | `Kind`-aware UTC normalization (`Unspecified -> TimeSpan.Zero`, `Local -> ToUniversalTime()`) | — |
| `DateTimeOffset` | `DateTime` | `source.Prop.UtcDateTime` | `ELM030` (Warning) |
| `[ValueObject]` / `IStrongId` | Primitive (`Guid`, `decimal`, etc.) | Explicit opt-in unwrap (`src.Prop.{ValuePropertyName}`) and wrap (`new VO` / `Create`) | — |
| Collections | `T[]`, `List<T>`, `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableHashSet<T>`, `FrozenSet<T>` | Pre-sized imperative loop (mutable same-type collections are cloned) | — |
| Dictionaries | `Dictionary<K, V>`, `ImmutableDictionary<K, V>`, `FrozenDictionary<K, V>` | Pre-sized KVP iteration loop (preserving `Comparer`) | — |
| Nested Object | Nested Object DTO | Companion partial method call (`this.MapChild(src.Child)`) | — |
| Any Type | Any Type | `IConverter<in S, out D>` via `[UseConverter]` (cached `static readonly` for `Type`) | `ELM013` (Validation) |

> **Target Framework & Lifecycle Policy**: Pure `.NET 10` (`net10.0` Modern LTS) runtime floor with zero legacy polyfills and a Native AOT & trim-compatible core (`Partial` overall due to `EX-AOT-PARTIAL` on `EricksonLopez.Mapper.Mapster`) — alongside `.NET Standard 2.0` (`netstandard2.0`) exclusively for the Roslyn source generator (`EricksonLopez.Mapper.Generator`) and diagnostic analyzers (`EricksonLopez.Mapper.Analyzers`).

---

## 🏛️ Architecture & Design Principles

### Core Architectural Invariants

1. **Compile-Time Only**: All mapping logic is synthesized into clean, inspectable `*.g.cs` files during compilation. Zero runtime IL emit, zero dynamic method compilation.
2. **Zero-Reflection Invariant**: Absolute prohibition of `System.Reflection`, `Activator`, `Marshal`, or `dynamic` in runtime packages. Enforced via Roslyn Analyzer `ELM008`/`ELM009`.
3. **Native AOT & Trimming-First**: Zero trim or dynamic code warnings (`IL2026`, `IL3050`).
4. **Strict by Default**: Unmapped destination properties, missing constructors, and cyclic dependencies result in immediate compilation errors (`ELM001`–`ELM030`).
5. **DDD & Invariant Safety**: Domain models with private constructors are instantiated exclusively via factory methods (`[MapFactory]`). Explicit `[ValueObject]` types and strongly typed IDs are unwrapped/wrapped natively.

### When to Use vs. When NOT to Use

- **When to Use**: Use `EricksonLopez.Mapper` for Native AOT / trimmed `.NET 10` services, DDD aggregates with private constructors (`[MapFactory]`) or `[ValueObject]` / `IDomainPrimitive` / `IStrongId` types, railway-oriented `Result<T>` projections (`EricksonLopez.Mapper.Result`), and strict compile-time enforcement (`ELM001`–`ELM030`).
- **When NOT to Use**: Do **not** use for EF Core `IQueryable<T>.Select(...)` SQL expression translation (`ADR-D11`; materialize entities first, then map in memory), in-place instance mutation (`Map(src, dest)` — `ADR-D05`), circular object graphs (`ELM010`), or runtime convention-based `IMapper` reflection facades (`ADR-D12`). Use `EricksonLopez.Mapper.Mapster` only as a temporary migration bridge when runtime `TypeAdapterConfig` compatibility is required outside Native AOT.

---

### Roslyn Incremental Generator Pipeline

```mermaid
flowchart TD
    Start([Compilation Starts]) --> SyntaxFilter["Stream 1: Syntax Filter (Class / Interface / Record with [Mapper])"]
    SyntaxFilter --> SemanticTransform["Semantic Extraction: CodeGenerationModel (TypeMapping) & DiagnosticsModel"]
    SemanticTransform --> CacheCheck{"Incremental Cache: EquatableArray<T>"}
    CacheCheck -- Unchanged --> SkipGeneration[Reuse Cached *.g.cs Output]
    CacheCheck -- Changed --> EmitCode["CodeEmitter: Synthesize C# *.g.cs"]
    EmitCode --> RegisterOutput["context.AddSource: *.g.cs"]

    SemanticTransform --> DiagStream["Stream 2: Rehydrate DiagnosticsModel against CompilationProvider"]
    DiagStream --> ReportDiag["Report Diagnostics (ELM001-ELM030)"]

    Start --> DIFilter["Stream 3: [assembly: GenerateMapperRegistration]"]
    DIFilter --> DIEmit["DependencyInjectionEmitter: Synthesize Add{Assembly}Mappers()"]
    DIEmit --> RegisterDI["context.AddSource: {Assembly}MapperServiceCollectionExtensions.g.cs"]
```

---

### Compile-Time Generator State Machine

```mermaid
stateDiagram-v2
    [*] --> SyntaxDiscovery : "Roslyn Incremental Pipeline Detects [Mapper]"
    SyntaxDiscovery --> SemanticAnalysis : "Extract Declared Methods & Symbol Info"

    state SemanticAnalysis {
        [*] --> ParameterValidation : "Verify source & destination arity"
        ParameterValidation --> ConstructorResolution : "Resolve constructor / [MapFactory]"
        ConstructorResolution --> MemberBinding : "Match properties by convention / [MapProperty]"
    }

    SemanticAnalysis --> DiagnosticFailure : "Unmapped member / cycle / unsupported cast"
    SemanticAnalysis --> CodeSynthesis : "All members mapped & type-safe"

    state DiagnosticFailure {
        ELM001 : "Unmapped Destination Member (Strict)"
        ELM002_007 : "Constructor / Factory Mismatch"
        ELM004 : "Nullable-to-NonNullable Mismatch"
        ELM010 : "Circular Dependency Cycle"
    }

    DiagnosticFailure --> [*] : "Abort compilation with Diagnostic Error & CodeFix"

    state CodeSynthesis {
        EmitClass : "Synthesize partial class wrapper"
        EmitMethod : "Synthesize pure C# assignments & sub-mappers"
        EmitReturn : "Return instantiated destination instance"
    }

    CodeSynthesis --> ActiveCompilation : "Emit *.g.cs to Output Compilation"
    ActiveCompilation --> [*] : "Native AOT-ready zero-reflection binary"
```

---

### Property Resolution & Conversion Strategy Decision Tree

```mermaid
flowchart TD
    DestMember["For each destination member"] --> CheckIgnore{"Has [MapIgnore]?"}
    CheckIgnore -- "Yes" --> SkipMember["Exclude member"]
    CheckIgnore -- "No" --> CheckValue{"Has [MapValue]?"}
    CheckValue -- "Yes" --> EmitLiteral["Emit literal C# expression"]
    CheckValue -- "No" --> CheckPropertyOverride{"Has [MapProperty] override?"}

    CheckPropertyOverride -- "Yes" --> ResolveCustom["Search source by explicit custom name / deep path"]
    CheckPropertyOverride -- "No" --> ResolveConvention["Search source by case-insensitive name"]

    ResolveCustom --> MatchCheck{"Found in source?"}
    ResolveConvention --> MatchCheck

    MatchCheck -- "No" --> CheckStrict{"StrictMapping == true?"}
    CheckStrict -- "Yes" --> ELM001["Emit ELM001 Error: Unmapped Member"]
    CheckStrict -- "No" --> SkipMember

    MatchCheck -- "Yes" --> TypeCompatibility{"Are types compatible?"}
    TypeCompatibility -- "Same Primitive / Scalar" --> DirectAssign["Emit Direct Assignment"]
    TypeCompatibility -- "Widening Numeric" --> WideningAssign["Emit Implicit Widening"]
    TypeCompatibility -- "Narrowing Numeric" --> NarrowingAssign["Emit Explicit Cast + ELM015 Warning"]
    TypeCompatibility -- "Enum matching" --> EnumResolution["Emit Enum Strategy Cast / Switch"]
    TypeCompatibility -- "Temporal bridging" --> TemporalAssign["Emit DateOnly/DateTime/Offset Conversion"]
    TypeCompatibility -- "Value Object" --> VOWrap["Emit Wrap / Unwrap .Value"]
    TypeCompatibility -- "Collection target" --> CollectionLoop["Emit Pre-sized for/foreach Loop"]
    TypeCompatibility -- "Dictionary target" --> DictLoop["Emit KVP Iteration Loop"]
    TypeCompatibility -- "Sub-mapper exists" --> SubMapperCall["Emit sub-mapper invocation"]
    TypeCompatibility -- "[UseConverter] present" --> ConverterCall["Emit IConverter.Convert"]
    TypeCompatibility -- "Incompatible" --> ELM003["Emit ELM003 Error: Unsupported Conversion"]
```

---

## 🛡️ Best Practices & Anti-Patterns

| Scenario | ❌ Avoid | ✅ Recommended |
|---|---|---|
| **Compilation Strictness** | Disabling strict mapping globally with `StrictMapping = false` | Keeping strict mapping enabled (`StrictMapping = true`) to catch unmapped fields at build time |
| **Attribute Identifiers** | Magic string literals `[MapProperty("CustName", "Name")]` | Refactoring-safe identifiers `[MapProperty(nameof(Source.CustName), nameof(Dest.Name))]` |
| **Default Values** | Creating heavy `IConverter` classes for simple fallback values | Using inlined `[MapNullFallback(nameof(Dest.Price), "0m")]` |
| **Nested Mappers** | Scattering child mapping methods across separate mapper classes | Co-locating nested mapping methods within the same `[Mapper]` class for automatic linking |
| **Polymorphic Mapping** | Omitting derived types leading to runtime dispatch failures | Registering all concrete subtypes explicitly with `[MapDerivedType]` |
| **High-Throughput LINQ** | Instantiating mapper classes inside hot loops or LINQ queries | Using `static partial class` mappers for zero-allocation delegate caching |
| **Custom Converters** | Introducing I/O side effects or mutable state in `IConverter` | Keeping `IConverter<S, D>` implementations pure, stateless, and thread-safe |
| **DDD Value Objects** | Manually configuring explicit mappings for single-value records | Marking value objects with `[ValueObject]` for automatic compile-time wrap/unwrap |
| **Architecture Layering** | Leaking presentation DTOs directly into database entity mappings | Maintaining strict layer separation: `RequestDto -> Command -> Entity -> ResponseDto` |
| **Instance Mutation** | Attempting in-place mutation `Map(source, target)` | Generating clean, new immutable instances to preserve DDD invariants ([ADR-D05](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d05-no-existing-instance-mapping.md)) |

---

## ⚠️ Troubleshooting & Common Pitfalls

> [!CAUTION]
> **Permanent Architectural Non-Goals**: `EricksonLopez.Mapper` will **never** support:
> - Runtime reflection fallback ([ADR-001](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-001-source-generation-over-reflection.md), [ADR-007](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-007-aot-first-zero-tolerance.md))
> - Private member bypass via reflection / unsafe IL ([ADR-D02](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d02-no-private-member-bypass.md))
> - Mutating existing instances in-place (`Map(src, dest)`) ([ADR-D05](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d05-no-existing-instance-mapping.md))
> - Runtime `IQueryable` expression tree rewriting (`ProjectTo<T>`) ([ADR-D11](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d11-no-iqueryable-projection.md))
> - Generic runtime `IMapper` service facades ([ADR-D12](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/adr/adr-d12-no-imapper-generic-interface.md))

### 1. Compilation Error `ELM001`: Unmapped Destination Member
- **Cause**: A property in the destination type has no matching property name in the source type under strict mode.
- **Solution**: Apply `[MapProperty(nameof(Source.Old), nameof(Dest.New))]` if names differ, `[MapIgnore(nameof(Dest.Prop))]` if the member should be ignored, or `[MapValue(nameof(Dest.Prop), "default")]` to assign a default expression.

### 2. Compiler Error `CS8795`: Partial Method Implementation Missing
- **Cause**: Roslyn Source Generator did not emit code for your partial method.
- **Solution**:
  1. Ensure the containing class is annotated with `[Mapper]`.
  2. Ensure the containing class has the `partial` modifier (check for `ELM012`).
  3. Verify the method signature follows `public partial TDest MethodName(TSource source)`.
  4. Run `dotnet clean && dotnet build` to clear Roslyn incremental compilation caches.

### 3. Inspecting Generated C# Code on Disk
To view physical `*.g.cs` files synthesized by the source generator, enable compiler file emission in your `.csproj`:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

Synthesized files will appear under `obj/Generated/EricksonLopez.Mapper.Generator/`.

### 4. Nullability Mismatches (`ELM004`)
- **Cause**: A nullable source property (`string?`, `int?`) is mapped to a non-nullable target (`string`, `int`).
- **Solution**: Apply `[MapNullFallback(nameof(Dest.Prop), "\"N/A\"")]` or `[MapNullFallback(nameof(Dest.Number), "0")]`.

### 5. Prohibited Reflection & Dynamic Violations (`ELM008`, `ELM009`)
- **Cause**: Using `System.Reflection`, `Activator.CreateInstance`, or the `dynamic` keyword inside mapper classes.
- **Solution**: Remove runtime reflection and dynamic constructs. Use strongly-typed partial methods and concrete C# types.

### 6. Circular Reference Graphs (`ELM010`)
- **Cause**: Source or destination types contain self-referential or mutually circular navigation properties (e.g., `Parent.Children` -> `Child.Parent`). Because compile-time generators synthesize direct inline assignments without runtime object graph tracking dictionaries, circular dependencies would trigger infinite recursion.
- **Solution**: Break circular references by projecting to dedicated flat DTOs, or apply `[MapIgnore(nameof(ChildDto.Parent))]` on the back-reference navigation property.

### 7. Ambiguous Parameterized Constructors (`ELM007`)
- **Cause**: Destination type defines multiple public constructors with overlapping or ambiguous parameter signatures, preventing the generator from deterministically selecting an instantiation path.
- **Solution**: Explicitly designate the intended domain factory method using `[MapFactory("Create")]`, or ensure the target type exposes an unambiguous primary constructor.

---

## 🌐 Part of the EricksonLopez Ecosystem

**EricksonLopez.Mapper** is an integral part of the **EricksonLopez Enterprise Architecture Ecosystem**:

- 🧱 [**EricksonLopez.SharedKernel**](https://github.com/ericksonlopezf/dotnet-shared-kernel) — Foundational Domain Primitives, Specifications, and Domain Events.
- ⚡ [**EricksonLopez.Result**](https://github.com/ericksonlopezf/dotnet-result) — High-Performance Struct-Based Result Pattern & Telemetry Ecosystem.
- 🔍 [**EricksonLopez.Specification**](https://github.com/ericksonlopezf/dotnet-specification) — Composable, AOT-First Specification Pattern.
- 🗺️ **EricksonLopez.Mapper** — Compile-Time Source-Generated Native AOT Object Mapper *(this repository)*.
- 📨 [**EricksonLopez.Mediator**](https://github.com/ericksonlopezf/dotnet-mediator) — Zero-Allocation In-Process Mediator & Pipeline Ecosystem.
- 🏢 [**EricksonLopez.MultiTenancy**](https://github.com/ericksonlopezf/dotnet-multitenancy) — Multi-Tenant Isolation, Tenant Context, and PostgreSQL RLS Integration.
- 🛡️ [**EricksonLopez.Resilience**](https://github.com/ericksonlopezf/dotnet-resilience) — Enterprise Resilience Engine with Circuit Breakers & Rate Limiters.
- 💳 [**EricksonLopez.Transaction**](https://github.com/ericksonlopezf/dotnet-transaction) — Distributed Transaction Management & Outbox Pattern.

Explore the full ecosystem catalog at [ericksonlopez.dev](https://ericksonlopez.dev).

---

## 🤝 Contributing

Contributions, issues, and feature requests are welcome!

### Local Development Setup

1. **Prerequisites**:
   - [.NET 10.0 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
   - [PowerShell 7+](https://github.com/PowerShell/PowerShell)

2. **Clone and Build**:
   ```bash
   git clone https://github.com/ericksonlopezf/dotnet-mapper.git
   cd dotnet-mapper
   dotnet build
   ```

3. **Run Automated Test Suite**:
   ```bash
   dotnet test --nologo
   ```

4. **Run Mutation Testing**:
   ```powershell
   pwsh ./scripts/run-stryker.ps1
   ```

5. **Run Benchmarks**:
   ```bash
   dotnet run -c Release --project benchmarks/EricksonLopez.Mapper.Benchmarks
   ```

See [CONTRIBUTING.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/CONTRIBUTING.md), [CODE_OF_CONDUCT.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/CODE_OF_CONDUCT.md), [SECURITY.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/SECURITY.md), [SUPPORT.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/SUPPORT.md), and [GOVERNANCE.md](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/GOVERNANCE.md) for community guidelines.

---

## 📄 License

Distributed under the [MIT License](https://github.com/ericksonlopezf/dotnet-mapper/blob/main/LICENSE). Copyright © 2026 Erickson Lopez.
