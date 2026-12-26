// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class ParameterMappingResolver
{
    public static List<Models.ParameterMapping> ResolveParameters(
        ImmutableArray<IParameterSymbol> parameters,
        MethodMappingContext ctx,
        List<Models.DiagnosticInfo> diagnostics,
        out bool allViable)
    {
        var paramMappings = new List<Models.ParameterMapping>();
        bool skippedAny = false;
        allViable = true;

        foreach (var param in parameters)
        {
            if (ctx.IgnoredDestinations.Contains(param.Name) || MemberResolutionEngine.HasMapperIgnore(param))
            {
                if (!param.HasExplicitDefaultValue) allViable = false;
                skippedAny = true;
                continue;
            }

            if (ctx.MapValues.TryGetValue(param.Name, out var mapVal))
            {
                paramMappings.Add(new Models.ParameterMapping(
                    param.Name, param.Name, new Models.ConversionStrategy.DirectAssignment(),
                    CustomValueExpression: mapVal, CtorParameterName: param.Name, UseNamedArgument: skippedAny));
                continue;
            }

            string expectedSourceName = ctx.CustomMappings.TryGetValue(param.Name, out var customSrc) ? customSrc : param.Name;
            if (MemberResolutionEngine.IsSourcePathIgnored(expectedSourceName, ctx.IgnoredSources))
            {
                if (ctx.IsStrict)
                {
                    diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), param.Name));
                }
                if (!param.HasExplicitDefaultValue) allViable = false;
                skippedAny = true;
                continue;
            }

            if (!TryResolveSingleParameter(param, expectedSourceName, skippedAny, ctx, diagnostics, out var mapping))
            {
                if (!param.HasExplicitDefaultValue) allViable = false;
                skippedAny = true;
            }
            else if (mapping != null)
            {
                if (mapping.Strategy is Models.ConversionStrategy.Unsupported) allViable = false;
                paramMappings.Add(mapping);
            }
        }

        return paramMappings;
    }

    private static bool TryResolveSingleParameter(
        IParameterSymbol param,
        string expectedSourceName,
        bool skippedAny,
        MethodMappingContext ctx,
        List<Models.DiagnosticInfo> diagnostics,
        out Models.ParameterMapping? mapping)
    {
        ITypeSymbol sourcePropType;
        string sourceName;
        string? customSourceExpr = null;
        bool isSourceNullable;

        if (expectedSourceName.IndexOf('.') >= 0)
        {
            var pathRes = MemberResolutionEngine.ResolvePropertyPath(ctx.UnwrappedSource, expectedSourceName, ctx.MethodSymbol, param.Name, diagnostics);
            if (pathRes == null)
            {
                if (ctx.IsStrict)
                {
                    diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), param.Name));
                }
                mapping = null;
                return false;
            }

            isSourceNullable = pathRes.IsPathNullable || SymbolTypeHelpers.IsNullableType(pathRes.LeafType);
            sourcePropType = pathRes.IsPathNullable ? SymbolTypeHelpers.MakeNullableType(pathRes.LeafType, ctx.Compilation) : pathRes.LeafType;
            sourceName = pathRes.FormattedPath;
            customSourceExpr = $"{ctx.EscapedParamName}.{pathRes.FormattedPath}";
        }
        else
        {
            var sourceProp = MemberResolutionEngine.MatchProperty(ctx.SourceProperties, expectedSourceName, ctx.MethodSymbol, param.Name, diagnostics);
            if (sourceProp == null)
            {
                if (ctx.IsStrict)
                {
                    diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                        DiagnosticDescriptors.UnmappedDestinationMember, RoslynInvariants.GetLocation(ctx.MethodSymbol), param.Name));
                }
                mapping = null;
                return false;
            }

            sourcePropType = sourceProp.Type;
            sourceName = sourceProp.Name;
            isSourceNullable = SymbolTypeHelpers.IsNullableType(sourcePropType);
        }

        bool isTargetNullable = SymbolTypeHelpers.IsNullableType(param.Type);
        ctx.NullFallbacks.TryGetValue(param.Name, out var fallback);
        if (!isTargetNullable && isSourceNullable && fallback == null)
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.NullabilityMismatch, RoslynInvariants.GetLocation(ctx.MethodSymbol),
                param.Name, sourcePropType.ToDisplayString(), param.Type.ToDisplayString()));
        }

        var strategy = ConversionStrategyFactory.GetConversionStrategy(
            sourcePropType, param.Type, ctx.AllMethods, diagnostics, RoslynInvariants.GetLocation(ctx.MethodSymbol),
            param.Name, ctx.IsStrict, ctx.EnumStrategy, ctx.EnumIgnoreCase, ctx.ExplicitEnumValues,
            ctx.Compilation, ctx.MapperSymbol);
        if (strategy is Models.ConversionStrategy.Unsupported)
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedConversion, RoslynInvariants.GetLocation(ctx.MethodSymbol),
                sourcePropType.ToDisplayString(), param.Type.ToDisplayString(), param.Name));
        }

        mapping = new Models.ParameterMapping(
            sourceName, param.Name, strategy, fallback, isSourceNullable, isTargetNullable,
            CustomSourceExpression: customSourceExpr, CtorParameterName: param.Name, UseNamedArgument: skippedAny);
        return true;
    }
}
