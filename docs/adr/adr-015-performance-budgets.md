# ADR-015: Build-Time and Runtime Performance Budgets

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Compile-time code generation must avoid both build-time bottlenecks (quadratic cycle checks, cache invalidation on comments) and parasitic runtime allocations (boxing generics, per-call converter allocations, discarded collection builders, or `Enum.ToString()` heap strings).

## Decision

### 1. Runtime Budget (`0` Parasitic Allocations)
- **Cached `[UseConverter(typeof(T))]` Instances**: Emitted as `private static readonly` fields on the generated mapper class so repeated calls incur **0 B** converter allocation.
- **Zero-Allocation `Enum -> string`**: Non-flags enums emit exhaustive `switch` expressions returning compile-time `nameof(...)` string literals (**0 B** heap allocation), falling back to `.ToString()` only for `[Flags]` or undefined values.
- **Zero-Boxing `DomainPrimitives`**: `DomainPrimitiveToValueConverter`, `StrongIdToValueConverter`, `ValueToDomainPrimitiveConverter`, and `ValueToStrongIdConverter` guard nulls with `if (default(T) is null && source is null)` — emitting **zero `box !0`** IL instructions for struct IDs like `Guid` or `int`.
- **Zero Discarded Collection Builders**: Non-nullable `List<T>`, `HashSet<T>`, and `Dictionary<K,V>` targets never pre-allocate a discarded `new List<T>()` before reassignment.
- **Zero `IL2026`/`IL3050` Warnings** in core packages under Native AOT and Full Trimming.

### 2. Compiler / IDE Budget
- **3-Stream Incremental Cache Isolation**: Comment/whitespace edits above a mapper leave `CodeGenerationModel` `Cached`/`Unchanged` ([ADR-002](adr-002-incremental-generator-stability.md)).
- **$O(V + E)$ `CycleDetector`**: Linear-time DFS cycle detection with `HashSet<string>` color marking (< 10 ms even on depth-30 diamond DAGs).

## Consequences

### Positive
- Zero avoidable heap allocations in emitted mapping paths and satellite converters.
- Predictable sub-10 ms graph cycle checks on deep enterprise DTO hierarchies.
