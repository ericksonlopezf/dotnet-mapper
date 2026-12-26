// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class AttributeValidator
{
    public static bool IsValidExpression(string? expr)
    {
        if (string.IsNullOrWhiteSpace(expr)) return false;

        var parsed = SyntaxFactory.ParseExpression(expr!);
        if (parsed.FullSpan.Length != expr!.Length || parsed.ContainsDiagnostics) return false;

        if (UnwrapParentheses(parsed) is ThrowExpressionSyntax) return false;

        foreach (var node in parsed.DescendantNodesAndSelf())
        {
            if (node is IncompleteMemberSyntax) return false;
            if (node is AssignmentExpressionSyntax && node.Parent is not InitializerExpressionSyntax) return false;
            if (node is ThrowExpressionSyntax && node.Parent is ParenthesizedExpressionSyntax) return false;
        }

        var parenthesized = SyntaxFactory.ParseExpression($"({expr})");
        return parenthesized is ParenthesizedExpressionSyntax p
            && p.FullSpan.Length == expr.Length + 2
            && !p.ContainsDiagnostics;
    }

    private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expr)
    {
        while (expr is ParenthesizedExpressionSyntax paren)
        {
            expr = paren.Expression;
        }
        return expr;
    }

    public static string? ValidateConverterType(
        INamedTypeSymbol mapperSymbol,
        ITypeSymbol converterType,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        AttributeData attr,
        IMethodSymbol methodSymbol,
        Compilation compilation,
        List<Models.DiagnosticInfo> diagnostics)
    {
        bool isConstructibleType = !converterType.IsAbstract
            && converterType.TypeKind is TypeKind.Class or TypeKind.Struct
            && compilation.IsSymbolAccessibleWithin(converterType, mapperSymbol);

        bool hasAccessibleParamlessCtor = converterType.TypeKind == TypeKind.Struct ||
            (converterType is INamedTypeSymbol namedConv && namedConv.InstanceConstructors.Any(c =>
                c.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(c, mapperSymbol)));

        if (!isConstructibleType || !hasAccessibleParamlessCtor ||
            !ImplementsCompatibleIConverter(converterType, sourceType, targetType, compilation))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidConverterType,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                converterType.ToDisplayString(),
                sourceType.ToDisplayString(),
                targetType.ToDisplayString()));
            return null;
        }

        return converterType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    }

    public static bool TryValidateConverterField(
        INamedTypeSymbol mapperSymbol,
        string? fieldName,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        AttributeData attr,
        IMethodSymbol methodSymbol,
        Compilation compilation,
        List<Models.DiagnosticInfo> diagnostics,
        out string? validatedFieldName)
    {
        validatedFieldName = null;
        if (string.IsNullOrWhiteSpace(fieldName) || !SyntaxFacts.IsValidIdentifier(fieldName!))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidExpressionOrIdentifier,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                "UseConverter",
                fieldName ?? string.Empty));
            return false;
        }

        ISymbol? foundMember = FindConverterMember(mapperSymbol, fieldName!, compilation);
        if (foundMember == null)
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidExpressionOrIdentifier,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                "UseConverter",
                fieldName!));
            return false;
        }

        ITypeSymbol memberType = foundMember is IFieldSymbol f ? f.Type : ((IPropertySymbol)foundMember).Type;
        if (!ImplementsCompatibleIConverter(memberType, sourceType, targetType, compilation))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidConverterType,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                memberType.ToDisplayString(),
                sourceType.ToDisplayString(),
                targetType.ToDisplayString()));
            return false;
        }

        validatedFieldName = fieldName;
        return true;
    }

    private static ISymbol? FindConverterMember(INamedTypeSymbol mapperSymbol, string fieldName, Compilation compilation)
    {
        foreach (var type in RoslynInvariants.GetBaseTypesAndSelf(mapperSymbol))
        {
            foreach (var member in type.GetMembers(fieldName))
            {
                if ((member is IFieldSymbol || (member is IPropertySymbol p && p.GetMethod != null && compilation.IsSymbolAccessibleWithin(p.GetMethod, mapperSymbol)))
                    && (mapperSymbol.IsStatic ? member.IsStatic : !member.IsStatic)
                    && compilation.IsSymbolAccessibleWithin(member, mapperSymbol))
                {
                    return member;
                }
            }
        }
        return null;
    }

    private static bool ImplementsCompatibleIConverter(
        ITypeSymbol converterType,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        Compilation compilation)
    {
        if (converterType is INamedTypeSymbol selfIface &&
            selfIface.TypeKind == TypeKind.Interface &&
            IsCompatibleIConverterInterface(selfIface, sourceType, targetType, compilation))
        {
            return true;
        }

        foreach (var iface in converterType.AllInterfaces)
        {
            if (IsCompatibleIConverterInterface(iface, sourceType, targetType, compilation))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsCompatibleIConverterInterface(
        INamedTypeSymbol iface,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        Compilation compilation)
    {
        if (iface.Name != "IConverter" || iface.TypeArguments.Length != 2)
        {
            return false;
        }

        return IsAssignableOrImplicit(compilation, sourceType, iface.TypeArguments[0]) &&
               IsAssignableOrImplicit(compilation, iface.TypeArguments[1], targetType);
    }

    private static bool IsAssignableOrImplicit(Compilation compilation, ITypeSymbol from, ITypeSymbol to)
        => SymbolEqualityComparer.Default.Equals(from, to) || compilation.ClassifyCommonConversion(from, to).IsImplicit;

    public static void ValidateUnknownIgnores(
        IMethodSymbol methodSymbol,
        ITypeSymbol unwrappedSource,
        List<IPropertySymbol> sourceProperties,
        List<IPropertySymbol> allTargetProperties,
        IMethodSymbol? selectedCtorOrFactory,
        List<(string Name, AttributeData Attr)> mapIgnoreAttrs,
        List<(string Name, AttributeData Attr)> mapIgnoreSourceAttrs,
        List<Models.DiagnosticInfo> diagnostics)
    {
        foreach (var (dstName, attr) in mapIgnoreAttrs)
        {
            bool existsInProps = allTargetProperties.Any(p => string.Equals(p.Name, dstName, StringComparison.OrdinalIgnoreCase));
            bool existsInParams = selectedCtorOrFactory != null &&
                selectedCtorOrFactory.Parameters.Any(p => string.Equals(p.Name, dstName, StringComparison.OrdinalIgnoreCase));

            if (!existsInProps && !existsInParams)
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.InvalidOrContradictoryAttribute,
                    DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                    $"[MapIgnore(\"{dstName}\")] references unknown destination member '{dstName}'."));
            }
        }

        foreach (var (srcName, attr) in mapIgnoreSourceAttrs)
        {
            bool exists = srcName.IndexOf('.') >= 0
                ? MemberResolutionEngine.ResolvePropertyPath(unwrappedSource, srcName, methodSymbol, srcName, new List<Models.DiagnosticInfo>()) != null
                : sourceProperties.Any(p => string.Equals(p.Name, srcName, StringComparison.OrdinalIgnoreCase));

            if (!exists)
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.InvalidOrContradictoryAttribute,
                    DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                    $"[MapIgnoreSource(\"{srcName}\")] references unknown source member '{srcName}'."));
            }
        }
    }
}
