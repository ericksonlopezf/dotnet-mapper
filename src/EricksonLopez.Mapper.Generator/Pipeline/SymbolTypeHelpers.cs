// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class SymbolTypeHelpers
{
    public static string GetAccessibilityModifier(ISymbol symbol)
    {
        if (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is TypeDeclarationSyntax tds
            && tds.Modifiers.Any(m => m.IsKind(SyntaxKind.FileKeyword)))
        {
            return "file";
        }

        return symbol.DeclaredAccessibility switch
        {
            Accessibility.Internal => "internal",
            Accessibility.Protected => "protected",
            Accessibility.ProtectedOrInternal => "protected internal",
            Accessibility.ProtectedAndInternal => "private protected",
            Accessibility.Private => "private",
            _ => "public"
        };
    }

    public static Models.TypeReference CreateTypeReference(ITypeSymbol type)
    {
        var unwrapped = UnwrapNullable(type);
        string fqn = unwrapped.WithNullableAnnotation(NullableAnnotation.None)
            .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return new Models.TypeReference(
            fqn,
            IsNullableType(type),
            unwrapped.IsAbstract,
            unwrapped.IsValueType);
    }

    public static bool IsNullableType(ITypeSymbol type)
        => type.NullableAnnotation == NullableAnnotation.Annotated || IsNullableValueType(type);

    public static bool IsNullableValueType(ITypeSymbol type)
        => type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    public static ITypeSymbol UnwrapNullable(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return named.TypeArguments[0];
        }
        return type;
    }

    public static ITypeSymbol MakeNullableType(ITypeSymbol type, Compilation compilation)
    {
        if (IsNullableType(type)) return type;
        if (type.IsValueType)
        {
            return compilation.GetSpecialType(SpecialType.System_Nullable_T).Construct(type);
        }
        return type.WithNullableAnnotation(NullableAnnotation.Annotated);
    }

    public static bool IsPartialDeclarationChain(INamedTypeSymbol mapperSymbol)
    {
        var start = mapperSymbol.TypeKind == TypeKind.Interface
            ? mapperSymbol.ContainingType
            : mapperSymbol;

        for (var current = start; current != null; current = current.ContainingType)
        {
            if (!IsSymbolDeclaredPartial(current))
            {
                return false;
            }
        }
        return true;
    }

    private static bool IsSymbolDeclaredPartial(INamedTypeSymbol typeSymbol)
    {
        if (typeSymbol.DeclaringSyntaxReferences.Length == 0)
        {
            return false;
        }

        foreach (var syntaxRef in typeSymbol.DeclaringSyntaxReferences)
        {
            if (syntaxRef.GetSyntax() is TypeDeclarationSyntax typeDecl &&
                !typeDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return false;
            }
        }
        return true;
    }

    public static bool HasTypeParameters(INamedTypeSymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingType)
        {
            if (current.TypeParameters.Length > 0)
            {
                return true;
            }
        }
        return false;
    }

    public static List<string> GetContainingTypeDeclarations(INamedTypeSymbol mapperSymbol)
    {
        var declarations = new List<string>();
        for (var current = mapperSymbol.ContainingType; current != null; current = current.ContainingType)
        {
            string access = GetAccessibilityModifier(current);
            string staticPart = current.IsStatic ? "static " : "";
            string typeKeyword = current.TypeKind switch
            {
                TypeKind.Interface => "interface",
                TypeKind.Struct => current.IsRecord ? "record struct" : "struct",
                _ => current.IsRecord ? "record" : "class"
            };
            string name = CodeEmitter.EscapeIdentifier(current.Name);
            declarations.Add($"{access} {staticPart}partial {typeKeyword} {name}");
        }
        declarations.Reverse();
        return declarations;
    }

    public static string BuildHintName(INamedTypeSymbol mapperSymbol, string accessibility)
    {
        var typeParts = new List<string>();
        for (var current = mapperSymbol; current != null; current = current.ContainingType)
        {
            string segment = SanitizeHintNamePart(current.Name);
            if (current.Arity > 0)
            {
                segment = $"{segment}`{current.Arity}";
            }
            typeParts.Add(segment);
        }
        typeParts.Reverse();
        string typeChain = string.Join("+", typeParts);

        string ns = RoslynInvariants.GetContainingNamespace(mapperSymbol) ?? string.Empty;
        string hintBase = string.IsNullOrEmpty(ns)
            ? typeChain
            : $"{SanitizeHintNameNamespace(ns)}.{typeChain}";

        if (accessibility == "file")
        {
            string filePath = mapperSymbol.Locations.FirstOrDefault()?.SourceTree?.FilePath ?? string.Empty;
            if (!string.IsNullOrEmpty(filePath))
            {
                hintBase = $"{hintBase}_{ComputeShortStableHash(filePath)}";
            }
        }

        return $"{hintBase}.g.cs";
    }

    private static string SanitizeHintNameNamespace(string ns)
    {
        string trimmed = ns.StartsWith("global::", StringComparison.Ordinal) ? ns.Substring(8) : ns;
        var sb = new StringBuilder(trimmed.Length);
        foreach (char c in trimmed)
        {
            sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '_' ? c : '_');
        }
        return sb.ToString();
    }

    private static string SanitizeHintNamePart(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '`' ? c : '_');
        }
        return sb.Length == 0 ? "_" : sb.ToString();
    }

    private static string ComputeShortStableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in value)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return hash.ToString("x8", CultureInfo.InvariantCulture);
        }
    }
}
