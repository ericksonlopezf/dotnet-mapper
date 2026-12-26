# ADR-D11: IQueryable Projection Rejected

## Status
Rejected (Permanent Non-Goal)

## Date
2026-08-13 (Updated: v3.0.0)

## Decision

`IQueryable<T>.ProjectTo<TDto>()` and `Expression<Func<T, TDto>>` generation are **rejected**.

## Rationale

1. **AOT incompatibility** — Expression Trees compiled at runtime (`Expression.Compile()`) are not AOT-safe.
2. **ORM coupling** — Projection requires EF Core-specific LINQ provider knowledge. This violates Single Responsibility.
3. **Version coupling** — EF Core changes its expression tree interpretation across versions.

## Scope Boundary

EricksonLopez.Mapper transforms **objects in memory**. It does not generate SQL or LINQ expressions. ORM projection is the responsibility of the DAL/repository layer.

## Non-Goals Index

See [ADR-000: Non-Goals and Rejections](adr-000-non-goals-and-rejections.md) for the complete non-goals catalog. Always materialize EF Core queries (for example, `.AsNoTracking().ToListAsync()`) before invoking compile-time mappers in memory.

## Impact vs Competitors

AutoMapper's `ProjectTo<T>()` is its most popular feature for EF Core users. We accept this as a competitive disadvantage for EF Core-heavy projects, as it's fundamentally incompatible with our AOT-first philosophy.
