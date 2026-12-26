// Copyright © Erickson Lopez. MIT License.
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

/// <summary>
/// Represents the resolved metadata for a flattened or nested property path expression.
/// </summary>
internal sealed class PropertyPathResolution
{
    /// <summary>Gets the Roslyn type symbol of the terminal property in the resolved member path.</summary>
    public ITypeSymbol LeafType { get; }

    /// <summary>Gets a value indicating whether any intermediate or leaf segment in the path is nullable.</summary>
    public bool IsPathNullable { get; }

    /// <summary>Gets the C# member-access expression string (with null-conditional operators where appropriate).</summary>
    public string FormattedPath { get; }

    /// <summary>Gets the unescaped C# identifier name of the terminal property.</summary>
    public string LeafPropertyName { get; }

    /// <summary>
    /// Creates a resolved property-path descriptor for source emission.
    /// </summary>
    /// <param name="leafType">Roslyn symbol representing the terminal property type.</param>
    /// <param name="isPathNullable"><see langword="true"/> if any segment or the leaf property can evaluate to <see langword="null"/>.</param>
    /// <param name="formattedPath">Null-safe C# member-access expression emitted for the source read.</param>
    /// <param name="leafPropertyName">Terminal property identifier used for fallback naming and diagnostics.</param>
    public PropertyPathResolution(ITypeSymbol leafType, bool isPathNullable, string formattedPath, string leafPropertyName)
    {
        LeafType = leafType;
        IsPathNullable = isPathNullable;
        FormattedPath = formattedPath;
        LeafPropertyName = leafPropertyName;
    }
}
