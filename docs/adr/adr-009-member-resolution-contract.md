# ADR-009: Member Resolution, Explicit Value Objects, and Diamond Interface Contract

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Deterministic member resolution requires explicit boundaries around property matching, inheritance hierarchies, and domain Value Object unwrapping/wrapping so unrelated DTOs with a `.Value` property are never accidentally hijacked.

## Decision

### 1. Public Properties and Constructor/Factory Parameters Only
The mapping contract inspects **public readable/writable properties** and **public constructor / `[MapFactory]` parameters**. Public fields are excluded ([ADR-D01](adr-d01-no-field-mapping.md)).

### 2. Member Resolution Precedence
For each destination member or parameter:
1. **Explicit `[MapValue]` or `[MapProperty]` override** (validated via `ELM026`, `ELM027`, `ELM018`).
2. **Exact name match** (`StringComparison.Ordinal`).
3. **Case-insensitive match** (`StringComparison.OrdinalIgnoreCase`).
4. **Ambiguity detection (`ELM005`)**: Multiple source properties matching case-insensitively — **including diamond interface inheritance** (`interface IC : IA, IB` declaring colliding properties) — emit `ELM005`.
5. **Unmatched handling**: Emits `ELM001` under `StrictMapping = true`, or `ELM028` if the omitted destination member is `required` even under `StrictMapping = false`.
6. **`[MapperIgnore]` inheritance**: `[MapperIgnore]` has `Inherited = true` and walks `OverriddenProperty` chains.

### 3. Explicit Value Object Opt-In (No Heuristic Hijacking)
Automatic Value Object wrapping/unwrapping **requires explicit opt-in** via `[ValueObject]` or a verified `EricksonLopez.DomainPrimitives` interface (`IDomainPrimitive<,>`, `IStrongId<,>`, `IEntityId<>`) with a single unwrapped value property:
- Arbitrary classes or DTOs that merely happen to expose a `.Value` property are **never** treated as Value Objects.
- Captures the actual property name (`ValuePropertyName`, e.g., `Amount` on `Money(decimal Amount)`), supports `static Create(TValue)` when constructors are `private`, and guards against recursive `Value` cycles (`ELM003`, zero `StackOverflowException`).

## Consequences

### Positive
- Eliminates accidental hijacking of DTOs with `.Value` properties and fixes `CS0229` on diamond interfaces.
- Supports custom property names on `[ValueObject]` types (e.g., `Money(decimal Amount)`).
