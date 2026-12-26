// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class MemberMappingResolver
{
    public static List<Models.MemberMapping> ResolveMembers(
        MethodMappingContext ctx,
        List<IPropertySymbol> allTargetProperties,
        List<IPropertySymbol> targetProperties,
        bool isFactoryConstruction,
        bool ctorSatisfiesRequired)
    {
        var memberMappings = new List<Models.MemberMapping>();
        var emittedTargets = new HashSet<string>(StringComparer.Ordinal);

        foreach (var targetProp in targetProperties)
        {
            if (ctx.IgnoredDestinations.Contains(targetProp.Name)) continue;
            if (targetProp.IsReadOnly || targetProp.SetMethod == null ||
                !ctx.Compilation.IsSymbolAccessibleWithin(targetProp.SetMethod, ctx.MapperSymbol))
            {
                continue;
            }

            if (!emittedTargets.Add(targetProp.Name))
            {
                ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.AmbiguousPropertyMatch,
                    RoslynInvariants.GetLocation(ctx.MethodSymbol),
                    targetProp.Name));
                continue;
            }

            if (ctx.MapValues.TryGetValue(targetProp.Name, out var mapVal))
            {
                memberMappings.Add(new Models.MemberMapping(
                    targetProp.Name, targetProp.Name, new Models.ConversionStrategy.DirectAssignment(), CustomValueExpression: mapVal));
                continue;
            }

            string expectedSourceName = ctx.CustomMappings.TryGetValue(targetProp.Name, out var customSrc)
                ? customSrc
                : targetProp.Name;

            if (MemberResolutionEngine.IsSourcePathIgnored(expectedSourceName, ctx.IgnoredSources))
            {
                if (ctx.IsStrict)
                {
                    ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), targetProp.Name));
                }
                continue;
            }

            ResolveSingleProperty(ctx, targetProp, expectedSourceName, memberMappings);
        }

        ValidateRequiredMembers(ctx, allTargetProperties, memberMappings, isFactoryConstruction, ctorSatisfiesRequired);
        return memberMappings;
    }

    private static void ResolveSingleProperty(
        MethodMappingContext ctx,
        IPropertySymbol targetProp,
        string expectedSourceName,
        List<Models.MemberMapping> memberMappings)
    {
        ITypeSymbol? sourcePropType;
        string sourceName;
        string? customSourceExpr = null;
        bool isSourceNullable;

        if (expectedSourceName.IndexOf('.') >= 0)
        {
            var pathRes = MemberResolutionEngine.ResolvePropertyPath(
                ctx.UnwrappedSource, expectedSourceName, ctx.MethodSymbol, targetProp.Name, ctx.Diagnostics);
            if (pathRes == null)
            {
                if (ctx.IsStrict)
                {
                    ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), targetProp.Name));
                }
                return;
            }

            isSourceNullable = pathRes.IsPathNullable || SymbolTypeHelpers.IsNullableType(pathRes.LeafType);
            sourcePropType = pathRes.IsPathNullable
                ? SymbolTypeHelpers.MakeNullableType(pathRes.LeafType, ctx.Compilation)
                : pathRes.LeafType;
            sourceName = pathRes.FormattedPath;
            customSourceExpr = $"{ctx.EscapedParamName}.{pathRes.FormattedPath}";
        }
        else
        {
            var sourceProp = MemberResolutionEngine.MatchProperty(
                ctx.SourceProperties, expectedSourceName, ctx.MethodSymbol, targetProp.Name, ctx.Diagnostics);
            if (sourceProp == null)
            {
                if (ctx.IsStrict)
                {
                    ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), targetProp.Name));
                }
                return;
            }

            sourcePropType = sourceProp.Type;
            sourceName = sourceProp.Name;
            isSourceNullable = SymbolTypeHelpers.IsNullableType(sourcePropType);
        }

        bool isTargetNullable = SymbolTypeHelpers.IsNullableType(targetProp.Type);
        ctx.NullFallbacks.TryGetValue(targetProp.Name, out var fallback);
        if (!isTargetNullable && isSourceNullable && fallback == null)
        {
            ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.NullabilityMismatch, RoslynInvariants.GetLocation(ctx.MethodSymbol),
                targetProp.Name, sourcePropType.ToDisplayString(), targetProp.Type.ToDisplayString()));
        }

        var strategy = ConversionStrategyFactory.GetConversionStrategy(
            sourcePropType, targetProp.Type, ctx.AllMethods, ctx.Diagnostics,
            RoslynInvariants.GetLocation(ctx.MethodSymbol), targetProp.Name,
            ctx.IsStrict, ctx.EnumStrategy, ctx.EnumIgnoreCase, ctx.ExplicitEnumValues,
            ctx.Compilation, ctx.MapperSymbol);
        if (strategy is Models.ConversionStrategy.Unsupported)
        {
            ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedConversion, RoslynInvariants.GetLocation(ctx.MethodSymbol),
                sourcePropType.ToDisplayString(), targetProp.Type.ToDisplayString(), targetProp.Name));
        }

        memberMappings.Add(new Models.MemberMapping(
            sourceName, targetProp.Name, strategy, fallback, isSourceNullable, isTargetNullable, CustomSourceExpression: customSourceExpr));
    }

    private static void ValidateRequiredMembers(
        MethodMappingContext ctx,
        List<IPropertySymbol> allTargetProperties,
        List<Models.MemberMapping> memberMappings,
        bool isFactoryConstruction,
        bool ctorSatisfiesRequired)
    {
        if (isFactoryConstruction || ctorSatisfiesRequired) return;

        foreach (var prop in allTargetProperties)
        {
            if (prop.IsRequired && !memberMappings.Any(m => string.Equals(m.TargetName, prop.Name, StringComparison.Ordinal)))
            {
                ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.UnsupportedMapperDeclaration,
                    RoslynInvariants.GetLocation(ctx.MethodSymbol),
                    $"Required destination member '{prop.Name}' on '{ctx.TargetType.ToDisplayString()}' is unmapped and cannot be omitted."));
            }
        }

        foreach (var currentType in RoslynInvariants.GetBaseTypesAndSelf(ctx.UnwrappedTarget))
        {
            foreach (var field in currentType.GetMembers().OfType<IFieldSymbol>())
            {
                if (!field.IsStatic && field.IsRequired)
                {
                    ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnsupportedMapperDeclaration,
                        RoslynInvariants.GetLocation(ctx.MethodSymbol),
                        $"Required destination field '{field.Name}' on '{ctx.TargetType.ToDisplayString()}' cannot be mapped."));
                }
            }
        }
    }
}
