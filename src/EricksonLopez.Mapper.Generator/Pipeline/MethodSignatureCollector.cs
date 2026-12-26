// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class MethodSignatureCollector
{
    public static void ExtractClassSettings(
        INamedTypeSymbol mapperSymbol,
        Models.AssemblyDefaults defaults,
        out bool isStrict,
        out int classEnumStrategy,
        out bool classEnumIgnoreCase)
    {
        isStrict = defaults.StrictMapping;
        classEnumStrategy = defaults.EnumMappingStrategy;
        classEnumIgnoreCase = defaults.EnumIgnoreCase;

        var mapperAttr = mapperSymbol.GetAttributes().FirstOrDefault(a =>
            RoslynInvariants.GetAttributeClassName(a) is "MapperAttribute");
        if (mapperAttr != null)
        {
            foreach (var namedArg in mapperAttr.NamedArguments)
            {
                if (namedArg.Key == "StrictMapping" && namedArg.Value.Value is bool strictVal)
                    isStrict = strictVal;
            }
        }

        var classEnumAttr = mapperSymbol.GetAttributes().FirstOrDefault(a =>
            RoslynInvariants.GetAttributeClassName(a) is "EnumMappingStrategyAttribute");
        if (classEnumAttr != null)
        {
            if (classEnumAttr.ConstructorArguments.Length >= 1 && classEnumAttr.ConstructorArguments[0].Value is int csVal)
                classEnumStrategy = csVal;

            foreach (var named in classEnumAttr.NamedArguments)
            {
                if (named.Key == "IgnoreCase" && named.Value.Value is bool ic)
                    classEnumIgnoreCase = ic;
            }
        }
    }

    public static List<IMethodSymbol> CollectCandidateMethods(
        INamedTypeSymbol mapperSymbol,
        bool isInterface,
        List<Models.DiagnosticInfo> diagnostics,
        CancellationToken cancellationToken)
    {
        var candidateMethods = mapperSymbol.GetMembers().OfType<IMethodSymbol>()
            .Where(m => m.MethodKind == MethodKind.Ordinary && !m.IsImplicitlyDeclared &&
                        (m.IsPartialDefinition || (isInterface && m.IsAbstract)))
            .ToList();

        var allMethods = new List<IMethodSymbol>();
        foreach (var candidate in candidateMethods)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (candidate.PartialImplementationPart != null)
            {
                if (candidate.TypeParameters.Length == 0 && candidate.Parameters.Length == 1 && !candidate.ReturnsVoid)
                    allMethods.Add(candidate);
                continue;
            }

            if (candidate.TypeParameters.Length > 0)
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedMapperDeclaration,
                    RoslynInvariants.GetLocation(candidate),
                    $"Generic mapping method '{candidate.Name}' is not supported."));
                continue;
            }

            if (candidate.Parameters.Length == 2 && candidate.ReturnsVoid)
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedMapperDeclaration,
                    RoslynInvariants.GetLocation(candidate),
                    $"Two-parameter void update mapping method '{candidate.Name}' is not supported (ADR-D05)."));
                continue;
            }

            if (candidate.Parameters.Length != 1 || candidate.ReturnsVoid)
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedMapperDeclaration,
                    RoslynInvariants.GetLocation(candidate),
                    $"Mapping method '{candidate.Name}' must have exactly one parameter and a non-void return type."));
                continue;
            }

            allMethods.Add(candidate);
        }

        return allMethods;
    }

    public static Models.MethodMapping? ExtractDirectConversionMethod(
        INamedTypeSymbol mapperSymbol,
        IMethodSymbol methodSymbol,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        List<IMethodSymbol> allMethods,
        Compilation compilation,
        MethodAttributeParser attrs,
        bool isStrict,
        string methodAccessibility,
        string parameterName,
        List<Models.DiagnosticInfo> diagnostics)
    {
        var otherMethods = allMethods.Where(m => !SymbolEqualityComparer.Default.Equals(m, methodSymbol)).ToList();
        if (!SymbolTypeHelpers.IsNullableType(targetType) && SymbolTypeHelpers.IsNullableType(sourceType))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.NullabilityMismatch,
                RoslynInvariants.GetLocation(methodSymbol),
                methodSymbol.Name,
                sourceType.ToDisplayString(),
                targetType.ToDisplayString()));
        }

        var directStrategy = ConversionStrategyFactory.GetConversionStrategy(
            sourceType, targetType, otherMethods, diagnostics, RoslynInvariants.GetLocation(methodSymbol),
            methodSymbol.Name, isStrict, attrs.EnumStrategy, attrs.EnumIgnoreCase, attrs.ExplicitEnumValues,
            compilation, mapperSymbol);

        if (directStrategy is Models.ConversionStrategy.Unsupported)
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedConversion,
                RoslynInvariants.GetLocation(methodSymbol),
                sourceType.ToDisplayString(),
                targetType.ToDisplayString(),
                methodSymbol.Name));
            return null;
        }

        return new Models.MethodMapping(
            methodSymbol.Name, SymbolTypeHelpers.CreateTypeReference(sourceType), SymbolTypeHelpers.CreateTypeReference(targetType),
            new Models.ConstructionStrategy.ObjectInitializer(), new[] { new Models.MemberMapping("", "", directStrategy) }.AsEquatableArray(),
            isStrict, ImmutableArray<Models.DerivedTypeMapping>.Empty.AsEquatableArray(),
            Accessibility: methodAccessibility, ParameterName: parameterName);
    }
}
