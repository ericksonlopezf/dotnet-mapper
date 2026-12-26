# ADR-004: Strict Mapping Engine and Compile-Time Diagnostics

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

Silent mapping drift — forgetting to map a newly added DTO property or silently dropping a `required` member — is a leading source of runtime bugs in traditional mappers.

## Decision

Adopt a **Fail-Fast at Compile-Time** philosophy with Strict Mode enabled by default (`StrictMapping = true`).

### 1. Configuration Precedence
Effective `StrictMapping` and enum settings resolve strictly in order:
$$\textbf{Method} > \textbf{Mapper Class/Interface} > \textbf{Assembly } (\texttt{[assembly: MapperDefaults]})$$

### 2. Strict Mode Member Guarantees
In Strict Mode (`StrictMapping = true`), every destination member or constructor/factory parameter **must** be satisfied via:
1. Convention match (exact `Ordinal`, then case-insensitive `OrdinalIgnoreCase`, or `ELM005` on ambiguity).
2. Explicit `[MapProperty("source", "dest")]` (validated via `ELM018` and `ELM027`).
3. Explicit `[MapValue("dest", "expr")]` (validated via `ELM026`).
4. Explicit `[MapIgnore("dest")]` (emitting `ELM029` if destination member does not exist or conflicts with `[MapProperty]`).

If left unhandled, the generator emits **`ELM001`** (Error).

### 3. Invariants That Cannot Be Weakened by `StrictMapping = false`
Even when `StrictMapping = false` is configured:
- **`ELM004` (Nullability Mismatch)** is **NEVER** suppressed — mapping `T?` to `T` (including collection element nullability) always requires `[MapNullFallback]` or matching nullability.
- **`required` destination members** cannot be silently dropped by `StrictMapping = false`, `[MapIgnore]`, or `[MapIgnoreSource]` — omitting a `required` member emits **`ELM028`** instead of letting the compiler fail opaquely with `CS9035`.

## Consequences

### Positive
- Eliminates silent data loss and `CS9035` surprises across refactoring.
- Null-safety guarantees hold unconditionally across strict and non-strict mappers.

### Negative
- Explicit `[MapIgnore]` or `[MapNullFallback]` annotations are required when omitting optional destination properties or converting nullable values.
