# EricksonLopez.Mapper — Executable Showcase

Canonical **Showcase** project (`EricksonLopez.Mapper.Samples`) for the `EricksonLopez.Mapper` ecosystem.

This executable console application demonstrates 100% of the public API surface across all 7 `src/` packages (`EricksonLopez.Mapper`, `Abstractions`, `DomainPrimitives`, `Result`, `Mapster`, `Generator`, and `Analyzers`) using a progressive 12-level architecture (`Level 00` through `Level 11`).

---

## Running the Showcase

### Non-Interactive CI / Batch Mode (`--all` or `-a`)
```bash
dotnet run --project samples/EricksonLopez.Mapper.Samples/EricksonLopez.Mapper.Samples.csproj -c Release -- --all
```

### Interactive Menu Mode
```bash
dotnet run --project samples/EricksonLopez.Mapper.Samples/EricksonLopez.Mapper.Samples.csproj -c Release
```

---

## Progressive Levels (`Levels/Level00`..`Level11`)

| Level | File | Topic | Key Public Contracts |
|---|---|---|---|
| **00** | [`Levels/Level00_ConceptualFoundation.cs`](Levels/Level00_ConceptualFoundation.cs) | Conceptual & Invariant Foundation | Compile-time parity vs reflection mappers, `ADR-D05`, AOT invariants |
| **01** | [`Levels/Level01_QuickStart.cs`](Levels/Level01_QuickStart.cs) | Quick Start | `[Mapper]`, `[MapProperty]` dot-path & `nameof` |
| **02** | [`Levels/Level02_CompleteConfiguration.cs`](Levels/Level02_CompleteConfiguration.cs) | Complete Configuration & AOT Serialization | `StrictMapping = false`, `[MapIgnore]`, `[MapIgnoreSource]`, `[MapperIgnore]`, `[MapNullFallback]`, `[MapValue]`, `[ValueObject]`, `[EnumMappingStrategy]`, `[MapEnumValue]`, `[Flags]`, `ShowcaseJsonContext` |
| **03** | [`Levels/Level03_RealWorldScenarios.cs`](Levels/Level03_RealWorldScenarios.cs) | Real-World Domain Scenarios | Nested sub-mappers, `Guid`/`enum`/`DateTime`/`DateOnly`/`DateTimeOffset` conversions, `T[]`, `ImmutableArray<T>`, `HashSet<T>`, `FrozenSet<T>`, `FrozenDictionary<K, V>` |
| **04** | [`Levels/Level04_AdvancedPipelinesAndTooling.cs`](Levels/Level04_AdvancedPipelinesAndTooling.cs) | Advanced Pipelines & Compile-Time Tooling | Positional records, `[MapFactory]`, `[MapDerivedType]`, `[Mapper] partial interface` (`*Impl`), `Generator` + `Analyzers` (`ELM008`, `ELM009`, `ELM012`) |
| **05** | [`Levels/Level05_ExecutionMechanicsAndConcurrency.cs`](Levels/Level05_ExecutionMechanicsAndConcurrency.cs) | Execution Mechanics & Concurrency | Stateless `static partial` PLINQ batching, `Task.WhenAll`, `CancellationToken`, `ValueTask` projections |
| **06** | [`Levels/Level06_FaultModelsAndRecovery.cs`](Levels/Level06_FaultModelsAndRecovery.cs) | Fault Models & Error Handling | `ArgumentNullException`, `checked()` `OverflowException` (`ELM015`), `Enum.IsDefined` guard, `Result<T>` short-circuit |
| **07** | [`Levels/Level07_HighThroughputAndScalability.cs`](Levels/Level07_HighThroughputAndScalability.cs) | High-Throughput & Zero-Allocation | 1M iterations throughput, `0 B` `Enum -> string` switch, pre-sized `ImmutableArray<T>` builder |
| **08** | [`Levels/Level08_CustomExtensibility.cs`](Levels/Level08_CustomExtensibility.cs) | Custom Extensibility & DI Seam Replacement | `IConverter<in TSource, out TDestination>` variance, `[UseConverter(Type)]`, `[UseConverter(FieldName)]`, `services.Replace` |
| **09** | [`Levels/Level09_SatelliteAdapters.cs`](Levels/Level09_SatelliteAdapters.cs) | Official Satellite Packages & Adapters | `[assembly: GenerateMapperRegistration]`, `DomainPrimitives` (4 converters), `Result`, `Mapster` |
| **10** | [`Levels/Level10_EnterpriseArchitecture.cs`](Levels/Level10_EnterpriseArchitecture.cs) | Enterprise Reference Architecture | Clean Architecture (`Domain` <- `Application` <- `Infrastructure` <- `Presentation`), `[MapFactory]`, `[MapIgnoreSource]`, `Result`, `ShowcaseJsonContext` |
| **11** | [`Levels/Level11_ComprehensiveApiCoverage.cs`](Levels/Level11_ComprehensiveApiCoverage.cs) | Comprehensive Public API Coverage Gate | All 24 `ResultMappingExtensions` overloads, `DomainPrimitives` null guards, all attribute metadata properties, `MapsterConverter` edge guards |

---

## Supporting Files

- [`ILevel.cs`](ILevel.cs) — Uniform executable level contract (`LevelNumber`, `Title`, `RunAsync()`).
- [`Program.cs`](Program.cs) — Dual-mode `--all` / interactive runner with `Console.IsInputRedirected` and `Console.IsOutputRedirected` guards.
- [`Support/AssemblyConfig.cs`](Support/AssemblyConfig.cs) — `[assembly: MapperDefaults]` and `[assembly: GenerateMapperRegistration]`.
- [`Support/ShowcaseJsonContext.cs`](Support/ShowcaseJsonContext.cs) — Source-generated Native AOT `JsonSerializerContext`.

---

## Documentation Links

- [API Inventory](../../docs/showcase/api-inventory.md)
- [Functional Map](../../docs/showcase/functional-map.md)
- [Architecture & Mermaid 12 Diagrams](../../docs/architecture.md)
- [Cookbook](../../docs/cookbook.md)
- [API Reference](../../docs/api-reference.md)
