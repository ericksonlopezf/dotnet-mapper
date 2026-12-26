// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

/// <summary>
/// Provides Roslyn symbol inspection helpers for resolving source property paths and mapping attributes.
/// </summary>
internal static class MemberResolutionEngine
{
    /// <summary>
    /// Determines whether the specified symbol or any overridden base property or implemented interface property
    /// is annotated with <c>[MapperIgnore]</c>.
    /// </summary>
    /// <param name="symbol">The symbol to inspect.</param>
    /// <returns><see langword="true"/> if the symbol is ignored; otherwise, <see langword="false"/>.</returns>
    public static bool HasMapperIgnore(ISymbol symbol)
    {
        if (HasMapperIgnoreDirect(symbol))
        {
            return true;
        }

        if (symbol is IPropertySymbol prop)
        {
            var current = prop;
            while (current != null)
            {
                if (HasMapperIgnoreDirect(current))
                {
                    return true;
                }

                foreach (var explicitImpl in current.ExplicitInterfaceImplementations)
                {
                    if (HasMapperIgnoreDirect(explicitImpl))
                    {
                        return true;
                    }
                }

                var containingType = current.ContainingType;
                if (containingType != null)
                {
                    foreach (var iface in containingType.AllInterfaces)
                    {
                        foreach (var ifaceProp in iface.GetMembers(current.Name).OfType<IPropertySymbol>())
                        {
                            if (HasMapperIgnoreDirect(ifaceProp))
                            {
                                var impl = containingType.FindImplementationForInterfaceMember(ifaceProp);
                                if (SymbolEqualityComparer.Default.Equals(impl, current))
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }

                current = current.OverriddenProperty;
            }
        }

        return false;
    }

    private static bool HasMapperIgnoreDirect(ISymbol symbol)
    {
        foreach (var attr in symbol.GetAttributes())
        {
            var name = RoslynInvariants.GetAttributeClassName(attr);
            if (name is "MapperIgnoreAttribute" or "MapperIgnore")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a source member name or dotted path is ignored either directly
    /// or via an ignored ancestor prefix in <paramref name="ignoredSources"/>.
    /// </summary>
    /// <param name="path">The source property name or dotted property path.</param>
    /// <param name="ignoredSources">The set of source names ignored via <c>[MapIgnoreSource]</c>.</param>
    /// <returns><see langword="true"/> if the path or any ancestor segment is ignored; otherwise, <see langword="false"/>.</returns>
    public static bool IsSourcePathIgnored(string path, HashSet<string> ignoredSources)
    {
        if (string.IsNullOrWhiteSpace(path) || ignoredSources == null || ignoredSources.Count == 0)
        {
            return false;
        }

        if (ignoredSources.Contains(path))
        {
            return true;
        }

        foreach (var rawIgnored in ignoredSources)
        {
            if (string.IsNullOrWhiteSpace(rawIgnored))
            {
                continue;
            }

            string ignored = rawIgnored.Trim();
            if (string.Equals(path, ignored, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (path.StartsWith(ignored, StringComparison.OrdinalIgnoreCase) &&
                path.Length > ignored.Length &&
                path[ignored.Length] == '.')
            {
                return true;
            }
        }

        return false;
    }

    public static List<IPropertySymbol> GetAllProperties(ITypeSymbol typeSymbol)
    {
        if (typeSymbol.TypeKind == TypeKind.Interface)
        {
            return GetInterfaceProperties(typeSymbol);
        }

        var properties = new Dictionary<string, IPropertySymbol>(StringComparer.Ordinal);
        foreach (var currentType in RoslynInvariants.GetBaseTypesAndSelf(typeSymbol))
        {
            foreach (var prop in currentType.GetMembers().OfType<IPropertySymbol>())
            {
                if (!prop.IsStatic && !prop.IsIndexer && !properties.ContainsKey(prop.Name))
                {
                    properties.Add(prop.Name, prop);
                }
            }
        }

        return properties.Values.ToList();
    }

    private static List<IPropertySymbol> GetInterfaceProperties(ITypeSymbol interfaceSymbol)
    {
        var result = new List<IPropertySymbol>();
        var declaredOnSelf = new HashSet<string>(StringComparer.Ordinal);

        foreach (var prop in interfaceSymbol.GetMembers().OfType<IPropertySymbol>())
        {
            if (!prop.IsStatic && !prop.IsIndexer && declaredOnSelf.Add(prop.Name))
            {
                result.Add(prop);
            }
        }

        var inheritedByName = new Dictionary<string, List<(INamedTypeSymbol Interface, IPropertySymbol Property)>>(StringComparer.Ordinal);
        foreach (var iface in interfaceSymbol.AllInterfaces)
        {
            foreach (var prop in iface.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.IsStatic || prop.IsIndexer || declaredOnSelf.Contains(prop.Name))
                {
                    continue;
                }

                if (!inheritedByName.TryGetValue(prop.Name, out var list))
                {
                    list = new List<(INamedTypeSymbol, IPropertySymbol)>();
                    inheritedByName[prop.Name] = list;
                }

                list.Add((iface, prop));
            }
        }

        foreach (var kvp in inheritedByName)
        {
            var candidates = kvp.Value;
            if (candidates.Count == 1)
            {
                result.Add(candidates[0].Property);
                continue;
            }

            // Exclude base interface properties shadowed by a more derived interface in the same list.
            // Sibling diamond interfaces (IC : IA, IB both declaring Code) remain as multiple entries
            // so MatchProperty reports ELM005.
            foreach (var candidate in candidates)
            {
                bool isShadowed = candidates.Any(other =>
                    !SymbolEqualityComparer.Default.Equals(other.Interface, candidate.Interface) &&
                    other.Interface.AllInterfaces.Contains(candidate.Interface, SymbolEqualityComparer.Default));

                if (!isShadowed)
                {
                    result.Add(candidate.Property);
                }
            }
        }

        return result;
    }

    public static IPropertySymbol? MatchProperty(List<IPropertySymbol> sourceProperties, string targetName, IMethodSymbol methodSymbol, string destName, List<Models.DiagnosticInfo> diagnostics)
    {
        var exactMatches = sourceProperties.Where(p => p.Name == targetName).ToList();
        if (exactMatches.Count == 1) return exactMatches[0];
        if (exactMatches.Count > 1)
        {
            ReportAmbiguousMatch(diagnostics, methodSymbol, destName);
            return null;
        }

        var matches = sourceProperties.Where(p => string.Equals(p.Name, targetName, StringComparison.OrdinalIgnoreCase)).ToList();
        if (matches.Count == 1) return matches[0];
        if (matches.Count > 0)
        {
            ReportAmbiguousMatch(diagnostics, methodSymbol, destName);
            return null;
        }
        return null;
    }

    private static void ReportAmbiguousMatch(List<Models.DiagnosticInfo> diagnostics, IMethodSymbol methodSymbol, string destName)
    {
        var loc = RoslynInvariants.GetLocation(methodSymbol);
        var lineSpan = loc.GetLineSpan();
        diagnostics.Add(new Models.DiagnosticInfo(
            DiagnosticDescriptors.AmbiguousPropertyMatch.Id,
            DiagnosticDescriptors.AmbiguousPropertyMatch.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
            DiagnosticDescriptors.AmbiguousPropertyMatch.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            DiagnosticDescriptors.AmbiguousPropertyMatch.Category,
            (int)DiagnosticDescriptors.AmbiguousPropertyMatch.DefaultSeverity,
            DiagnosticDescriptors.AmbiguousPropertyMatch.IsEnabledByDefault,
            loc.SourceTree?.FilePath ?? "",
            lineSpan.StartLinePosition.Line,
            lineSpan.StartLinePosition.Character,
            new[] { destName }.AsEquatableArray(),
            loc.SourceSpan.Start,
            loc.SourceSpan.Length));
    }

    public static PropertyPathResolution? ResolvePropertyPath(
        ITypeSymbol rootType,
        string path,
        IMethodSymbol methodSymbol,
        string destName,
        List<Models.DiagnosticInfo> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        var segments = path.Split('.');
        ITypeSymbol currentType = rootType;
        bool isPathNullable = false;
        var resolvedProps = new List<IPropertySymbol>();

        for (int i = 0; i < segments.Length; i++)
        {
            string segment = segments[i].Trim();
            if (string.IsNullOrEmpty(segment))
            {
                ReportUnresolvableSegment(diagnostics, methodSymbol, segment, path, destName);
                return null;
            }

            var unwrappedType = UnwrapNullable(currentType);
            var props = GetAllProperties(unwrappedType);
            int diagCountBefore = diagnostics.Count;
            var matchedProp = MatchProperty(props, segment, methodSymbol, destName, diagnostics);
            if (matchedProp == null)
            {
                if (diagnostics.Count == diagCountBefore)
                {
                    ReportUnresolvableSegment(diagnostics, methodSymbol, segment, path, destName);
                }
                return null;
            }

            if (HasMapperIgnore(matchedProp))
            {
                ReportUnresolvableSegment(diagnostics, methodSymbol, segment, path, destName);
                return null;
            }

            var propType = matchedProp.Type;

            if (IsNullableType(propType))
            {
                isPathNullable = true;
            }

            resolvedProps.Add(matchedProp);
            currentType = propType;
        }

        var lastProp = resolvedProps[resolvedProps.Count - 1];
        string formatted = BuildFormattedPath(resolvedProps);
        return new PropertyPathResolution(lastProp.Type, isPathNullable, formatted, lastProp.Name);
    }

    private static string BuildFormattedPath(List<IPropertySymbol> resolvedProps)
    {
        var sb = new StringBuilder();
        ITypeSymbol? currentType = null;

        for (int i = 0; i < resolvedProps.Count; i++)
        {
            if (i > 0 && currentType != null)
            {
                bool prevCanBeNull = IsNullableType(currentType);
                sb.Append(prevCanBeNull ? "?." : ".");
            }
            sb.Append(CodeEmitter.EscapeIdentifier(resolvedProps[i].Name));
            currentType = resolvedProps[i].Type;
        }
        return sb.ToString();
    }

    private static void ReportUnresolvableSegment(
        List<Models.DiagnosticInfo> diagnostics,
        IMethodSymbol methodSymbol,
        string segment,
        string path,
        string destName)
    {
        var loc = GetMapPropertyLocation(methodSymbol, path, destName);
        var lineSpan = loc.GetLineSpan();
        var descriptor = DiagnosticDescriptors.UnresolvablePropertyPath;
        diagnostics.Add(new Models.DiagnosticInfo(
            descriptor.Id,
            descriptor.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
            descriptor.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            descriptor.Category,
            (int)descriptor.DefaultSeverity,
            descriptor.IsEnabledByDefault,
            loc.SourceTree?.FilePath ?? "",
            lineSpan.StartLinePosition.Line,
            lineSpan.StartLinePosition.Character,
            new[] { segment, path, destName }.AsEquatableArray(),
            loc.SourceSpan.Start,
            loc.SourceSpan.Length));
    }

    private static Location GetMapPropertyLocation(IMethodSymbol methodSymbol, string path, string destName)
    {
        Location? attrLoc = null;
        foreach (var attr in methodSymbol.GetAttributes())
        {
            var name = RoslynInvariants.GetAttributeClassName(attr);
            if (name is "MapPropertyAttribute" or "MapProperty" &&
                attr.ConstructorArguments.Length >= 2 &&
                attr.ConstructorArguments[0].Value is string src &&
                attr.ConstructorArguments[1].Value is string dst &&
                string.Equals(dst, destName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(src, path, StringComparison.Ordinal))
            {
                var candidate = attr.ApplicationSyntaxReference?.GetSyntax().GetLocation();
                if (candidate != null)
                {
                    attrLoc = candidate;
                }
            }
        }

        return attrLoc ?? RoslynInvariants.GetLocation(methodSymbol);
    }

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return named.TypeArguments[0];
        }
        return type;
    }

    private static bool IsNullableType(ITypeSymbol type)
        => type.NullableAnnotation == NullableAnnotation.Annotated ||
           (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T);
}
