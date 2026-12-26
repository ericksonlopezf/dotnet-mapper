# Performance & Tuning Guide: `EricksonLopez.Mapper`

> For full empirical BenchmarkDotNet methodology and CSV reports, see [`docs/benchmark-results.md`](benchmark-results.md).

---

## 1. Core Performance Guarantees

1. **Zero Runtime Reflection & Zero IL Emit**: All property copies, constructor invocations, factory calls, and polymorphic dispatches are synthesized into direct C# at compile time (`*.g.cs`).
2. **Zero-Allocation `Enum -> string` Switch**: Non-`[Flags]` enum-to-string conversions emit exhaustive `switch` expressions returning compile-time `nameof(...)` string literals (`0 B` heap allocation).
3. **Pre-Sized Collection & Dictionary Cloning**: Target arrays, `List<T>`, `ImmutableArray<T>`, `HashSet<T>`, `FrozenSet<T>`, `Dictionary<K, V>`, and `FrozenDictionary<K, V>` use counted pre-allocation loops with comparer preservation.
4. **Zero-Boxing DDD Value Wrappers**: `[ValueObject]` and `EricksonLopez.Mapper.DomainPrimitives` converters operate directly on `readonly record struct` primitives without `object` boxing.
5. **Cached Stateless `[UseConverter(Type)]`**: Type-based converters are instantiated once into `private static readonly` fields rather than allocated per call.

---

## 2. Why Generated Code Achieves Zero Overhead

`EricksonLopez.Mapper` emits plain, deterministic C# code during compilation:

```csharp
// Generated implementation for: public partial UserDto Map(User source)
public partial UserDto Map(User source)
{
    if (source == null) throw new ArgumentNullException(nameof(source));
    return new UserDto
    {
        Name = source.Name,
        Email = source.Email,
        Age = source.Age
    };
}
```

Because the emitted code contains no reflection, dynamic proxies, or lambda delegates:
- **JIT Inlining**: The .NET JIT compiler can inline small mapping methods directly into the caller's stack frame.
- **Hardware Acceleration**: The compiler can vectorize sequential memory copies using AVX-512/AVX2 registers.
- **Null Safety Branch Prediction**: Simple null ternary checks are optimized via Profile-Guided Optimization (PGO).

---

## 3. Collection Pre-Sizing Optimization

When mapping collections, resizing buffers dynamically causes repeated heap reallocations. `EricksonLopez.Mapper` automatically pre-sizes collections whenever the source count is knowable:

```csharp
// 1. For List<T> targets:
var result = new List<UserDto>(source.Count);
foreach (var item in source)
{
    result.Add(this.Map(item));
}
return result;

// 2. For ImmutableArray<T> targets:
var builder = ImmutableArray.CreateBuilder<UserDto>(source.Count);
foreach (var item in source)
{
    builder.Add(this.Map(item));
}
return builder.ToImmutable();
```

> **Zero LINQ Policy**: The generator never emits `.Select().ToList()` in generated mapping code, completely eliminating `IEnumerator<T>` state machine allocations and closure captures.

---

## 4. Value Object Unwrapping Performance

For Domain-Driven Design Value Objects marked with `[ValueObject]` or verified `IDomainPrimitive`/`IStrongId` interfaces:

```csharp
// Direct scalar unwrap (0 heap allocations)
dto.CustomerId = source.CustomerId.Value;

// Direct scalar wrap (0 heap allocations for readonly record struct)
entity.CustomerId = new CustomerId(dto.CustomerId);
```

In addition:
- `[UseConverter(typeof(T))]` instances are cached as `private static readonly` fields (0 B per-call allocation).
- Non-flags `Enum -> string` conversions emit exhaustive `switch` expressions returning compile-time `nameof(...)` literals (0 B heap allocation).
- `EricksonLopez.Mapper.DomainPrimitives` guards nulls without boxing generic value-type IDs (`if (default(T) is null && source is null)`).

---

## 5. Static Mappers for Hot Paths

When mappers are declared `static partial`, method calls bypass virtual dispatch tables and DI service lookups:

```csharp
// In high-throughput serialization pipelines:
var dto = FastOrderMapper.Map(order);

[Mapper]
public static partial class FastOrderMapper
{
    public static partial OrderDto Map(Order source);
}
```

**Recommended Use Cases for Static Mappers:**
- High-frequency event ingestion loops
- Post-materialization database row-to-entity transformation (for example, Dapper `QueryAsync<Order>()`)
- In-memory `IEnumerable<T>` LINQ `.Select(FastOrderMapper.Map)` pipelines (after `.AsEnumerable()` or `.ToListAsync()`; per [`ADR-D11`](adr/adr-d11-no-iqueryable-projection.md), generated static methods are compiled IL rather than `System.Linq.Expressions.Expression` trees and **cannot** be translated to SQL inside EF Core `IQueryable<T>.Select(...)` queries)

---

## 6. NativeAOT Memory Footprint

Because `EricksonLopez.Mapper` generates statically discoverable C# code:
- The .NET IL Linker aggressively trims unused framework assemblies.
- Data structures are laid out contiguously in native memory.
- Startup RSS (Resident Set Size) memory is minimized for container and serverless deployments.

---

## Related Documentation
- [Benchmark Results & Methodology](benchmark-results.md)
- [Executable Showcase Level 07](../samples/EricksonLopez.Mapper.Samples/Levels/Level07_HighThroughputAndScalability.cs)
