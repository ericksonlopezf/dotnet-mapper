// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class ConstructionResolver
{
    public static bool TryResolveConstruction(
        MethodMappingContext ctx,
        List<IPropertySymbol> allTargetProperties,
        ref List<IPropertySymbol> targetProperties,
        out Models.ConstructionStrategy strategy,
        out IMethodSymbol? selectedCtorOrFactory,
        out bool ctorHasSetsRequired)
    {
        strategy = new Models.ConstructionStrategy.ObjectInitializer();
        selectedCtorOrFactory = null;
        ctorHasSetsRequired = false;

        var constructors = ctx.UnwrappedTarget is INamedTypeSymbol namedTargetType
            ? namedTargetType.Constructors.Where(c => !c.IsStatic && ctx.Compilation.IsSymbolAccessibleWithin(c, ctx.MapperSymbol)).ToList()
            : new List<IMethodSymbol>();

        var factoryAttr = ctx.MethodSymbol.GetAttributes().FirstOrDefault(a =>
            RoslynInvariants.GetAttributeClassName(a) is "MapFactoryAttribute");

        if (ctx.UnwrappedTarget is INamedTypeSymbol ntt &&
            factoryAttr != null &&
            factoryAttr.ConstructorArguments.Length == 1 &&
            factoryAttr.ConstructorArguments[0].Value is string factoryName)
        {
            var factories = ntt.GetMembers().OfType<IMethodSymbol>()
                .Where(m => m.IsStatic && ctx.Compilation.IsSymbolAccessibleWithin(m, ctx.MapperSymbol) &&
                            m.Name == factoryName && SymbolEqualityComparer.Default.Equals(m.ReturnType, ctx.UnwrappedTarget))
                .ToList();

            if (factories.Count == 0)
            {
                ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.MapFactoryMethodNotFound,
                    DiagnosticLocationHelper.GetAttributeLocation(factoryAttr, ctx.MethodSymbol),
                    factoryName,
                    ctx.TargetType.ToDisplayString()));
                return false;
            }

            return FactoryOverloadResolver.TrySelectFactoryOverload(
                ctx, factories, factoryAttr, factoryName, ref targetProperties, out strategy, out selectedCtorOrFactory);
        }

        if (ctx.UnwrappedTarget.IsAbstract || ctx.UnwrappedTarget.TypeKind == TypeKind.Interface)
        {
            ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.MissingFactoryOrConstructor,
                RoslynInvariants.GetLocation(ctx.MethodSymbol),
                ctx.TargetType.ToDisplayString()));
            return false;
        }

        var explicitParamlessCtor = constructors.FirstOrDefault(c => c.Parameters.Length == 0 && !c.IsImplicitlyDeclared);
        var implicitParamlessCtor = constructors.FirstOrDefault(c => c.Parameters.Length == 0 && c.IsImplicitlyDeclared);
        var paramlessCtor = explicitParamlessCtor ?? implicitParamlessCtor;
        var parameterizedCtors = constructors.Where(c => c.Parameters.Length > 0).ToList();

        if (ctx.UnwrappedTarget.IsValueType)
        {
            bool hasUnsettableMembers = ctx.UnwrappedTarget.IsReadOnly || allTargetProperties.Any(p =>
                p.Name != "EqualityContract" && !MemberResolutionEngine.HasMapperIgnore(p) &&
                (p.IsReadOnly || p.SetMethod == null || !ctx.Compilation.IsSymbolAccessibleWithin(p.SetMethod, ctx.MapperSymbol)));

            if (parameterizedCtors.Count > 0 && (explicitParamlessCtor == null || hasUnsettableMembers))
            {
                return ResolveParameterizedConstructor(ctx, parameterizedCtors, ref targetProperties, out strategy, out selectedCtorOrFactory, out ctorHasSetsRequired);
            }
            if (paramlessCtor != null)
            {
                selectedCtorOrFactory = paramlessCtor;
                return true;
            }
        }
        else if (paramlessCtor != null)
        {
            selectedCtorOrFactory = paramlessCtor;
            return true;
        }
        else if (parameterizedCtors.Count > 0)
        {
            return ResolveParameterizedConstructor(ctx, parameterizedCtors, ref targetProperties, out strategy, out selectedCtorOrFactory, out ctorHasSetsRequired);
        }

        ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.MissingFactoryOrConstructor,
            RoslynInvariants.GetLocation(ctx.MethodSymbol),
            ctx.TargetType.ToDisplayString()));
        return false;
    }

    private static bool ResolveParameterizedConstructor(
        MethodMappingContext ctx,
        List<IMethodSymbol> parameterizedCtors,
        ref List<IPropertySymbol> targetProperties,
        out Models.ConstructionStrategy strategy,
        out IMethodSymbol? selectedCtor,
        out bool ctorHasSetsRequired)
    {
        if (parameterizedCtors.Count > 1)
        {
            ctx.Diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.AmbiguousConstructor,
                RoslynInvariants.GetLocation(ctx.MethodSymbol),
                ctx.TargetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
            strategy = new Models.ConstructionStrategy.ObjectInitializer();
            selectedCtor = null;
            ctorHasSetsRequired = false;
            return false;
        }

        selectedCtor = parameterizedCtors[0];
        var paramMappings = ParameterMappingResolver.ResolveParameters(selectedCtor.Parameters, ctx, ctx.Diagnostics, out _);
        strategy = new Models.ConstructionStrategy.ParameterizedConstructor(paramMappings.AsEquatableArray());
        ctorHasSetsRequired = HasSetsRequiredMembers(selectedCtor);
        var ctorParamNames = new HashSet<string>(selectedCtor.Parameters.Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
        bool hasSetsReq = ctorHasSetsRequired;
        targetProperties = targetProperties.Where(p => !ctorParamNames.Contains(p.Name) || (!hasSetsReq && p.IsRequired)).ToList();
        return true;
    }

    private static bool HasSetsRequiredMembers(IMethodSymbol ctor)
        => ctor.GetAttributes().Any(a =>
            a.AttributeClass?.Name == "SetsRequiredMembersAttribute" &&
            a.AttributeClass.ContainingNamespace?.ToDisplayString() == "System.Diagnostics.CodeAnalysis");
}
