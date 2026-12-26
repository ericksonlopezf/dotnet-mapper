// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

// Excluded from coverage: Records represent pure DTOs. Their auto-generated boilerplate (Equals, GetHashCode, PrintMembers) contains no custom business logic and is guaranteed by the C# compiler.
[ExcludeFromCodeCoverage]
internal record TypeMapping(
    string Namespace,
    string ClassName,
    bool IsStatic,
    EquatableArray<MethodMapping> Methods,
    string Accessibility = "public",
    bool IsInterface = false,
    bool IsRecord = false,
    EquatableArray<string> ContainingTypeDeclarations = default,
    string? HintName = null)
{
    public void Deconstruct(
        out string ns,
        out string className,
        out bool isStatic,
        out EquatableArray<MethodMapping> methods,
        out string accessibility,
        out bool isInterface)
    {
        ns = Namespace;
        className = ClassName;
        isStatic = IsStatic;
        methods = Methods;
        accessibility = Accessibility;
        isInterface = IsInterface;
    }
}
