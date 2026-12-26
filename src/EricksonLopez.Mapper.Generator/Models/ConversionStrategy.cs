// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

/// <summary>
/// Represents the compile-time strategy selected to convert a source value to a target type.
/// </summary>
// Excluded from coverage: Pure DTO record boilerplate.
[ExcludeFromCodeCoverage]
internal abstract record ConversionStrategy
{
    /// <summary>Assigns the source expression directly to the target without conversion.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record DirectAssignment() : ConversionStrategy;

    /// <summary>
    /// Represents a built-in type conversion that emits a specific expression template.
    /// The template uses {0} as placeholder for the source expression.
    /// Examples: "(long){0}", "{0}.ToString()", "Enum.Parse&lt;TargetEnum&gt;({0})", "Guid.Parse({0})".
    /// </summary>
    /// <param name="ExpressionTemplate">The expression template string containing {0} as a placeholder.</param>
    /// <param name="IsSourceNullable">Whether the source type is nullable.</param>
    /// <param name="IsTargetNullable">Whether the target type is nullable.</param>
    /// <param name="TargetNullableType">The fully qualified nullable target type name when nullable.</param>
    /// <param name="TargetIsValueType">Whether the unwrapped target type is a value type.</param>
    [ExcludeFromCodeCoverage]
    public sealed record BuiltinConversion(
        string ExpressionTemplate,
        bool IsSourceNullable = false,
        bool IsTargetNullable = false,
        string? TargetNullableType = null,
        bool TargetIsValueType = false) : ConversionStrategy;

    /// <summary>Invokes another generated or declared mapper method for nested object mapping.</summary>
    /// <param name="MethodName">The mapper method name.</param>
    /// <param name="IsSourceNullable">Whether the source type is nullable.</param>
    /// <param name="IsTargetNullable">Whether the target type is nullable.</param>
    /// <param name="MethodKey">The unique lookup key of the referenced mapper method.</param>
    /// <param name="SourceIsValueType">Whether the unwrapped source type is a value type.</param>
    /// <param name="TargetIsValueType">Whether the unwrapped target type is a value type.</param>
    /// <param name="TargetNullableType">The fully qualified nullable target type name when nullable.</param>
    [ExcludeFromCodeCoverage]
    public sealed record MapMethodInvocation(
        string MethodName,
        bool IsSourceNullable = false,
        bool IsTargetNullable = false,
        string MethodKey = "",
        bool SourceIsValueType = false,
        bool TargetIsValueType = false,
        string? TargetNullableType = null) : ConversionStrategy;

    /// <summary>Maps an enumerable or collection source to a target collection type.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record EnumerableMapping(
        ConversionStrategy ElementStrategy,
        string SourceElementType,
        string TargetElementType,
        bool IsArray,
        bool IsList,
        bool IsImmutableArray,
        bool SourceIsArray,
        bool SourceHasCount,
        bool IsHashSet = false,
        bool IsImmutableList = false,
        bool IsFrozenSet = false,
        bool SourceIsValueType = false,
        bool SourceIsImmutableArray = false,
        bool IsSourceNullable = false,
        bool IsTargetNullable = false,
        bool IsImmutableHashSet = false,
        bool IsReadOnlyCollection = false,
        bool PreserveComparer = false) : ConversionStrategy;

    /// <summary>Maps a dictionary source to a target dictionary type by converting keys and values.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record DictionaryMapping(
        ConversionStrategy KeyStrategy,
        ConversionStrategy ValueStrategy,
        string SourceKeyType,
        string TargetKeyType,
        string SourceValueType,
        string TargetValueType,
        bool SourceHasCount = false,
        bool IsSourceNullable = false,
        bool IsTargetNullable = false,
        bool IsImmutableDictionary = false,
        bool IsFrozenDictionary = false,
        bool SourceIsValueType = false,
        bool PreserveComparer = false) : ConversionStrategy;

    /// <summary>Maps a strongly-typed ID or value object by unwrapping or wrapping its underlying primitive.</summary>
    // ValueObjectKind: 0 = constructor, 1 = property unwrap (ValuePropertyName), 2 = direct cast
    [ExcludeFromCodeCoverage]
    public sealed record ValueObjectMapping(
        int Kind,
        ConversionStrategy InnerStrategy,
        string SourceInnerType,
        string TargetInnerType,
        bool IsSourceNullable = false,
        bool IsTargetNullable = false,
        bool SourceIsValueType = false,
        string ValuePropertyName = "Value",
        bool TargetIsValueType = false,
        string? TargetNullableType = null) : ConversionStrategy;

    /// <summary>Indicates that no viable conversion strategy exists between the source and target types.</summary>
    [ExcludeFromCodeCoverage]
    public sealed record Unsupported() : ConversionStrategy;
}
