// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

internal static class CycleDetector
{
    private const byte StateUnvisited = 0;
    private const byte StateVisiting = 1;
    private const byte StateVisitedCycleFree = 2;
    private const byte StateVisitedReachesCycle = 3;

    public static void DetectCycles(
        List<Models.MethodMapping> methods,
        List<Models.DiagnosticInfo> diagnostics,
        Location location,
        CancellationToken cancellationToken = default)
    {
        DetectCycles(methods, diagnostics, location, methodLocations: null, externalEdges: null, cancellationToken);
    }

    public static void DetectCycles(
        List<Models.MethodMapping> methods,
        List<Models.DiagnosticInfo> diagnostics,
        Location fallbackLocation,
        IReadOnlyDictionary<string, Location>? methodLocations,
        IReadOnlyDictionary<string, List<string>>? externalEdges = null,
        CancellationToken cancellationToken = default)
    {
        var adjacencyList = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var methodKeysByName = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var m in methods)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var deps = new List<string>();
            ExtractMethodDependencies(m.Construction, deps);
            foreach (var mem in m.Members) ExtractMethodDependencies(mem.Strategy, deps);
            foreach (var d in m.DerivedTypes)
            {
                if (!string.IsNullOrEmpty(d.MethodName))
                {
                    deps.Add(!string.IsNullOrEmpty(d.SourceType) ? $"{d.MethodName}({d.SourceType})" : d.MethodName!);
                }
            }

            string key = GetMethodKey(m);
            if (externalEdges != null && externalEdges.TryGetValue(key, out var localExtDeps))
            {
                deps.AddRange(localExtDeps);
            }

            adjacencyList[key] = deps;

            if (!methodKeysByName.TryGetValue(m.MethodName, out var keys))
            {
                keys = new List<string>();
                methodKeysByName[m.MethodName] = keys;
            }
            keys.Add(key);
        }

        if (externalEdges != null)
        {
            foreach (var kvp in externalEdges)
            {
                if (!adjacencyList.ContainsKey(kvp.Key))
                {
                    adjacencyList[kvp.Key] = kvp.Value;
                }
            }
        }

        // 3-color DFS state (+ cached cycle-reaching state for O(V+E) worst-case across cyclic graphs too):
        // 0 (absent) = Unvisited, 1 = Visiting (Gray), 2 = Visited/Cycle-Free (Black), 3 = Visited/Reaches-Cycle.
        var visitState = new Dictionary<string, byte>(StringComparer.Ordinal);
        var seenDiagnostics = new HashSet<(string FilePath, int Line, int Column, string MethodName)>();
        foreach (var d in diagnostics)
        {
            if (d.Id == DiagnosticDescriptors.CircularReference.Id && d.Args.Count == 1)
            {
                seenDiagnostics.Add((d.FilePath, d.Line, d.Column, d.Args[0]));
            }
        }

        foreach (var m in methods)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string key = GetMethodKey(m);
            if (HasCycle(key, adjacencyList, methodKeysByName, visitState, cancellationToken))
            {
                Location targetLocation = methodLocations != null && methodLocations.TryGetValue(key, out var specificLoc)
                    ? specificLoc
                    : fallbackLocation;

                var lineSpan = targetLocation.GetLineSpan();
                string filePath = targetLocation.SourceTree != null ? targetLocation.SourceTree.FilePath : "";
                int line = lineSpan.StartLinePosition.Line;
                int column = lineSpan.StartLinePosition.Character;

                if (seenDiagnostics.Add((filePath, line, column, m.MethodName)))
                {
                    diagnostics.Add(new Models.DiagnosticInfo(
                        DiagnosticDescriptors.CircularReference.Id,
                        DiagnosticDescriptors.CircularReference.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        DiagnosticDescriptors.CircularReference.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        DiagnosticDescriptors.CircularReference.Category,
                        (int)DiagnosticDescriptors.CircularReference.DefaultSeverity,
                        DiagnosticDescriptors.CircularReference.IsEnabledByDefault,
                        filePath,
                        line,
                        column,
                        new[] { m.MethodName }.AsEquatableArray(),
                        targetLocation.SourceSpan.Start,
                        targetLocation.SourceSpan.Length));
                }
            }
        }
    }

    internal static string GetMethodKey(Models.MethodMapping m)
    {
        if (m.SourceType == null || string.IsNullOrEmpty(m.SourceType.FullyQualifiedName))
            return m.MethodName;
        return $"{m.MethodName}({m.SourceType.FullyQualifiedName})";
    }

    private struct Frame
    {
        public readonly string Node;
        public readonly List<string>? Edges;
        public int NextEdgeIndex;

        public Frame(string node, List<string>? edges)
        {
            Node = node;
            Edges = edges;
            NextEdgeIndex = 0;
        }
    }

    private static List<string>? ResolveEdges(
        string node,
        Dictionary<string, List<string>> graph,
        Dictionary<string, List<string>> methodKeysByName)
    {
        if (graph.TryGetValue(node, out var deps))
            return deps;

        if (methodKeysByName.TryGetValue(node, out var candidateKeys))
            return candidateKeys;

        return null;
    }

    private static bool HasCycle(
        string startNode,
        Dictionary<string, List<string>> graph,
        Dictionary<string, List<string>> methodKeysByName,
        Dictionary<string, byte> visitState,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (visitState.TryGetValue(startNode, out byte rootState))
        {
            return rootState == StateVisitedReachesCycle;
        }

        var stack = new Stack<Frame>();
        visitState[startNode] = StateVisiting;
        stack.Push(new Frame(startNode, ResolveEdges(startNode, graph, methodKeysByName)));

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var frame = stack.Peek();
            if (frame.Edges != null && frame.NextEdgeIndex < frame.Edges.Count)
            {
                string nextNode = frame.Edges[frame.NextEdgeIndex];
                stack.Pop();
                frame.NextEdgeIndex++;
                stack.Push(frame);

                if (visitState.TryGetValue(nextNode, out byte nextState))
                {
                    if (nextState == StateVisiting || nextState == StateVisitedReachesCycle)
                    {
                        while (stack.Count > 0)
                        {
                            visitState[stack.Pop().Node] = StateVisitedReachesCycle;
                        }
                        return true;
                    }

                    continue;
                }

                visitState[nextNode] = StateVisiting;
                stack.Push(new Frame(nextNode, ResolveEdges(nextNode, graph, methodKeysByName)));
            }
            else
            {
                stack.Pop();
                visitState[frame.Node] = StateVisitedCycleFree;
            }
        }

        return false;
    }

    private static void ExtractMethodDependencies(Models.ConstructionStrategy construction, List<string> deps)
    {
        if (construction is Models.ConstructionStrategy.ParameterizedConstructor pc)
        {
            foreach (var p in pc.Parameters) ExtractMethodDependencies(p.Strategy, deps);
        }
        else if (construction is Models.ConstructionStrategy.FactoryMethod fm)
        {
            foreach (var p in fm.Parameters) ExtractMethodDependencies(p.Strategy, deps);
        }
    }

    private static void ExtractMethodDependencies(Models.ConversionStrategy strategy, List<string> deps)
    {
        if (strategy is Models.ConversionStrategy.MapMethodInvocation m)
        {
            deps.Add(!string.IsNullOrEmpty(m.MethodKey) ? m.MethodKey : m.MethodName);
        }
        else if (strategy is Models.ConversionStrategy.EnumerableMapping eMap)
        {
            ExtractMethodDependencies(eMap.ElementStrategy, deps);
        }
        else if (strategy is Models.ConversionStrategy.DictionaryMapping dMap)
        {
            ExtractMethodDependencies(dMap.KeyStrategy, deps);
            ExtractMethodDependencies(dMap.ValueStrategy, deps);
        }
        else if (strategy is Models.ConversionStrategy.ValueObjectMapping voMap)
        {
            ExtractMethodDependencies(voMap.InnerStrategy, deps);
        }
    }
}
