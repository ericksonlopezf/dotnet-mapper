# ADR-019: Modern and Immutable Collection Mapping Support

## Status
Accepted (Updated for v3.0.0)

## Date
2026-09-04 (Updated: 2026-12-10)

## Context

Modern `.NET 10 LTS` applications rely on `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableHashSet<T>`, `ImmutableDictionary<K,V>`, `FrozenSet<T>`, and `FrozenDictionary<K,V>` across read models and domain aggregates.

## Decision

Support direct compile-time mapping for all modern immutable and frozen collections (plus `Span<T>`/`ReadOnlySpan<T>` sources):

1. **`ImmutableArray<T>`**: Checked before `IReadOnlyCollection<T>`; uses `ImmutableArray.CreateBuilder<T>(count)` + `.ToImmutable()` (and guards `!source.IsDefault` when reading `ImmutableArray<T>` sources).
2. **`ImmutableList<T>`**: Uses `ImmutableList.CreateBuilder<T>()` + `.ToImmutable()`.
3. **`ImmutableHashSet<T>`**: Populates pre-sized `HashSet<T>` and finalizes via `ImmutableHashSet.ToImmutableHashSet(builder[, source.Comparer])`.
4. **`FrozenSet<T>`**: Populates pre-sized `HashSet<T>` and finalizes via `FrozenSet.ToFrozenSet(builder[, source.Comparer])`.
5. **`ImmutableDictionary<K,V>`**: Populates pre-sized `Dictionary<K,V>` and finalizes via `ImmutableDictionary.ToImmutableDictionary(builder[, source.Comparer])`.
6. **`FrozenDictionary<K,V>`**: Populates pre-sized `Dictionary<K,V>` and finalizes via `FrozenDictionary.ToFrozenDictionary(builder[, source.Comparer])`.
7. **Same-Type Immutable Assignment**: Direct copy when source and target are identical immutable types (with `!IsDefault` check for `ImmutableArray<T>`), whereas mutable same-type collections (`List<T>`, `T[]`, `HashSet<T>`, `Dictionary<K,V>`) are always deep-cloned ([ADR-006](adr-006-collection-and-nested-mapping.md)).

## Consequences

### Positive
- Complete coverage of `System.Collections.Immutable` and `System.Collections.Frozen` with comparer preservation.
- Zero `NullReferenceException` on `default(ImmutableArray<T>)`.
