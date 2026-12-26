# ADR-006: Nested and Collection Mapping Algorithms

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Enterprise domain models frequently contain nested object graphs and mutable or immutable collections (`List<T>`, `T[]`, `HashSet<T>`, `Dictionary<K,V>`, `ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableHashSet<T>`, `ImmutableDictionary<K,V>`, `FrozenSet<T>`, `FrozenDictionary<K,V>`). Naive assignment of mutable same-type collections causes aliasing corruption (mutating the mapped DTO mutates the source entity), while LINQ pipelines allocate closures and iterators.

## Decision

### 1. Nested Object Mapping & Null-Propagation
- Nested complex types invoke declared sibling mapping methods within the same mapper class (`this.MapAddress(source.Address)` or `MapAddress(source.Address)` for `static` mappers).
- Nullable nested sources targeting nullable destinations emit null-safe conditional expressions (`source.Address is not null ? MapAddress(source.Address) : null`).
- Cross-method and polymorphic cycles are rejected at compile time via `ELM010`.

### 2. Mutable Collection Cloning vs. Immutable Direct Assignment
- **Containers are evaluated before `DirectAssignment`**: Same-type mutable collections (`List<T> -> List<T>`, `T[] -> T[]`, `T[][] -> T[][]`, `HashSet<T> -> HashSet<T>`, `Dictionary<K,V> -> Dictionary<K,V>`) are **deep-cloned** via pre-sized imperative loops (preserving `source.Comparer` on sets/dictionaries) so source and destination never alias mutable backing storage.
- **Immutable same-type collections** (`ImmutableArray<T>`, `ImmutableList<T>`, `ImmutableHashSet<T>`, `FrozenSet<T>`, `ImmutableDictionary<K,V>`, `FrozenDictionary<K,V>`) safely use direct assignment (with `!IsDefault` guard for `ImmutableArray<T>`).

### 3. Pre-Sized Imperative Collection Builders (Zero LINQ Allocations)
The generator emits imperative `for`/`foreach` loops with capacity pre-sizing and **zero** discarded temporary `new List<T>()` allocations:

| Target Collection Type | Generation Strategy (v3.0.0) |
|---|---|
| `T[]` / `T[][]` | `new Target[len]` + indexed `for` loop (`_i{n}` unique per nesting depth) |
| `List<T>` / `IList<T>` / `ICollection<T>` / `IReadOnlyList<T>` / `IReadOnlyCollection<T>` / `IEnumerable<T>` | Pre-sized `new List<Target>(count)` + imperative `foreach` loop |
| `ReadOnlyCollection<T>` | Pre-sized `new List<Target>(count)` wrapped in `new ReadOnlyCollection<Target>(list)` |
| `HashSet<T>` | Pre-sized `new HashSet<Target>(count, comparer)` + `.Add(...)` |
| `FrozenSet<T>` | Pre-sized `new HashSet<Target>(count)` + `FrozenSet.ToFrozenSet(builder[, comparer])` |
| `ImmutableArray<T>` | `ImmutableArray.CreateBuilder<Target>(count)` + `.ToImmutable()` |
| `ImmutableList<T>` | `ImmutableList.CreateBuilder<Target>()` + `.ToImmutable()` |
| `ImmutableHashSet<T>` | `new HashSet<Target>(count)` + `ImmutableHashSet.ToImmutableHashSet(builder[, comparer])` |
| `Dictionary<K,V>` / `IDictionary<K,V>` / `IReadOnlyDictionary<K,V>` | Pre-sized `new Dictionary<K,V>(count[, comparer])` + `foreach` assignment |
| `ImmutableDictionary<K,V>` | `new Dictionary<K,V>(count)` + `ImmutableDictionary.ToImmutableDictionary(builder[, comparer])` |
| `FrozenDictionary<K,V>` | `new Dictionary<K,V>(count)` + `FrozenDictionary.ToFrozenDictionary(builder[, comparer])` |

### 4. Non-Nullable Destination Initialization Guarantee
Non-nullable collection/dictionary destinations are never initialized to `null!` (`CS8601`-free under `<Nullable>enable</Nullable>`); when source is `null` or `IsDefault`, they initialize to `Array.Empty<T>()`, `new List<T>()`, `ImmutableArray<T>.Empty`, `FrozenSet<T>.Empty`, `FrozenDictionary<K,V>.Empty`, `ImmutableDictionary<K,V>.Empty`, etc.

## Consequences

### Positive
- Eliminates mutable aliasing bugs across `List<T>`, `T[]`, `HashSet<T>`, and `Dictionary<K,V>`.
- Zero LINQ closure allocations and zero `Nullable=enable` compiler warnings.
