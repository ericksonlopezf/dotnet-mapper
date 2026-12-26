// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level00_ConceptualFoundation : ILevel
{
    public int LevelNumber => 0;

    public string Title => "Conceptual & Invariant Foundation";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 00: Conceptual & Invariant Foundation");
        Console.WriteLine("========================================================================");
        Console.WriteLine("Problem Solved:");
        Console.WriteLine("  Runtime reflection mappers incur JIT warm-up overhead, boxing, IL2026/IL3050");
        Console.WriteLine("  trimming hazards, silent unmapped-member drift, and DDD invariant bypass.");
        Console.WriteLine();
        Console.WriteLine("EricksonLopez.Mapper Archetype I Invariants:");
        Console.WriteLine("  1. Compile-Time Synthesis: Roslyn emits inspectable *.g.cs assignments.");
        Console.WriteLine("  2. Zero Reflection (ELM008/ELM009): System.Reflection & dynamic are forbidden.");
        Console.WriteLine("  3. Pure Projection (ADR-D05 / ELM028): Returns new instances; zero in-place mutation.");
        Console.WriteLine("  4. Strict Build Gate (ELM001-ELM030): Unmapped targets fail compilation by default.");
        Console.WriteLine("  5. Native AOT & Trimming-First: PublishAot=true with zero IL2xxx/IL3xxx warnings.");
        Console.WriteLine();

        var source = new ConceptualOrder(Guid.NewGuid(), "ORD-1001", 249.50m);
        var handWritten = new ConceptualOrderDto(source.Id, source.Code, source.Total);
        var generated = ConceptualOrderMapper.ToDto(source);

        if (handWritten != generated)
        {
            throw new InvalidOperationException("Generated mapper output diverged from hand-written C# parity.");
        }

        Console.WriteLine($"  Parity Check Passed: {generated.Code} -> {generated.Total:C}");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

public sealed record ConceptualOrder(Guid Id, string Code, decimal Total);

public sealed record ConceptualOrderDto(Guid Id, string Code, decimal Total);

[Mapper]
public static partial class ConceptualOrderMapper
{
    /// <summary>Projects a <see cref="ConceptualOrder"/> into a <see cref="ConceptualOrderDto"/>.</summary>
    public static partial ConceptualOrderDto ToDto(ConceptualOrder source);
}
