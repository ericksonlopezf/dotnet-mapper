# ADR-D06: Automatic Reverse Mapping Rejected

## Status
Rejected (Permanent Non-Goal)

## Date
2026-08-13 (Updated: v3.0.0)

## Decision

Auto reverse mapping (generating `B → A` automatically from a declared `A → B`) is **rejected**.

## Rationale

1. **Semantic asymmetry** — `Domain → DTO` unwraps Value Objects. `DTO → Domain` constructs them. These are not symmetric operations.
2. **Implicit behavior** — A developer reading the mapper class cannot know a reverse mapping exists without checking AutoMapper configuration.
3. **Explicit is better** — Declaring both directions explicitly makes the code self-documenting and maintainable.

## Example of the Asymmetry

```csharp
// Domain → DTO: unwraps VO
source.Email.Value → dto.Email (string)

// DTO → Domain: reconstructs VO with validation
dto.Email (string) → new Email(dto.Email) // may throw if invalid
```
Auto-reversing cannot handle this semantic difference.

## Non-Goals Index

See [ADR-000: Non-Goals and Rejections](adr-000-non-goals-and-rejections.md) for the complete non-goals catalog.
