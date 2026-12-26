// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class CrossMapperCycleScanner
{
    public static Dictionary<string, List<string>> CollectCrossMapperEdges(
        INamedTypeSymbol rootMapper,
        List<IMethodSymbol> rootMethods,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var externalEdges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var visitedTypes = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<INamedTypeSymbol>();

        visitedTypes.Add(rootMapper);
        foreach (var method in rootMethods)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string localKey = GetLocalMethodKey(method);
            var converterType = ResolveMethodConverterType(rootMapper, method);
            if (converterType != null)
            {
                var convertMethod = FindConvertMethod(converterType, method.Parameters[0].Type);
                if (convertMethod != null)
                {
                    AddEdge(externalEdges, localKey, GetCanonicalKey(convertMethod, rootMapper));
                    EnqueueIfInAssembly(converterType, compilation, visitedTypes, queue);
                }
            }

            if (method.PartialImplementationPart != null)
            {
                ScanMethodBodyInvocations(method.PartialImplementationPart, localKey, rootMapper, compilation, externalEdges, visitedTypes, queue, cancellationToken);
            }
        }

        // Scan any non-generated helper methods on rootMapper
        foreach (var member in rootMapper.GetMembers().OfType<IMethodSymbol>())
        {
            if (member.MethodKind == MethodKind.Ordinary &&
                !member.IsPartialDefinition &&
                member.PartialDefinitionPart == null &&
                member.DeclaringSyntaxReferences.Length > 0)
            {
                string canonicalKey = GetLocalMethodKey(member);
                ScanMethodBodyInvocations(member, canonicalKey, rootMapper, compilation, externalEdges, visitedTypes, queue, cancellationToken);
            }
        }

        while (queue.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentType = queue.Dequeue();
            bool isMapper = currentType.GetAttributes().Any(a =>
                RoslynInvariants.GetAttributeClassFullName(a) == "EricksonLopez.Mapper.MapperAttribute");

            foreach (var member in currentType.GetMembers().OfType<IMethodSymbol>())
            {
                if (member.MethodKind != MethodKind.Ordinary || member.IsImplicitlyDeclared) continue;
                if (member.PartialDefinitionPart != null) continue;

                string extKey = GetCanonicalKey(member, rootMapper);
                if (member.DeclaringSyntaxReferences.Length > 0)
                {
                    ScanMethodBodyInvocations(member, extKey, rootMapper, compilation, externalEdges, visitedTypes, queue, cancellationToken);
                }
                if (member.PartialImplementationPart != null && member.PartialImplementationPart.DeclaringSyntaxReferences.Length > 0)
                {
                    ScanMethodBodyInvocations(member.PartialImplementationPart, extKey, rootMapper, compilation, externalEdges, visitedTypes, queue, cancellationToken);
                }

                if (isMapper && member.Parameters.Length == 1 && !member.ReturnsVoid &&
                    (member.IsPartialDefinition || (currentType.TypeKind == TypeKind.Interface && member.IsAbstract)) &&
                    member.PartialImplementationPart == null)
                {
                    var convType = ResolveMethodConverterType(currentType, member);
                    if (convType != null)
                    {
                        var convertMethod = FindConvertMethod(convType, member.Parameters[0].Type);
                        if (convertMethod != null)
                        {
                            AddEdge(externalEdges, extKey, GetCanonicalKey(convertMethod, rootMapper));
                            EnqueueIfInAssembly(convType, compilation, visitedTypes, queue);
                        }
                    }

                    AddExternalMapperStructuralEdges(currentType, member, extKey, rootMapper, externalEdges);
                }
            }
        }

        return externalEdges;
    }

    private static void ScanMethodBodyInvocations(
        IMethodSymbol method,
        string sourceKey,
        INamedTypeSymbol rootMapper,
        Compilation compilation,
        Dictionary<string, List<string>> externalEdges,
        HashSet<ITypeSymbol> visitedTypes,
        Queue<INamedTypeSymbol> queue,
        CancellationToken cancellationToken)
    {
        foreach (var syntaxRef in method.DeclaringSyntaxReferences)
        {
            var syntax = syntaxRef.GetSyntax(cancellationToken);
            var tree = syntax.SyntaxTree;
            if (!compilation.ContainsSyntaxTree(tree)) continue;

            var model = compilation.GetSemanticModel(tree);
            foreach (var inv in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var targetMethod = model.GetSymbolInfo(inv, cancellationToken).Symbol as IMethodSymbol;
                if (targetMethod == null) continue;

                var containingType = targetMethod.ContainingType;
                if (containingType == null) continue;

                string targetKey = GetCanonicalKey(targetMethod, rootMapper);
                AddEdge(externalEdges, sourceKey, targetKey);

                if (!SymbolEqualityComparer.Default.Equals(containingType, rootMapper))
                {
                    EnqueueIfInAssembly(containingType, compilation, visitedTypes, queue);
                }
            }
        }
    }

    private static void AddExternalMapperStructuralEdges(
        INamedTypeSymbol mapperType,
        IMethodSymbol method,
        string extKey,
        INamedTypeSymbol rootMapper,
        Dictionary<string, List<string>> externalEdges)
    {
        var otherMethods = mapperType.GetMembers().OfType<IMethodSymbol>()
            .Where(m => m.MethodKind == MethodKind.Ordinary && m.Parameters.Length == 1 && !m.ReturnsVoid &&
                        !SymbolEqualityComparer.Default.Equals(m, method))
            .ToList();

        foreach (var attr in method.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassName(attr) is "MapDerivedTypeAttribute" &&
                attr.ConstructorArguments.Length >= 2 &&
                attr.ConstructorArguments[0].Value is ITypeSymbol derivedSrc &&
                attr.ConstructorArguments[1].Value is ITypeSymbol derivedDst)
            {
                var match = otherMethods.FirstOrDefault(m =>
                    SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, derivedSrc) &&
                    SymbolEqualityComparer.Default.Equals(m.ReturnType, derivedDst));
                if (match != null) AddEdge(externalEdges, extKey, GetCanonicalKey(match, rootMapper));
            }
        }

        var srcProps = MemberResolutionEngine.GetAllProperties(SymbolTypeHelpers.UnwrapNullable(method.Parameters[0].Type));
        var dstProps = MemberResolutionEngine.GetAllProperties(SymbolTypeHelpers.UnwrapNullable(method.ReturnType));
        foreach (var dp in dstProps)
        {
            var sp = srcProps.FirstOrDefault(p => string.Equals(p.Name, dp.Name, StringComparison.OrdinalIgnoreCase));
            if (sp == null) continue;

            var match = otherMethods.FirstOrDefault(m =>
                SymbolEqualityComparer.Default.Equals(SymbolTypeHelpers.UnwrapNullable(m.Parameters[0].Type), SymbolTypeHelpers.UnwrapNullable(sp.Type)) &&
                SymbolEqualityComparer.Default.Equals(SymbolTypeHelpers.UnwrapNullable(m.ReturnType), SymbolTypeHelpers.UnwrapNullable(dp.Type)));
            if (match != null) AddEdge(externalEdges, extKey, GetCanonicalKey(match, rootMapper));
        }
    }

    private static INamedTypeSymbol? ResolveMethodConverterType(INamedTypeSymbol mapperType, IMethodSymbol method)
    {
        foreach (var attr in method.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassName(attr) is not "UseConverterAttribute" || attr.ConstructorArguments.Length == 0)
                continue;

            if (attr.ConstructorArguments[0].Value is INamedTypeSymbol convType)
                return convType;

            if (attr.ConstructorArguments[0].Value is string fieldName)
            {
                foreach (var t in RoslynInvariants.GetBaseTypesAndSelf(mapperType))
                {
                    foreach (var m in t.GetMembers(fieldName))
                    {
                        if (m is IFieldSymbol f && f.Type is INamedTypeSymbol ft) return ft;
                        if (m is IPropertySymbol p && p.Type is INamedTypeSymbol pt) return pt;
                    }
                }
            }
        }
        return null;
    }

    private static IMethodSymbol? FindConvertMethod(INamedTypeSymbol converterType, ITypeSymbol sourceType)
    {
        return converterType.GetMembers("Convert").OfType<IMethodSymbol>()
            .FirstOrDefault(m => m.Parameters.Length == 1 &&
                                 SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, sourceType))
            ?? converterType.GetMembers("Convert").OfType<IMethodSymbol>()
                .FirstOrDefault(m => m.Parameters.Length == 1);
    }

    private static void EnqueueIfInAssembly(
        INamedTypeSymbol type,
        Compilation compilation,
        HashSet<ITypeSymbol> visitedTypes,
        Queue<INamedTypeSymbol> queue)
    {
        if (SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) &&
            visitedTypes.Add(type))
        {
            queue.Enqueue(type);
        }
    }

    private static string GetCanonicalKey(
        IMethodSymbol method,
        INamedTypeSymbol rootMapper)
    {
        var canonical = method.PartialDefinitionPart ?? method;
        return SymbolEqualityComparer.Default.Equals(canonical.ContainingType, rootMapper)
            ? GetLocalMethodKey(canonical)
            : GetExternalMethodKey(canonical);
    }

    private static string GetLocalMethodKey(IMethodSymbol method)
    {
        if (method.Parameters.Length != 1) return method.Name;
        var unwrapped = SymbolTypeHelpers.UnwrapNullable(method.Parameters[0].Type);
        string fqn = unwrapped.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return $"{method.Name}({fqn})";
    }

    private static string GetExternalMethodKey(IMethodSymbol method)
    {
        string typeFqn = method.ContainingType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        return $"{typeFqn}::{GetLocalMethodKey(method)}";
    }

    private static void AddEdge(Dictionary<string, List<string>> graph, string from, string to)
    {
        if (!graph.TryGetValue(from, out var list))
        {
            list = new List<string>();
            graph[from] = list;
        }
        if (!list.Contains(to)) list.Add(to);
    }
}
