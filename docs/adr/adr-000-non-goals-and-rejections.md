# ADR-000: Non-Goals, Rejections, and Satellite Package Boundaries

## Status
Accepted (Updated for v3.0.0)

## Date
2026-09-04 (Updated: 2026-12-10)

## Context

`EricksonLopez.Mapper` is strictly designed as an **AOT-First, Zero-Reflection, Zero-Overhead** source generator mapper. Every core abstraction and compiler rule must remain free of third-party runtime coupling while allowing optional, opt-in ecosystem satellite packages.

## Permanent Non-Goals

See the individual rejection records (`ADR-D01` through `ADR-D12`) for full rationale:

1. **No Public Field Mapping** ([ADR-D01](adr-d01-no-field-mapping.md)) — Public properties and constructor/factory parameters only; field-only targets fail with `ELM006` under `StrictMapping = true`.
2. **No Private Member Bypass** ([ADR-D02](adr-d02-no-private-member-bypass.md)) — No reflection/IL/unsafe-accessor bypass (`ELM008` blocks `[UnsafeAccessor]` and `FormatterServices`); use `[MapFactory]`.
3. **No Automatic Implicit Flattening** ([ADR-D03](adr-d03-no-automatic-flattening.md)) — Explicit dotted paths via `[MapProperty("A.B.C", "C")]` only.
4. **No Circular Mapping Graphs** ([ADR-D04](adr-d04-no-circular-mapping.md)) — Cycles fail at compile time with `ELM010`.
5. **No In-Place Existing Instance Mutation** ([ADR-D05](adr-d05-no-existing-instance-mapping.md)) — `void Map(src, dest)` is rejected with `ELM028`.
6. **No Automatic Reverse Mapping** ([ADR-D06](adr-d06-no-reverse-mapping.md)) — Forward and reverse mappings must be declared explicitly.
7. **No Global Naming Conventions** ([ADR-D07](adr-d07-no-naming-conventions.md)) — Explicit `[MapProperty]` overrides only.
8. **No Global Mutable Converter Registry** ([ADR-D08](adr-d08-no-global-converter-registry.md)) — Per-method/class `[UseConverter]` only.
9. **No Attribute-Based Conditional Mapping** ([ADR-D09](adr-d09-no-conditional-mapping.md)) — Use `partial` helper methods for custom conditional logic.
10. **No Before/After Map Lifecycle Hooks** ([ADR-D10](adr-d10-no-before-after-hooks.md)) — Callers orchestrate cross-cutting steps explicitly.
11. **No `IQueryable` / `Expression` SQL Projections** ([ADR-D11](adr-d11-no-iqueryable-projection.md)) — Materialize ORM queries (`ToListAsync()`) before in-memory mapping.
12. **No Generic Runtime `IMapper` Facade** ([ADR-D12](adr-d12-no-imapper-generic-interface.md)) — Strongly typed mapper classes or `[Mapper] public partial interface` declarations only.

## Satellite Package Boundary Policy (v3.0.0)

- **Core Hermeticity**: `EricksonLopez.Mapper.Abstractions` has **zero external NuGet runtime dependencies**, and `EricksonLopez.Mapper.Generator` never couples itself to `Result<T>`, `DomainPrimitives`, or `Mapster` assemblies.
- **Explicit `[ValueObject]` / Interface Opt-In**: The generator supports explicit `[ValueObject]` types and verified `IDomainPrimitive<,>` / `IStrongId<,>` / `IEntityId<>` contracts without taking a binary dependency on `EricksonLopez.DomainPrimitives`.
- **Optional Satellite Packages**: Ecosystem integrations are isolated in separate opt-in packages:
  - `EricksonLopez.Mapper.DomainPrimitives` — Zero-boxing `IConverter<,>` implementations for `IDomainPrimitive<,>` and `IStrongId<,>`.
  - `EricksonLopez.Mapper.Result` — Functional projection extensions (`Map`, `MapAsync`, `MapList`, `MapListAsync`) for `EricksonLopez.Result`.
  - `EricksonLopez.Mapper.Mapster` — Explicit-config (`TypeAdapterConfig`) interoperability bridge for gradual migrations (marked `IsAotCompatible=false`, `IsTrimmable=false`).
