# Best Practices: `EricksonLopez.Mapper`

> Canonical engineering guidelines for designing reflection-free, Native AOT-safe object mapping layers with `EricksonLopez.Mapper`.

---

## 1. Keep Domain Entities Pure (`Clean Architecture`)
- Define `[Mapper]` classes and interfaces exclusively in the **Application**, **Infrastructure**, or **Presentation** layer.
- Never reference `EricksonLopez.Mapper` attributes inside your `Domain` assembly; use `[MapFactory]`, `[MapProperty]`, and `[MapIgnoreSource]` on the mapper side instead.

## 2. Prefer Strict Mode & Explicit Refactoring-Safe Identifiers
- Keep `StrictMapping = true` (default) across all domain and public API boundaries so missing destination bindings fail compilation (`ELM001`) rather than drifting silently at runtime.
- Use `nameof(...)` inside `[MapProperty]`, `[MapIgnore]`, `[MapIgnoreSource]`, `[MapValue]`, `[MapNullFallback]`, `[MapFactory]`, and `[UseConverter(nameof(_field))]`.

## 3. Choose the Right Mapper Form & DI Lifetime
- **Stateless Mappers**: Prefer `static partial class` mappers when no DI dependencies are needed (`0 B` DI lookup overhead, direct method group usage in LINQ and `Result.Map`).
- **Instance / Interface Mappers**: Use `[assembly: GenerateMapperRegistration]` for `Add{SanitizedAssemblyName}Mappers()`. Match `MapperServiceLifetime` (`Singleton`, `Scoped`, `Transient`) to any injected `IConverter` dependencies to prevent captive dependencies.

## 4. Materialize Database Queries Before Mapping (`ADR-D11`)
- `EricksonLopez.Mapper` runs strictly in memory (`0` `IQueryable` expression translation). Materialize rows first (e.g., `.AsNoTracking().ToListAsync(ct)`), then map in memory.

## 5. Pair Mappers with Source-Generated JSON (`JsonSerializerContext`)
- For Native AOT (`<PublishAot>true</PublishAot>`), map to immutable `sealed record` DTOs and serialize with a `System.Text.Json.Serialization.JsonSerializerContext`.
- Avoid `EricksonLopez.Mapper.Mapster` in Native AOT targets (`IsAotCompatible=false`, `IL2026`/`IL3050`).

---

## Related Documentation
- [Architecture & AST Diagrams](architecture.md)
- [Cookbook](cookbook.md)
- [Diagnostic Rules Reference](rules/index.md)
