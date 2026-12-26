// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

/// <summary>
/// Represents the compile-time strategy selected to instantiate a mapping target type.
/// </summary>
// Excluded from coverage: Pure DTO record boilerplate.
[ExcludeFromCodeCoverage]
internal abstract record ConstructionStrategy
{
    /// <summary>Instantiates the target type via a parameterless constructor and object initializer.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record ObjectInitializer() : ConstructionStrategy;

    /// <summary>Instantiates the target type via a parameterized constructor.</summary>
    /// <param name="Parameters">The ordered constructor parameter mappings.</param>
    [ExcludeFromCodeCoverage]
    public sealed record ParameterizedConstructor(EquatableArray<ParameterMapping> Parameters) : ConstructionStrategy;

    /// <summary>Instantiates the target type via a static factory method.</summary>
    /// <param name="MethodName">The factory method name.</param>
    /// <param name="Parameters">The ordered factory method parameter mappings.</param>
    [ExcludeFromCodeCoverage]
    public sealed record FactoryMethod(string MethodName, EquatableArray<ParameterMapping> Parameters) : ConstructionStrategy;

    /// <summary>Indicates that no viable construction strategy was found for the target type.</summary>
    /// <param name="Reason">The diagnostic reason describing why construction is unsupported.</param>
    [ExcludeFromCodeCoverage]
    public sealed record Unsupported(string Reason) : ConstructionStrategy;
}
