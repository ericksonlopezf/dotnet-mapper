// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class MapperExtractor
{
    public static Models.MapperExtractionResult? Extract(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not INamedTypeSymbol mapperSymbol || mapperSymbol.TypeKind == TypeKind.Struct)
        {
            return null;
        }

        var firstMapperAttr = mapperSymbol.GetAttributes().FirstOrDefault(a =>
            RoslynInvariants.GetAttributeClassFullName(a) == "EricksonLopez.Mapper.MapperAttribute");
        if (firstMapperAttr?.ApplicationSyntaxReference != null)
        {
            var firstTree = firstMapperAttr.ApplicationSyntaxReference.SyntaxTree;
            var firstSpan = firstMapperAttr.ApplicationSyntaxReference.Span;
            bool isFirstDecl = context.Attributes.Any(a =>
                a.ApplicationSyntaxReference?.SyntaxTree == firstTree &&
                a.ApplicationSyntaxReference?.Span == firstSpan);
            if (!isFirstDecl)
            {
                return null;
            }
        }

        var assemblyDefaults = AssemblyAttributeExtractor.ExtractAssemblyDefaults(context.SemanticModel.Compilation.Assembly);
        return ProcessMapperSymbol(mapperSymbol, context.SemanticModel.Compilation, assemblyDefaults, cancellationToken);
    }

    public static Models.MapperExtractionResult? ProcessMapperSymbol(
        INamedTypeSymbol mapperSymbol,
        Compilation compilation,
        Models.AssemblyDefaults assemblyDefaults,
        CancellationToken cancellationToken)
    {
        if (mapperSymbol.TypeKind == TypeKind.Struct || !SymbolTypeHelpers.IsPartialDeclarationChain(mapperSymbol))
        {
            return null;
        }

        var diagnostics = new List<Models.DiagnosticInfo>();
        string accessibility = SymbolTypeHelpers.GetAccessibilityModifier(mapperSymbol);
        string ns = RoslynInvariants.GetContainingNamespace(mapperSymbol) ?? string.Empty;
        var containingTypes = SymbolTypeHelpers.GetContainingTypeDeclarations(mapperSymbol);
        string hintName = SymbolTypeHelpers.BuildHintName(mapperSymbol, accessibility);
        bool isInterface = mapperSymbol.TypeKind == TypeKind.Interface;

        if (SymbolTypeHelpers.HasTypeParameters(mapperSymbol))
        {
            diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedMapperDeclaration,
                RoslynInvariants.GetLocation(mapperSymbol),
                $"Open generic mapper type '{mapperSymbol.ToDisplayString()}' is not supported."));

            return new Models.MapperExtractionResult(null, new Models.DiagnosticsModel(diagnostics.AsEquatableArray()));
        }

        MethodSignatureCollector.ExtractClassSettings(mapperSymbol, assemblyDefaults, out bool isStrict, out int classEnumStrategy, out bool classEnumIgnoreCase);

        var allMethods = MethodSignatureCollector.CollectCandidateMethods(mapperSymbol, isInterface, diagnostics, cancellationToken);
        var methodMappings = new List<Models.MethodMapping>();
        var methodLocations = new Dictionary<string, Location>(StringComparer.Ordinal);

        foreach (var methodSymbol in allMethods)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (methodSymbol.PartialImplementationPart != null) continue;

            var mapping = ExtractMethodMapping(
                mapperSymbol, methodSymbol, allMethods, compilation,
                isStrict, classEnumStrategy, classEnumIgnoreCase, diagnostics);

            if (mapping != null)
            {
                methodMappings.Add(mapping);
                methodLocations[CycleDetector.GetMethodKey(mapping)] = RoslynInvariants.GetLocation(methodSymbol);
            }
        }

        var externalEdges = CrossMapperCycleScanner.CollectCrossMapperEdges(mapperSymbol, allMethods, compilation, cancellationToken);
        CycleDetector.DetectCycles(
            methodMappings, diagnostics, RoslynInvariants.GetLocation(mapperSymbol),
            methodLocations, externalEdges, cancellationToken);

        var diagModel = new Models.DiagnosticsModel(diagnostics.AsEquatableArray());
        var typeMapping = diagModel.HasErrors
            ? null
            : new Models.TypeMapping(
                ns, mapperSymbol.Name, mapperSymbol.IsStatic, methodMappings.AsEquatableArray(),
                accessibility, isInterface, mapperSymbol.IsRecord, containingTypes.AsEquatableArray(), hintName);

        return new Models.MapperExtractionResult(typeMapping, diagModel);
    }

    private static Models.MethodMapping? ExtractMethodMapping(
        INamedTypeSymbol mapperSymbol,
        IMethodSymbol methodSymbol,
        List<IMethodSymbol> allMethods,
        Compilation compilation,
        bool isStrict,
        int classEnumStrategy,
        bool classEnumIgnoreCase,
        List<Models.DiagnosticInfo> diagnostics)
    {
        var sourceType = methodSymbol.Parameters[0].Type;
        var targetType = methodSymbol.ReturnType;
        string parameterName = string.IsNullOrEmpty(methodSymbol.Parameters[0].Name) ? "source" : methodSymbol.Parameters[0].Name;
        string methodAccessibility = SymbolTypeHelpers.GetAccessibilityModifier(methodSymbol);

        var attrs = MethodAttributeParser.Parse(
            mapperSymbol, methodSymbol, sourceType, targetType, allMethods, compilation,
            classEnumStrategy, classEnumIgnoreCase, diagnostics);
        if (attrs.HasInvalidAttribute) return null;

        var derivedTypeMappings = PolymorphismResolver.SortDerivedTypesTopologically(attrs.DerivedTypeEntries);
        if (derivedTypeMappings.Count > 0 && (targetType.IsAbstract || targetType.TypeKind == TypeKind.Interface))
        {
            if (PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapperSymbol, sourceType, attrs.DerivedTypeEntries, compilation))
            {
                diagnostics.Add(DiagnosticLocationHelper.CreateDiagnostic(
                    DiagnosticDescriptors.AbstractBaseIncompletePolymorphism,
                    RoslynInvariants.GetLocation(methodSymbol),
                    targetType.ToDisplayString()));
            }

            return new Models.MethodMapping(
                methodSymbol.Name, SymbolTypeHelpers.CreateTypeReference(sourceType), SymbolTypeHelpers.CreateTypeReference(targetType),
                new Models.ConstructionStrategy.ObjectInitializer(), ImmutableArray<Models.MemberMapping>.Empty.AsEquatableArray(),
                isStrict, derivedTypeMappings.AsEquatableArray(), Accessibility: methodAccessibility, ParameterName: parameterName);
        }

        if (attrs.CustomConverter != null || attrs.CustomConverterField != null)
        {
            return new Models.MethodMapping(
                methodSymbol.Name, SymbolTypeHelpers.CreateTypeReference(sourceType), SymbolTypeHelpers.CreateTypeReference(targetType),
                new Models.ConstructionStrategy.ObjectInitializer(), ImmutableArray<Models.MemberMapping>.Empty.AsEquatableArray(),
                isStrict, derivedTypeMappings.AsEquatableArray(), attrs.CustomConverter, attrs.CustomConverterField,
                Accessibility: methodAccessibility, ParameterName: parameterName);
        }

        var unwrappedSource = SymbolTypeHelpers.UnwrapNullable(sourceType);
        var unwrappedTarget = SymbolTypeHelpers.UnwrapNullable(targetType);

        if (sourceType.TypeKind == TypeKind.Enum && targetType.TypeKind == TypeKind.Enum)
        {
            var strategy = ConversionStrategyFactory.GetConversionStrategy(
                sourceType, targetType, allMethods, diagnostics, RoslynInvariants.GetLocation(methodSymbol),
                methodSymbol.Name, isStrict, attrs.EnumStrategy, attrs.EnumIgnoreCase, attrs.ExplicitEnumValues,
                compilation, mapperSymbol);

            return new Models.MethodMapping(
                methodSymbol.Name, SymbolTypeHelpers.CreateTypeReference(sourceType), SymbolTypeHelpers.CreateTypeReference(targetType),
                new Models.ConstructionStrategy.ObjectInitializer(), new[] { new Models.MemberMapping("", "", strategy) }.AsEquatableArray(),
                isStrict, derivedTypeMappings.AsEquatableArray(), Accessibility: methodAccessibility, ParameterName: parameterName);
        }

        if (unwrappedSource.SpecialType != SpecialType.None || unwrappedTarget.SpecialType != SpecialType.None)
        {
            return MethodSignatureCollector.ExtractDirectConversionMethod(
                mapperSymbol, methodSymbol, sourceType, targetType, allMethods, compilation, attrs, isStrict, methodAccessibility, parameterName, diagnostics);
        }

        var allTargetProperties = MemberResolutionEngine.GetAllProperties(unwrappedTarget);
        var targetProperties = allTargetProperties
            .Where(p => p.Name != "EqualityContract" && !MemberResolutionEngine.HasMapperIgnore(p) &&
                        !p.IsReadOnly && p.SetMethod != null && compilation.IsSymbolAccessibleWithin(p.SetMethod, mapperSymbol))
            .OrderBy(p => p.Name)
            .ToList();

        var sourceProperties = MemberResolutionEngine.GetAllProperties(unwrappedSource)
            .Where(p => !MemberResolutionEngine.HasMapperIgnore(p))
            .ToList();

        var ctx = new MethodMappingContext(
            mapperSymbol, methodSymbol, compilation, allMethods, sourceType, targetType, unwrappedSource, unwrappedTarget,
            parameterName, sourceProperties, attrs.CustomMappings, attrs.IgnoredDestinations, attrs.IgnoredSources,
            attrs.NullFallbacks, attrs.MapValues, attrs.ExplicitEnumValues, isStrict, attrs.EnumStrategy, attrs.EnumIgnoreCase, diagnostics);

        if (!ConstructionResolver.TryResolveConstruction(
            ctx, allTargetProperties, ref targetProperties, out var constructionStrategy, out var selectedCtorOrFactory, out bool ctorHasSetsRequired))
        {
            return null;
        }

        AttributeValidator.ValidateUnknownIgnores(
            methodSymbol, unwrappedSource, sourceProperties, allTargetProperties, selectedCtorOrFactory,
            attrs.MapIgnoreAttributes, attrs.MapIgnoreSourceAttributes, diagnostics);

        bool isFactory = constructionStrategy is Models.ConstructionStrategy.FactoryMethod;
        var memberMappings = MemberMappingResolver.ResolveMembers(ctx, allTargetProperties, targetProperties, isFactory, ctorHasSetsRequired);

        return new Models.MethodMapping(
            methodSymbol.Name, SymbolTypeHelpers.CreateTypeReference(sourceType), SymbolTypeHelpers.CreateTypeReference(targetType),
            constructionStrategy, memberMappings.AsEquatableArray(), isStrict, derivedTypeMappings.AsEquatableArray(),
            attrs.CustomConverter, attrs.CustomConverterField, Accessibility: methodAccessibility, ParameterName: parameterName);
    }
}
