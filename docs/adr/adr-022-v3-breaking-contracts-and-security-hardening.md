# ADR-022: v3.0.0 Breaking Contracts, Multi-Assembly DI, and Security Hardening

## Status
Accepted

## Date
2026-12-16

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Forensic recertification identified unavoidable source- and binary-breaking API, security, DI, and satellite package defects over NuGet baseline **`2.0.0`** with no safe backwards-compatible fallback. Per SemVer 2.0, all packages advance together from baseline `2.0.0` to **`v3.0.0`**.

## Decision

### 1. `EricksonLopez.Mapper.Abstractions` NRT & Variance (`ABS-001`, `ABS-002`)
- `UseConverterAttribute.ConverterType` changed from `Type` (`= null!`) to `Type?` to honestly reflect construction via `UseConverterAttribute(string)`.
- All attribute constructors validate non-null / non-whitespace arguments (`ArgumentNullException` / `ArgumentException`).
- `MapperIgnoreAttribute` sets `Inherited = true` and targets `Property | Field | Parameter`.
- `IConverter<in TSource, out TDestination>` enables contravariant input and covariant output variance, enforced with variance-aware assignability in `ELM013`.

### 2. Multi-Assembly DI Registration (`DI-001`)
- `GenerateMapperRegistrationAttribute` gains `MethodName`, `ClassName`, `Lifetime` (`MapperServiceLifetime` enum in `Abstractions`), and `IsPublic` (`true` by default).
- Default emitted registration method is `Add{SanitizedAssemblyName}Mappers` on `{SanitizedAssemblyName}MapperServiceCollectionExtensions` using `TryAddSingleton` / `TryAddScoped` / `TryAddTransient` (eliminating `CS0121` across multi-assembly Clean Architecture solutions and captive dependencies).
- Inaccessible (`private`/`protected`/`file`) mappers are skipped; missing `IServiceCollection` emits `ELM028`.

### 3. Attribute AST Injection Guard (`SEC-002`)
- `[MapValue]`, `[MapNullFallback]`, `[MapFactory]`, and `[UseConverter(string)]` are strictly validated via Roslyn `SyntaxFactory.ParseExpression` (full-span single-expression check) and `SyntaxFacts.IsValidIdentifier`, rejecting breakout payloads with **`ELM026`**.

### 4. `EricksonLopez.Mapper.Mapster` Isolation (`MAPS-001`)
- Removed parameterless `MapsterConverter()` constructor (`TypeAdapterConfig.GlobalSettings` fallback) to eliminate cross-tenant config contamination. Consumers MUST pass an explicit `TypeAdapterConfig` (`new MapsterConverter<S, D>(config)`).
- Marked `IsAotCompatible=false` and `IsTrimmable=false` with `[RequiresUnreferencedCode]` and `[RequiresDynamicCode]`.

### 5. Satellite, Upstream `4.0.0`, and Pure `.NET 10 LTS` Alignment (`RESM-001`, `DOMP-001`, `PKG-004`)
- Pure `net10.0` (`LangVersion 14.0`) runtime floor across `EricksonLopez.Mapper`, `Abstractions`, `DomainPrimitives`, `Mapster`, and `Result` (`0` `netstandard2.0`/`net8.0`/`net9.0` runtime assets); `netstandard2.0` preserved exclusively on `EricksonLopez.Mapper.Analyzers` and `EricksonLopez.Mapper.Generator` for Roslyn `5.9.0` compiler host compatibility.
- `EricksonLopez.Mapper.Result`: Added type-inferable `MapList` / `MapListAsync` overloads for concrete and interface collections; pinned `EricksonLopez.Result` dependency to `4.0.0`.
- `EricksonLopez.Mapper.DomainPrimitives`: Eliminated `box !0` struct boxing, added `ValueToStrongIdConverter<TValue, TStrongId>`, pinned `EricksonLopez.DomainPrimitives.Abstractions` to `4.0.0`, and aligned generic constraints (`where TPrimitive : struct, ...`, `where TStrongId : struct, ...`).
- `PublicApiAnalyzers` (`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`) enabled across all 6 code-bearing packages.

## Consequences

### Positive
- Eliminates AST code injection, multi-assembly `CS0121`, captive DI dependencies, and Mapster global state leaks.
- Enables polymorphic `IConverter<in, out>`, zero-warning `PublicApiAnalyzers` tracking, and SemVer continuity from NuGet `2.0.0` to `3.0.0`.
