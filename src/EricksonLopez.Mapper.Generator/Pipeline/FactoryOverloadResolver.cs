// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class FactoryOverloadResolver
{
    public static bool TrySelectFactoryOverload(
        MethodMappingContext ctx,
        List<IMethodSymbol> factories,
        AttributeData factoryAttr,
        string factoryName,
        ref List<IPropertySymbol> targetProperties,
        out Models.ConstructionStrategy strategy,
        out IMethodSymbol? selectedFactory)
    {
        var ordered = factories
            .OrderByDescending(c => c.Parameters.Length)
            .ThenBy(c => c.ToDisplayString(), StringComparer.Ordinal)
            .ToList();

        if (ordered.Count == 1)
        {
            selectedFactory = ordered[0];
            var paramMappings = ParameterMappingResolver.ResolveParameters(selectedFactory.Parameters, ctx, ctx.Diagnostics, out _);
            strategy = new Models.ConstructionStrategy.FactoryMethod(selectedFactory.Name, paramMappings.AsEquatableArray());
            var factoryParamNames = new HashSet<string>(selectedFactory.Parameters.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            targetProperties = targetProperties.Where(p => !factoryParamNames.Contains(p.Name)).ToList();
            return true;
        }

        foreach (var candidate in ordered)
        {
            var candidateDiags = new List<Models.DiagnosticInfo>();
            var paramMappings = ParameterMappingResolver.ResolveParameters(candidate.Parameters, ctx, candidateDiags, out bool allViable);
            bool hasErrors = candidateDiags.Any(d => d.DefaultSeverity == (int)DiagnosticSeverity.Error);
            if (allViable && !hasErrors)
            {
                ctx.Diagnostics.AddRange(candidateDiags);
                selectedFactory = candidate;
                strategy = new Models.ConstructionStrategy.FactoryMethod(candidate.Name, paramMappings.AsEquatableArray());
                var factoryParamNames = new HashSet<string>(candidate.Parameters.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
                targetProperties = targetProperties.Where(p => !factoryParamNames.Contains(p.Name)).ToList();
                return true;
            }
        }

        strategy = new Models.ConstructionStrategy.ObjectInitializer();
        selectedFactory = null;
        ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.MapFactoryMethodNotFound,
            DiagnosticLocationHelper.GetAttributeLocation(factoryAttr, ctx.MethodSymbol),
            factoryName,
            ctx.TargetType.ToDisplayString()));
        return false;
    }
}
