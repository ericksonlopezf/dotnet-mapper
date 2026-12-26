# Frequently Asked Questions (FAQ): `EricksonLopez.Mapper`

---

### 1. Why doesn't `EricksonLopez.Mapper` support `mapper.Map(source, existingDestination)`?
By architectural decision ([ADR-D05](adr/adr-d05-no-existing-instance-mapping.md)), mutating existing instances in-place bypasses domain invariants, breaks `init`-only / positional `record` immutability, and risks partial-mutation corruption. Two-parameter `void` update methods are rejected at compile time with `ELM028`.

### 2. Why can't I use `[Mapper]` methods inside EF Core `IQueryable<T>.Select(...)`?
Per [ADR-D11](adr/adr-d11-no-iqueryable-projection.md), `EricksonLopez.Mapper` synthesizes direct imperative C# rather than runtime `Expression<Func<...>>` trees. Materialize entities first with `.AsNoTracking().ToListAsync(ct)`, then map in memory.

### 3. Why is there no generic `IMapper.Map<TSource, TDest>(source)` service?
Per [ADR-D12](adr/adr-d12-no-imapper-generic-interface.md), a generic `IMapper` requires a runtime `Dictionary<(Type, Type), Delegate>` registry that degrades AOT trimming and hides missing mappings until runtime. Strongly typed partial methods guarantee `O(1)` direct calls and build-time verification.

### 4. Why does `EricksonLopez.Mapper.Mapster` emit `IL2026` / `IL3050` warnings?
Mapster relies internally on runtime reflection and dynamic code generation. `EricksonLopez.Mapper.Mapster` explicitly declares `IsAotCompatible=false`, `IsTrimmable=false`, `[RequiresUnreferencedCode]`, and `[RequiresDynamicCode]` so migrations are explicit and Native AOT binaries remain protected.

### 5. How do I inspect the generated `*.g.cs` C# source files?
Add `<EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>` to your `.csproj` and check `obj/Generated/EricksonLopez.Mapper.Generator/`.

---

## Related Documentation
- [Troubleshooting Guide](troubleshooting.md)
- [Diagnostic Rules Reference](rules/index.md)
- [Feature Gaps & Non-Goals](feature-gaps.md)
