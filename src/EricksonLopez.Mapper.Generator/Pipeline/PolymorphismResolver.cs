// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class PolymorphismResolver
{
    public static bool ShouldEmitIncompletePolymorphismWarning(
        INamedTypeSymbol mapperSymbol,
        ITypeSymbol sourceType,
        List<(ITypeSymbol SourceSymbol, Models.DerivedTypeMapping Mapping)> derivedEntries,
        Compilation compilation)
    {
        if (derivedEntries.Count == 0)
        {
            return false;
        }

        if (derivedEntries.Any(e => string.IsNullOrEmpty(e.Mapping.MethodName)))
        {
            return true;
        }

        var unwrappedSource = SymbolTypeHelpers.UnwrapNullable(sourceType);
        var coveredSources = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        foreach (var entry in derivedEntries)
        {
            coveredSources.Add(entry.SourceSymbol);
        }

        var concreteSubtypes = new List<INamedTypeSymbol>();
        CollectConcreteSubtypes(compilation.Assembly.GlobalNamespace, unwrappedSource, mapperSymbol, compilation, concreteSubtypes);

        foreach (var subtype in concreteSubtypes)
        {
            if (!IsTypeCovered(subtype, coveredSources))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsTypeCovered(ITypeSymbol concreteType, HashSet<ITypeSymbol> coveredSources)
    {
        if (coveredSources.Contains(concreteType))
        {
            return true;
        }

        foreach (var covered in coveredSources)
        {
            if (IsSubtypeOf(concreteType, covered))
            {
                return true;
            }
        }

        return false;
    }

    private static void CollectConcreteSubtypes(
        INamespaceOrTypeSymbol container,
        ITypeSymbol baseType,
        INamedTypeSymbol mapperSymbol,
        Compilation compilation,
        List<INamedTypeSymbol> results)
    {
        if (container is INamespaceSymbol ns)
        {
            foreach (var member in ns.GetMembers())
            {
                CollectConcreteSubtypes(member, baseType, mapperSymbol, compilation, results);
            }
            return;
        }

        if (container is INamedTypeSymbol type)
        {
            if (!type.IsAbstract &&
                type.TypeKind is TypeKind.Class or TypeKind.Struct &&
                compilation.IsSymbolAccessibleWithin(type, mapperSymbol) &&
                (SymbolEqualityComparer.Default.Equals(type, baseType) || IsSubtypeOf(type, baseType)))
            {
                results.Add(type);
            }

            foreach (var nested in type.GetTypeMembers())
            {
                CollectConcreteSubtypes(nested, baseType, mapperSymbol, compilation, results);
            }
        }
    }

    public static List<Models.DerivedTypeMapping> SortDerivedTypesTopologically(
        List<(ITypeSymbol SourceSymbol, Models.DerivedTypeMapping Mapping)> entries)
    {
        int n = entries.Count;
        if (n <= 1)
        {
            return entries.Select(e => e.Mapping).ToList();
        }

        var adj = new List<int>[n];
        var inDegree = new int[n];
        for (int i = 0; i < n; i++)
        {
            adj[i] = new List<int>();
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (i != j && IsSubtypeOf(entries[i].SourceSymbol, entries[j].SourceSymbol))
                {
                    adj[i].Add(j);
                    inDegree[j]++;
                }
            }
        }

        int CompareEntries(int a, int b)
        {
            int depthCmp = GetInheritanceDepth(entries[b].SourceSymbol).CompareTo(GetInheritanceDepth(entries[a].SourceSymbol));
            if (depthCmp != 0) return depthCmp;

            int srcCmp = StringComparer.Ordinal.Compare(entries[a].Mapping.SourceType, entries[b].Mapping.SourceType);
            if (srcCmp != 0) return srcCmp;

            return StringComparer.Ordinal.Compare(entries[a].Mapping.TargetType, entries[b].Mapping.TargetType);
        }

        var ready = new List<int>();
        var visited = new bool[n];
        for (int i = 0; i < n; i++)
        {
            if (inDegree[i] == 0)
            {
                ready.Add(i);
            }
        }

        var result = new List<Models.DerivedTypeMapping>(n);
        while (ready.Count > 0)
        {
            ready.Sort(CompareEntries);
            int u = ready[0];
            ready.RemoveAt(0);
            visited[u] = true;
            result.Add(entries[u].Mapping);

            foreach (int v in adj[u])
            {
                inDegree[v]--;
                if (inDegree[v] == 0)
                {
                    ready.Add(v);
                }
            }
        }

        if (result.Count < n)
        {
            var remaining = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (!visited[i])
                {
                    remaining.Add(i);
                }
            }
            remaining.Sort(CompareEntries);
            foreach (int idx in remaining)
            {
                result.Add(entries[idx].Mapping);
            }
        }

        return result;
    }

    private static bool IsSubtypeOf(ITypeSymbol candidateSub, ITypeSymbol candidateSuper)
    {
        if (SymbolEqualityComparer.Default.Equals(candidateSub, candidateSuper))
        {
            return false;
        }

        if (candidateSuper.TypeKind == TypeKind.Interface)
        {
            return candidateSub.AllInterfaces.Any(i => SymbolEqualityComparer.Default.Equals(i, candidateSuper));
        }

        var current = candidateSub.BaseType;
        while (current != null)
        {
            if (SymbolEqualityComparer.Default.Equals(current, candidateSuper))
            {
                return true;
            }
            current = current.BaseType;
        }

        return false;
    }

    private static int GetInheritanceDepth(ITypeSymbol type)
    {
        int depth = 0;
        for (var current = type; current != null; current = current.BaseType)
        {
            depth++;
        }
        return depth + type.AllInterfaces.Length;
    }
}
