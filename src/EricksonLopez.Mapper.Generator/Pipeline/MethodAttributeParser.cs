// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal sealed class MethodAttributeParser
{
    public Dictionary<string, string> CustomMappings { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> IgnoredDestinations { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> IgnoredSources { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> NullFallbacks { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> MapValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> ExplicitEnumValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<(ITypeSymbol SourceSymbol, Models.DerivedTypeMapping Mapping)> DerivedTypeEntries { get; } = new();
    public List<(string Name, AttributeData Attr)> MapIgnoreAttributes { get; } = new();
    public List<(string Name, AttributeData Attr)> MapIgnoreSourceAttributes { get; } = new();
    public string? CustomConverter { get; private set; }
    public string? CustomConverterField { get; private set; }
    public bool HasInvalidAttribute { get; private set; }
    public int EnumStrategy { get; private set; }
    public bool EnumIgnoreCase { get; private set; }

    public static MethodAttributeParser Parse(
        INamedTypeSymbol mapperSymbol,
        IMethodSymbol methodSymbol,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        List<IMethodSymbol> allMethods,
        Compilation compilation,
        int defaultEnumStrategy,
        bool defaultEnumIgnoreCase,
        List<Models.DiagnosticInfo> diagnostics)
    {
        var result = new MethodAttributeParser
        {
            EnumStrategy = defaultEnumStrategy,
            EnumIgnoreCase = defaultEnumIgnoreCase
        };

        var mapPropertyAttrs = new List<(string Dst, AttributeData Attr)>();

        foreach (var attr in methodSymbol.GetAttributes())
        {
            var attrName = RoslynInvariants.GetAttributeClassName(attr);
            switch (attrName)
            {
                case "MapPropertyAttribute":
                    if (attr.ConstructorArguments.Length >= 2 &&
                        attr.ConstructorArguments[0].Value is string src &&
                        attr.ConstructorArguments[1].Value is string dst)
                    {
                        if (result.CustomMappings.ContainsKey(dst))
                        {
                            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                                DiagnosticDescriptors.DuplicateMapPropertyDestination,
                                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                                dst, src));
                        }
                        result.CustomMappings[dst] = src;
                        mapPropertyAttrs.Add((dst, attr));
                    }
                    break;

                case "MapIgnoreAttribute":
                    if (attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is string ignDst)
                    {
                        result.IgnoredDestinations.Add(ignDst);
                        result.MapIgnoreAttributes.Add((ignDst, attr));
                    }
                    break;

                case "MapIgnoreSourceAttribute":
                    if (attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is string ignSrc)
                    {
                        result.IgnoredSources.Add(ignSrc);
                        result.MapIgnoreSourceAttributes.Add((ignSrc, attr));
                    }
                    break;

                case "MapNullFallbackAttribute":
                    result.ParseNullFallback(attr, methodSymbol, diagnostics);
                    break;

                case "MapValueAttribute":
                    result.ParseMapValue(attr, methodSymbol, diagnostics);
                    break;

                case "EnumMappingStrategyAttribute":
                    if (attr.ConstructorArguments.Length >= 1 && attr.ConstructorArguments[0].Value is int sVal)
                    {
                        result.EnumStrategy = sVal;
                    }
                    foreach (var named in attr.NamedArguments)
                    {
                        if (named.Key == "IgnoreCase" && named.Value.Value is bool ic)
                        {
                            result.EnumIgnoreCase = ic;
                        }
                    }
                    break;

                case "MapEnumValueAttribute":
                    EnumAttributeHelper.ParseMapEnumValue(attr, result.ExplicitEnumValues);
                    break;

                case "MapDerivedTypeAttribute":
                    if (attr.ConstructorArguments.Length >= 2 &&
                        attr.ConstructorArguments[0].Value is ITypeSymbol dSrc &&
                        attr.ConstructorArguments[1].Value is ITypeSymbol dDst)
                    {
                        var matchingMethod = allMethods.FirstOrDefault(m =>
                            SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, dSrc) &&
                            SymbolEqualityComparer.Default.Equals(m.ReturnType, dDst));
                        result.DerivedTypeEntries.Add((
                            dSrc,
                            new Models.DerivedTypeMapping(
                                dSrc.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                dDst.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                matchingMethod?.Name)));
                    }
                    break;

                case "UseConverterAttribute":
                    result.ParseUseConverter(mapperSymbol, attr, methodSymbol, sourceType, targetType, compilation, diagnostics);
                    break;

                case "MapFactoryAttribute":
                    if (attr.ConstructorArguments.Length >= 1)
                    {
                        var factoryName = attr.ConstructorArguments[0].Value as string;
                        if (string.IsNullOrWhiteSpace(factoryName) || !SyntaxFacts.IsValidIdentifier(factoryName!))
                        {
                            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                                DiagnosticDescriptors.InvalidExpressionOrIdentifier,
                                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                                "MapFactory",
                                factoryName ?? string.Empty));
                            result.HasInvalidAttribute = true;
                        }
                    }
                    break;
            }
        }

        foreach (var (dst, attr) in mapPropertyAttrs)
        {
            if (result.IgnoredDestinations.Contains(dst))
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.InvalidOrContradictoryAttribute,
                    DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                    $"Contradictory [MapIgnore(\"{dst}\")] and [MapProperty(..., \"{dst}\")] attributes target the same destination member '{dst}'."));
            }
        }

        return result;
    }

    private void ParseNullFallback(AttributeData attr, IMethodSymbol methodSymbol, List<Models.DiagnosticInfo> diagnostics)
    {
        if (attr.ConstructorArguments.Length < 2 || attr.ConstructorArguments[0].Value is not string dst) return;

        var fallbackVal = attr.ConstructorArguments[1].Value as string;
        if (!AttributeValidator.IsValidExpression(fallbackVal))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidExpressionOrIdentifier,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                "MapNullFallback",
                fallbackVal ?? string.Empty));
            HasInvalidAttribute = true;
            return;
        }

        if (NullFallbacks.ContainsKey(dst))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidOrContradictoryAttribute,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                $"Duplicate [MapNullFallback] targeting destination member '{dst}'."));
        }
        NullFallbacks[dst] = fallbackVal!;
    }

    private void ParseMapValue(AttributeData attr, IMethodSymbol methodSymbol, List<Models.DiagnosticInfo> diagnostics)
    {
        if (attr.ConstructorArguments.Length < 2 || attr.ConstructorArguments[0].Value is not string dst) return;

        var valExpr = attr.ConstructorArguments[1].Value as string;
        if (!AttributeValidator.IsValidExpression(valExpr))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidExpressionOrIdentifier,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                "MapValue",
                valExpr ?? string.Empty));
            HasInvalidAttribute = true;
            return;
        }

        if (MapValues.ContainsKey(dst))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.InvalidOrContradictoryAttribute,
                DiagnosticLocationHelper.GetAttributeLocation(attr, methodSymbol),
                $"Duplicate [MapValue] targeting destination member '{dst}'."));
        }
        MapValues[dst] = valExpr!;
    }

    private void ParseUseConverter(
        INamedTypeSymbol mapperSymbol,
        AttributeData attr,
        IMethodSymbol methodSymbol,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        Compilation compilation,
        List<Models.DiagnosticInfo> diagnostics)
    {
        if (attr.ConstructorArguments.Length < 1) return;

        if (attr.ConstructorArguments[0].Value is ITypeSymbol converterType)
        {
            CustomConverter = AttributeValidator.ValidateConverterType(
                mapperSymbol, converterType, sourceType, targetType, attr, methodSymbol, compilation, diagnostics);
            if (CustomConverter == null)
            {
                HasInvalidAttribute = true;
            }
        }
        else if (attr.ConstructorArguments[0].Type?.SpecialType == SpecialType.System_String)
        {
            var fieldName = attr.ConstructorArguments[0].Value as string;
            if (AttributeValidator.TryValidateConverterField(
                mapperSymbol, fieldName, sourceType, targetType, attr, methodSymbol, compilation, diagnostics, out var validField))
            {
                CustomConverterField = validField;
            }
            else
            {
                HasInvalidAttribute = true;
            }
        }
    }
}
