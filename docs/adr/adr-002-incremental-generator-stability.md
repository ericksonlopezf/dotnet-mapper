# ADR-002: Incremental Generator Stability and Modular Pipeline Architecture

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Roslyn incremental generators degrade IDE responsiveness and cause memory leaks if they retain reference types (`ISymbol`, `Compilation`, `SyntaxNode`, `Location`) across pipeline stages, or if diagnostic locations (`FilePath`, `Line`, `Column`) are embedded inside code-generation models (causing whitespace/comment edits above a mapper with warnings to invalidate emitted source). Furthermore, monolithic generator files (>800 LOC) impair maintainability.

## Decision

### 1. Strict Value-Equatable Models & `EquatableArray<T>`
- All pipeline models are immutable `sealed record` types with structural value equality.
- Collections in pipeline models MUST use `EquatableArray<T>`, which normalizes `default(ImmutableArray<T>)` to `ImmutableArray<T>.Empty` across `Equals`, `GetHashCode`, `Count`, indexer, and `AsSpan()`.
- Zero `ISymbol`, `Compilation`, `SyntaxNode`, or `Location` references cross incremental pipeline boundaries.

### 2. Three-Stream Incremental Architecture
`MapperGenerator.cs` (<160 LOC) orchestrates three isolated incremental streams:
1. **Stream 1 — Code Generation (`CodeGenerationModel` / `TypeMapping`)**: Extracted via `ForAttributeWithMetadataName("EricksonLopez.Mapper.MapperAttribute", ...)` with **zero** `CompilationProvider` dependency and **zero** `FilePath`/`Line`/`Column`/`DiagnosticInfo` fields. Drives `CodeEmitter`. Whitespace or comment edits leave `TypeMapping` `Cached` / `Unchanged`.
2. **Stream 2 — Diagnostics (`DiagnosticsModel`)**: Rehydrates `DiagnosticInfo` spans independently against `CompilationProvider` via `DiagnosticLocationHelper.ReportDiagnostics`.
3. **Stream 3 — Assembly DI Registration (`DiRegistrationOptions`)**: Extracts `[assembly: GenerateMapperRegistration]` via `SyntaxProvider.CreateSyntaxProvider`, checks `IServiceCollection` presence (`ELM028` if missing), and drives `DependencyInjectionEmitter`.

### 3. Modular `Pipeline/*.cs` Single-Responsibility Architecture
The generator enforces a strict **one top-level type per file** invariant partitioned into cohesive units:
- `MapperGenerator.cs`: Slim 3-stream orchestrator.
- `Pipeline/*.cs`: `MapperExtractor`, `AssemblyAttributeExtractor`, `MethodSignatureCollector`, `MethodAttributeParser`, `ConstructionResolver`, `FactoryOverloadResolver`, `PolymorphismResolver`, `MemberMappingResolver`, `ParameterMappingResolver`, `AttributeValidator`, `EnumAttributeHelper`, `CrossMapperCycleScanner`, `DiagnosticLocationHelper`, `SymbolTypeHelpers`, `MethodMappingContext`.
- `MemberResolutionEngine.cs` & `PropertyPathResolution.cs`: Member discovery, diamond interface checks, and dotted path resolution.
- `ConversionStrategyFactory.cs`: Type conversion strategy resolution.
- `CycleDetector.cs`: $O(V + E)$ Tarjan/DFS cycle detection across intra-mapper and cross-mapper dependencies.
- `CodeEmitter.cs` & `DependencyInjectionEmitter.cs`: Deterministic C# source emission.
- `Models/*.cs`: One-type-per-file immutable pipeline records.

## Consequences

### Positive
- Inserting comments or whitespace above mappers (even mappers emitting warnings) keeps `CodeGenerationModel` 100% `Cached`/`Unchanged`.
- Zero IDE memory leaks and sub-millisecond incremental updates.
- Clean SRP separation across `Pipeline/*.cs` and `Models/*.cs`.

### Negative
- All source locations and diagnostic metadata must be serialized into lightweight `DiagnosticInfo` value records before Stream 2 rehydration.
