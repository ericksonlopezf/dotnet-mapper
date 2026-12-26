// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

internal static class ConversionStrategyFactory
{
    private static readonly SymbolDisplayFormat TypeArgumentFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    private static ITypeSymbol UnwrapNullable(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            return named.TypeArguments[0];
        }
        return type;
    }

    private static bool IsNullableValueType(ITypeSymbol type)
        => type is INamedTypeSymbol named && named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    private static bool IsNullableType(ITypeSymbol type)
        => type.NullableAnnotation == NullableAnnotation.Annotated || IsNullableValueType(type);

    private static bool IsNonNullableType(ITypeSymbol type)
    {
        if (type.IsValueType)
        {
            return !IsNullableValueType(type);
        }
        return type.NullableAnnotation == NullableAnnotation.NotAnnotated;
    }

    private static bool IsNamedType(INamedTypeSymbol type, string ns, string name)
        => string.Equals(type.ContainingNamespace?.ToDisplayString(), ns, StringComparison.Ordinal)
           && string.Equals(type.Name, name, StringComparison.Ordinal);

    private static bool IsCollectionInterface(INamedTypeSymbol type)
        => type.Name is "ICollection" or "IReadOnlyCollection"
           && string.Equals(type.ContainingNamespace?.ToDisplayString(), "System.Collections.Generic", StringComparison.Ordinal);

    private static bool HasComparerProperty(INamedTypeSymbol namedSource, ITypeSymbol srcElemOrKey, ITypeSymbol dstElemOrKey)
    {
        bool sameKeyNullability = SymbolEqualityComparer.Default.Equals(srcElemOrKey, dstElemOrKey)
            && IsNullableType(srcElemOrKey) == IsNullableType(dstElemOrKey);
        if (!sameKeyNullability)
        {
            return false;
        }

        return IsNamedType(namedSource, "System.Collections.Generic", "Dictionary")
            || IsNamedType(namedSource, "System.Collections.Generic", "HashSet")
            || IsNamedType(namedSource, "System.Collections.Frozen", "FrozenDictionary")
            || IsNamedType(namedSource, "System.Collections.Frozen", "FrozenSet");
    }

    private static void CheckCollectionElementNullability(
        ITypeSymbol sourceElement,
        ITypeSymbol targetElement,
        List<Models.DiagnosticInfo> diagnostics,
        Location location,
        string memberName)
    {
        if (IsNullableType(sourceElement) && IsNonNullableType(targetElement))
        {
            var lineSpan = location.GetLineSpan();
            var descriptor = DiagnosticDescriptors.NullabilityMismatch;
            diagnostics.Add(new Models.DiagnosticInfo(
                descriptor.Id,
                descriptor.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                descriptor.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                descriptor.Category,
                (int)descriptor.DefaultSeverity,
                descriptor.IsEnabledByDefault,
                location.SourceTree?.FilePath ?? "",
                lineSpan.StartLinePosition.Line,
                lineSpan.StartLinePosition.Character,
                new[] { memberName, sourceElement.ToDisplayString(), targetElement.ToDisplayString() }.AsEquatableArray(),
                location.SourceSpan.Start,
                location.SourceSpan.Length));
        }
    }

    private static bool IsImmutableCollection(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol named || !named.IsGenericType)
            return false;

        string ns = named.ContainingNamespace?.ToDisplayString() ?? "";
        if (ns == "System.Collections.Immutable")
        {
            return named.Name is "ImmutableArray" or "ImmutableList" or "IImmutableList"
                or "ImmutableHashSet" or "IImmutableSet"
                or "ImmutableDictionary" or "IImmutableDictionary";
        }

        if (ns == "System.Collections.Frozen")
        {
            return named.Name is "FrozenSet" or "FrozenDictionary";
        }

        return false;
    }

    private static bool IsExplicitValueObjectOrStrongId(INamedTypeSymbol type)
    {
        if (type.IsGenericType)
            return false;

        if (type.GetAttributes().Any(a => RoslynInvariants.GetAttributeClassName(a) is "ValueObjectAttribute" or "ValueObject"))
            return true;

        return type.AllInterfaces.Any(i =>
            (i.Name is "IDomainPrimitive" or "IStrongId" &&
             i.IsGenericType &&
             i.TypeArguments.Length == 2 &&
             SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type)) ||
            (i.Name == "IEntityId" && (!i.IsGenericType || i.TypeArguments.Length is 1 or 2)));
    }

    private static IPropertySymbol? GetSingleValueProperty(INamedTypeSymbol type)
    {
        var properties = new List<IPropertySymbol>();
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var current in RoslynInvariants.GetBaseTypesAndSelf(type))
        {
            if (current.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType)
            {
                continue;
            }

            foreach (var prop in current.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.DeclaredAccessibility == Accessibility.Public &&
                    !prop.IsStatic &&
                    !prop.IsIndexer &&
                    prop.GetMethod != null &&
                    prop.GetMethod.DeclaredAccessibility == Accessibility.Public &&
                    seenNames.Add(prop.Name))
                {
                    properties.Add(prop);
                }
            }
        }

        return properties.Count == 1 ? properties[0] : null;
    }

    private static bool IsAccessible(ISymbol symbol, Compilation? compilation, INamedTypeSymbol? mapperSymbol)
        => compilation != null && mapperSymbol != null
            ? compilation.IsSymbolAccessibleWithin(symbol, mapperSymbol)
            : symbol.DeclaredAccessibility == Accessibility.Public;

    private static IMethodSymbol? FindAccessibleConstructor(
        INamedTypeSymbol type,
        ITypeSymbol paramType,
        Compilation? compilation,
        INamedTypeSymbol? mapperSymbol)
    {
        return type.Constructors.FirstOrDefault(c =>
            !c.IsStatic &&
            c.Parameters.Length == 1 &&
            IsAccessible(c, compilation, mapperSymbol) &&
            SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, paramType));
    }

    private static IMethodSymbol? FindAccessibleCreateFactory(
        INamedTypeSymbol type,
        ITypeSymbol paramType,
        Compilation? compilation,
        INamedTypeSymbol? mapperSymbol)
    {
        foreach (var current in RoslynInvariants.GetBaseTypesAndSelf(type))
        {
            if (current.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType)
            {
                continue;
            }

            var method = current.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
                m.MethodKind == MethodKind.Ordinary &&
                m.IsStatic &&
                m.Name == "Create" &&
                m.Parameters.Length == 1 &&
                IsAccessible(m, compilation, mapperSymbol) &&
                SymbolEqualityComparer.Default.Equals(m.ReturnType, type) &&
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, paramType));

            if (method != null)
            {
                return method;
            }
        }

        return null;
    }

    public static Models.ConversionStrategy GetConversionStrategy(
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        List<IMethodSymbol> allMethods,
        List<Models.DiagnosticInfo> diagnostics,
        Location location,
        string memberName,
        bool isStrict,
        int enumStrategy = 0,
        bool enumIgnoreCase = false,
        Dictionary<string, string>? explicitEnumValues = null,
        Compilation? compilation = null,
        INamedTypeSymbol? mapperSymbol = null)
    {
        var activePairs = new HashSet<(ITypeSymbol Source, ITypeSymbol Target)>(TypePairComparer.Instance);
        return GetConversionStrategyCore(
            sourceType,
            targetType,
            allMethods,
            diagnostics,
            location,
            memberName,
            isStrict,
            enumStrategy,
            enumIgnoreCase,
            explicitEnumValues,
            activePairs,
            compilation,
            mapperSymbol);
    }

    private static Models.ConversionStrategy GetConversionStrategyCore(
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        List<IMethodSymbol> allMethods,
        List<Models.DiagnosticInfo> diagnostics,
        Location location,
        string memberName,
        bool isStrict,
        int enumStrategy,
        bool enumIgnoreCase,
        Dictionary<string, string>? explicitEnumValues,
        HashSet<(ITypeSymbol Source, ITypeSymbol Target)> activePairs,
        Compilation? compilation = null,
        INamedTypeSymbol? mapperSymbol = null)
    {
        var unwrappedSource = UnwrapNullable(sourceType);
        var unwrappedTarget = UnwrapNullable(targetType);

        if (!activePairs.Add((unwrappedSource, unwrappedTarget)))
        {
            return new Models.ConversionStrategy.Unsupported();
        }

        try
        {
            bool isSameUnwrappedType = SymbolEqualityComparer.Default.Equals(unwrappedSource, unwrappedTarget);
            bool isSourceNullable = IsNullableType(sourceType);
            bool isTargetNullable = IsNullableType(targetType);

            // Exact same immutable collection type (including element/value nullability) can be assigned directly without copying.
            if (SymbolEqualityComparer.IncludeNullability.Equals(unwrappedSource, unwrappedTarget)
                && IsImmutableCollection(unwrappedSource))
            {
                return new Models.ConversionStrategy.DirectAssignment();
            }

            // Mutable / interface containers BEFORE DirectAssignment
            // Ensures List<T>->List<T>, T[]->T[], HashSet<T>->HashSet<T>, and Dictionary<K,V>->Dictionary<K,V>
            // clone their containers rather than aliasing mutable references.

            // Array → Array
            if (unwrappedTarget is IArrayTypeSymbol targetArray && unwrappedSource is IArrayTypeSymbol sourceArray)
            {
                CheckCollectionElementNullability(sourceArray.ElementType, targetArray.ElementType, diagnostics, location, memberName);
                var elementStrategy = GetConversionStrategyCore(
                    sourceArray.ElementType, targetArray.ElementType, allMethods, diagnostics,
                    location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs, compilation, mapperSymbol);
                if (elementStrategy is Models.ConversionStrategy.Unsupported) return elementStrategy;
                return new Models.ConversionStrategy.EnumerableMapping(
                    elementStrategy,
                    sourceArray.ElementType.ToDisplayString(TypeArgumentFormat),
                    targetArray.ElementType.ToDisplayString(TypeArgumentFormat),
                    true, false, false, true, false,
                    IsSourceNullable: isSourceNullable, IsTargetNullable: isTargetNullable);
            }

            // Dictionary types (Dictionary, IDictionary, IReadOnlyDictionary, ImmutableDictionary, IImmutableDictionary, FrozenDictionary)
            if (unwrappedTarget is INamedTypeSymbol namedTarget && namedTarget.IsGenericType &&
                namedTarget.TypeArguments.Length == 2 &&
                (IsNamedType(namedTarget, "System.Collections.Generic", "Dictionary")
                 || IsNamedType(namedTarget, "System.Collections.Generic", "IDictionary")
                 || IsNamedType(namedTarget, "System.Collections.Generic", "IReadOnlyDictionary")
                 || IsNamedType(namedTarget, "System.Collections.Immutable", "ImmutableDictionary")
                 || IsNamedType(namedTarget, "System.Collections.Immutable", "IImmutableDictionary")
                 || IsNamedType(namedTarget, "System.Collections.Frozen", "FrozenDictionary")))
            {
                bool isImmutableDict = IsNamedType(namedTarget, "System.Collections.Immutable", "ImmutableDictionary")
                    || IsNamedType(namedTarget, "System.Collections.Immutable", "IImmutableDictionary");
                bool isFrozenDict = IsNamedType(namedTarget, "System.Collections.Frozen", "FrozenDictionary");

                if (unwrappedSource is INamedTypeSymbol namedSource && namedSource.IsGenericType &&
                    namedSource.TypeArguments.Length == 2 &&
                    (IsNamedType(namedSource, "System.Collections.Generic", "Dictionary")
                     || IsNamedType(namedSource, "System.Collections.Generic", "IDictionary")
                     || IsNamedType(namedSource, "System.Collections.Generic", "IReadOnlyDictionary")
                     || IsNamedType(namedSource, "System.Collections.Immutable", "ImmutableDictionary")
                     || IsNamedType(namedSource, "System.Collections.Immutable", "IImmutableDictionary")
                     || IsNamedType(namedSource, "System.Collections.Frozen", "FrozenDictionary")
                     || IsNamedType(namedSource, "System.Collections.ObjectModel", "ReadOnlyDictionary")))
                {
                    var srcKey = namedSource.TypeArguments[0];
                    var dstKey = namedTarget.TypeArguments[0];
                    var srcVal = namedSource.TypeArguments[1];
                    var dstVal = namedTarget.TypeArguments[1];

                    CheckCollectionElementNullability(srcKey, dstKey, diagnostics, location, memberName);
                    CheckCollectionElementNullability(srcVal, dstVal, diagnostics, location, memberName);

                    var keyStrategy = GetConversionStrategyCore(
                        srcKey, dstKey, allMethods, diagnostics,
                        location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs, compilation, mapperSymbol);
                    if (keyStrategy is Models.ConversionStrategy.Unsupported) return keyStrategy;
                    var valueStrategy = GetConversionStrategyCore(
                        srcVal, dstVal, allMethods, diagnostics,
                        location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs, compilation, mapperSymbol);
                    if (valueStrategy is Models.ConversionStrategy.Unsupported) return valueStrategy;

                    bool preserveComparer = HasComparerProperty(namedSource, srcKey, dstKey);
                    return new Models.ConversionStrategy.DictionaryMapping(
                        keyStrategy,
                        valueStrategy,
                        srcKey.ToDisplayString(TypeArgumentFormat),
                        dstKey.ToDisplayString(TypeArgumentFormat),
                        srcVal.ToDisplayString(TypeArgumentFormat),
                        dstVal.ToDisplayString(TypeArgumentFormat),
                        SourceHasCount: true,
                        IsSourceNullable: isSourceNullable,
                        IsTargetNullable: isTargetNullable,
                        IsImmutableDictionary: isImmutableDict,
                        IsFrozenDictionary: isFrozenDict,
                        SourceIsValueType: unwrappedSource.IsValueType,
                        PreserveComparer: preserveComparer);
                }
            }

            // Single-type-argument collection targets (HashSet, ImmutableHashSet, IImmutableSet, FrozenSet, List, IEnumerable, IList, IReadOnlyList, IReadOnlyCollection, ICollection, ImmutableArray, ImmutableList, IImmutableList, ReadOnlyCollection)
            if (unwrappedTarget is INamedTypeSymbol namedTargetEnum && namedTargetEnum.IsGenericType &&
                namedTargetEnum.TypeArguments.Length == 1 &&
                (IsNamedType(namedTargetEnum, "System.Collections.Generic", "List")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "IEnumerable")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "IList")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "IReadOnlyList")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "IReadOnlyCollection")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "ICollection")
                 || IsNamedType(namedTargetEnum, "System.Collections.Generic", "HashSet")
                 || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableArray")
                 || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableList")
                 || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "IImmutableList")
                 || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableHashSet")
                 || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "IImmutableSet")
                 || IsNamedType(namedTargetEnum, "System.Collections.Frozen", "FrozenSet")
                 || IsNamedType(namedTargetEnum, "System.Collections.ObjectModel", "ReadOnlyCollection")))
            {
                bool isHashSet = IsNamedType(namedTargetEnum, "System.Collections.Generic", "HashSet");
                bool isImmutableArray = IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableArray");
                bool isImmutableList = IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableList")
                    || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "IImmutableList");
                bool isImmutableHashSet = IsNamedType(namedTargetEnum, "System.Collections.Immutable", "ImmutableHashSet")
                    || IsNamedType(namedTargetEnum, "System.Collections.Immutable", "IImmutableSet");
                bool isFrozenSet = IsNamedType(namedTargetEnum, "System.Collections.Frozen", "FrozenSet");
                bool isReadOnlyCollection = IsNamedType(namedTargetEnum, "System.Collections.ObjectModel", "ReadOnlyCollection");
                bool isList = !isHashSet && !isImmutableArray && !isImmutableList && !isImmutableHashSet && !isFrozenSet && !isReadOnlyCollection;

                var dstElem = namedTargetEnum.TypeArguments[0];

                if (unwrappedSource is INamedTypeSymbol namedSource && namedSource.IsGenericType && namedSource.TypeArguments.Length == 1)
                {
                    var srcElem = namedSource.TypeArguments[0];
                    CheckCollectionElementNullability(srcElem, dstElem, diagnostics, location, memberName);

                    var elementStrategy = GetConversionStrategyCore(
                        srcElem, dstElem, allMethods, diagnostics,
                        location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs, compilation, mapperSymbol);
                    if (elementStrategy is Models.ConversionStrategy.Unsupported) return elementStrategy;

                    // Check ImmutableArray BEFORE IReadOnlyCollection/IEnumerable so ImmutableArray<T> uses .Length & !.IsDefault
                    bool sourceIsImmutableArray = IsNamedType(namedSource, "System.Collections.Immutable", "ImmutableArray");
                    bool sourceIsSpan = IsNamedType(namedSource, "System", "Span") || IsNamedType(namedSource, "System", "ReadOnlySpan");
                    bool sourceHasCount = !sourceIsImmutableArray && (
                        sourceIsSpan ||
                        IsCollectionInterface(namedSource) ||
                        namedSource.AllInterfaces.Any(IsCollectionInterface));
                    bool preserveComparer = (isHashSet || isImmutableHashSet || isFrozenSet) && HasComparerProperty(namedSource, srcElem, dstElem);

                    return new Models.ConversionStrategy.EnumerableMapping(
                        elementStrategy,
                        srcElem.ToDisplayString(TypeArgumentFormat),
                        dstElem.ToDisplayString(TypeArgumentFormat),
                        false, isList, isImmutableArray, sourceIsSpan, sourceHasCount,
                        IsHashSet: isHashSet,
                        IsImmutableList: isImmutableList,
                        IsFrozenSet: isFrozenSet,
                        SourceIsValueType: unwrappedSource.IsValueType,
                        SourceIsImmutableArray: sourceIsImmutableArray,
                        IsSourceNullable: isSourceNullable,
                        IsTargetNullable: isTargetNullable,
                        IsImmutableHashSet: isImmutableHashSet,
                        IsReadOnlyCollection: isReadOnlyCollection,
                        PreserveComparer: preserveComparer);
                }
                else if (unwrappedSource is IArrayTypeSymbol sourceArrayInfo)
                {
                    var srcElem = sourceArrayInfo.ElementType;
                    CheckCollectionElementNullability(srcElem, dstElem, diagnostics, location, memberName);

                    var elementStrategy = GetConversionStrategyCore(
                        srcElem, dstElem, allMethods, diagnostics,
                        location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs, compilation, mapperSymbol);
                    if (elementStrategy is Models.ConversionStrategy.Unsupported) return elementStrategy;

                    return new Models.ConversionStrategy.EnumerableMapping(
                        elementStrategy,
                        srcElem.ToDisplayString(TypeArgumentFormat),
                        dstElem.ToDisplayString(TypeArgumentFormat),
                        false, isList, isImmutableArray, true, false,
                        IsHashSet: isHashSet,
                        IsImmutableList: isImmutableList,
                        IsFrozenSet: isFrozenSet,
                        SourceIsValueType: false,
                        SourceIsImmutableArray: false,
                        IsSourceNullable: isSourceNullable,
                        IsTargetNullable: isTargetNullable,
                        IsImmutableHashSet: isImmutableHashSet,
                        IsReadOnlyCollection: isReadOnlyCollection);
                }
            }

            // Same type or Direct Assignment (scalars, string, immutable types, value/reference primitives)
            if (isSameUnwrappedType)
            {
                return new Models.ConversionStrategy.DirectAssignment();
            }

            // Widening / Narrowing Numerics & Built-ins
            var builtinConv = GetBuiltinConversionStrategy(unwrappedSource, unwrappedTarget, diagnostics, location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues);
            if (builtinConv != null)
            {
                if (builtinConv is Models.ConversionStrategy.BuiltinConversion bc && (isSourceNullable || isTargetNullable))
                {
                    return bc with
                    {
                        IsSourceNullable = isSourceNullable,
                        IsTargetNullable = isTargetNullable,
                        TargetNullableType = isTargetNullable
                            ? (unwrappedTarget.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "?")
                            : null,
                        TargetIsValueType = unwrappedTarget.IsValueType
                    };
                }
                return builtinConv;
            }

            // Explicit/Implicit Cast Operators on Types
            var castMethod = unwrappedTarget.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
                m.MethodKind == MethodKind.Conversion &&
                m.Parameters.Length == 1 &&
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, unwrappedSource) &&
                SymbolEqualityComparer.Default.Equals(m.ReturnType, unwrappedTarget));

            if (castMethod == null)
            {
                castMethod = unwrappedSource.GetMembers().OfType<IMethodSymbol>().FirstOrDefault(m =>
                    m.MethodKind == MethodKind.Conversion &&
                    m.Parameters.Length == 1 &&
                    SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, unwrappedSource) &&
                    SymbolEqualityComparer.Default.Equals(m.ReturnType, unwrappedTarget));
            }

            if (castMethod != null)
            {
                string unwrappedTargetFqn = unwrappedTarget.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                return new Models.ConversionStrategy.ValueObjectMapping(
                    2,
                    new Models.ConversionStrategy.DirectAssignment(),
                    unwrappedSource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    unwrappedTargetFqn,
                    isSourceNullable,
                    isTargetNullable,
                    SourceIsValueType: unwrappedSource.IsValueType,
                    TargetIsValueType: unwrappedTarget.IsValueType,
                    TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
            }

            // Explicit [ValueObject] / IDomainPrimitive / IStrongId / IEntityId wrap (target)
            bool voMissingFactoryOrCtor = false;
            if (unwrappedTarget is INamedTypeSymbol ntt && IsExplicitValueObjectOrStrongId(ntt))
            {
                var valueProp = GetSingleValueProperty(ntt);
                if (valueProp != null)
                {
                    bool isDirectSelfReference =
                        SymbolEqualityComparer.Default.Equals(valueProp.Type, unwrappedTarget) ||
                        SymbolEqualityComparer.Default.Equals(UnwrapNullable(valueProp.Type), unwrappedTarget);

                    if (!isDirectSelfReference)
                    {
                        string unwrappedTargetFqn = unwrappedTarget.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                        if (SymbolEqualityComparer.Default.Equals(valueProp.Type, unwrappedSource))
                        {
                            if (FindAccessibleConstructor(ntt, unwrappedSource, compilation, mapperSymbol) != null)
                            {
                                return new Models.ConversionStrategy.ValueObjectMapping(
                                    0,
                                    new Models.ConversionStrategy.DirectAssignment(),
                                    unwrappedSource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                    unwrappedTargetFqn,
                                    isSourceNullable,
                                    isTargetNullable,
                                    SourceIsValueType: unwrappedSource.IsValueType,
                                    ValuePropertyName: valueProp.Name,
                                    TargetIsValueType: unwrappedTarget.IsValueType,
                                    TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                            }

                            if (FindAccessibleCreateFactory(ntt, unwrappedSource, compilation, mapperSymbol) != null)
                            {
                                return new Models.ConversionStrategy.ValueObjectMapping(
                                    3,
                                    new Models.ConversionStrategy.DirectAssignment(),
                                    unwrappedSource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                    unwrappedTargetFqn,
                                    isSourceNullable,
                                    isTargetNullable,
                                    SourceIsValueType: unwrappedSource.IsValueType,
                                    ValuePropertyName: "Create",
                                    TargetIsValueType: unwrappedTarget.IsValueType,
                                    TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                            }

                            voMissingFactoryOrCtor = true;
                        }
                        else
                        {
                            var speculativeDiagnostics = new List<Models.DiagnosticInfo>();
                            var innerStrategy = GetConversionStrategyCore(
                                unwrappedSource, valueProp.Type, allMethods, speculativeDiagnostics,
                                location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs,
                                compilation, mapperSymbol);
                            if (innerStrategy != null && innerStrategy is not Models.ConversionStrategy.Unsupported)
                            {
                                if (FindAccessibleConstructor(ntt, valueProp.Type, compilation, mapperSymbol) != null)
                                {
                                    diagnostics.AddRange(speculativeDiagnostics);
                                    return new Models.ConversionStrategy.ValueObjectMapping(
                                        0,
                                        innerStrategy,
                                        unwrappedSource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                        unwrappedTargetFqn,
                                        isSourceNullable,
                                        isTargetNullable,
                                        SourceIsValueType: unwrappedSource.IsValueType,
                                        ValuePropertyName: valueProp.Name,
                                        TargetIsValueType: unwrappedTarget.IsValueType,
                                        TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                                }

                                if (FindAccessibleCreateFactory(ntt, valueProp.Type, compilation, mapperSymbol) != null)
                                {
                                    diagnostics.AddRange(speculativeDiagnostics);
                                    return new Models.ConversionStrategy.ValueObjectMapping(
                                        3,
                                        innerStrategy,
                                        unwrappedSource.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                        unwrappedTargetFqn,
                                        isSourceNullable,
                                        isTargetNullable,
                                        SourceIsValueType: unwrappedSource.IsValueType,
                                        ValuePropertyName: "Create",
                                        TargetIsValueType: unwrappedTarget.IsValueType,
                                        TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                                }

                                voMissingFactoryOrCtor = true;
                            }
                        }
                    }
                }
            }

            // Explicit [ValueObject] / IDomainPrimitive / IStrongId / IEntityId unwrap (source)
            if (unwrappedSource is INamedTypeSymbol nst && IsExplicitValueObjectOrStrongId(nst))
            {
                var valueProp = GetSingleValueProperty(nst);
                if (valueProp != null)
                {
                    bool isDirectSelfReference =
                        SymbolEqualityComparer.Default.Equals(valueProp.Type, unwrappedSource) ||
                        SymbolEqualityComparer.Default.Equals(UnwrapNullable(valueProp.Type), unwrappedSource);

                    if (!isDirectSelfReference)
                    {
                        string unwrappedTargetFqn = unwrappedTarget.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                        if (SymbolEqualityComparer.Default.Equals(valueProp.Type, unwrappedTarget)
                            && !IsNullableType(valueProp.Type))
                        {
                            return new Models.ConversionStrategy.ValueObjectMapping(
                                1,
                                new Models.ConversionStrategy.DirectAssignment(),
                                valueProp.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                unwrappedTargetFqn,
                                isSourceNullable,
                                isTargetNullable,
                                SourceIsValueType: unwrappedSource.IsValueType,
                                ValuePropertyName: valueProp.Name,
                                TargetIsValueType: unwrappedTarget.IsValueType,
                                TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                        }

                        var speculativeDiagnostics = new List<Models.DiagnosticInfo>();
                        var innerTargetType = isTargetNullable ? targetType : unwrappedTarget;
                        var innerStrategy = GetConversionStrategyCore(
                            valueProp.Type, innerTargetType, allMethods, speculativeDiagnostics,
                            location, memberName, isStrict, enumStrategy, enumIgnoreCase, explicitEnumValues, activePairs,
                            compilation, mapperSymbol);
                        if (innerStrategy != null && innerStrategy is not Models.ConversionStrategy.Unsupported)
                        {
                            diagnostics.AddRange(speculativeDiagnostics);
                            return new Models.ConversionStrategy.ValueObjectMapping(
                                1,
                                innerStrategy,
                                valueProp.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                                unwrappedTargetFqn,
                                isSourceNullable,
                                isTargetNullable,
                                SourceIsValueType: unwrappedSource.IsValueType,
                                ValuePropertyName: valueProp.Name,
                                TargetIsValueType: unwrappedTarget.IsValueType,
                                TargetNullableType: isTargetNullable ? (unwrappedTargetFqn + "?") : null);
                        }
                    }
                }
            }

            // Cross-mapper method invocation
            var mappingMethod = allMethods.FirstOrDefault(m =>
                SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, sourceType) &&
                SymbolEqualityComparer.Default.Equals(m.ReturnType, targetType))
                ?? allMethods.FirstOrDefault(m =>
                (SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, sourceType) || SymbolEqualityComparer.Default.Equals(UnwrapNullable(m.Parameters[0].Type), unwrappedSource)) &&
                (SymbolEqualityComparer.Default.Equals(m.ReturnType, targetType) || SymbolEqualityComparer.Default.Equals(UnwrapNullable(m.ReturnType), unwrappedTarget)));

            if (mappingMethod != null)
            {
                string methodKey = $"{mappingMethod.Name}({mappingMethod.Parameters[0].Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})";
                return new Models.ConversionStrategy.MapMethodInvocation(
                    mappingMethod.Name,
                    isSourceNullable,
                    isTargetNullable,
                    methodKey,
                    SourceIsValueType: unwrappedSource.IsValueType,
                    TargetIsValueType: unwrappedTarget.IsValueType,
                    TargetNullableType: isTargetNullable ? (unwrappedTarget.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "?") : null);
            }

            if (voMissingFactoryOrCtor)
            {
                var lineSpan = location.GetLineSpan();
                var descriptor = DiagnosticDescriptors.MissingFactoryOrConstructor;
                diagnostics.Add(new Models.DiagnosticInfo(
                    descriptor.Id,
                    descriptor.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    descriptor.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    descriptor.Category,
                    (int)descriptor.DefaultSeverity,
                    descriptor.IsEnabledByDefault,
                    location.SourceTree?.FilePath ?? "",
                    lineSpan.StartLinePosition.Line,
                    lineSpan.StartLinePosition.Character,
                    new[] { unwrappedTarget.ToDisplayString() }.AsEquatableArray(),
                    location.SourceSpan.Start,
                    location.SourceSpan.Length));
            }

            return new Models.ConversionStrategy.Unsupported();
        }
        finally
        {
            activePairs.Remove((unwrappedSource, unwrappedTarget));
        }
    }

    private static Models.ConversionStrategy? GetBuiltinConversionStrategy(
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        List<Models.DiagnosticInfo> diagnostics,
        Location location,
        string memberName,
        bool isStrict,
        int enumStrategy,
        bool enumIgnoreCase,
        Dictionary<string, string>? explicitEnumValues)
    {
        var srcSpec = sourceType.SpecialType;
        var dstSpec = targetType.SpecialType;

        // 1. Complete Numeric Matrix (sbyte, byte, short, ushort, int, uint, long, ulong, nint, nuint, Int128, UInt128, Half, float, double, decimal)
        var srcNum = GetNumericKind(sourceType);
        var dstNum = GetNumericKind(targetType);
        if (srcNum != NumericKind.None && dstNum != NumericKind.None && srcNum != dstNum)
        {
            if (IsImplicitWideningNumeric(srcNum, dstNum))
                return new Models.ConversionStrategy.DirectAssignment();

            string targetFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            if (IsExplicitWideningNumeric(srcNum, dstNum))
                return new Models.ConversionStrategy.BuiltinConversion($"({targetFqn})({{0}})");

            var lineSpan = location.GetLineSpan();
            bool isDecimalToFloat = srcNum == NumericKind.Decimal && IsBinaryFloatingPoint(dstNum);

            if (isDecimalToFloat)
            {
                diagnostics.Add(new Models.DiagnosticInfo(
                    DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.Id,
                    DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.Category,
                    (int)DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.DefaultSeverity,
                    DiagnosticDescriptors.DecimalToFloatingPointPrecisionLoss.IsEnabledByDefault,
                    location.SourceTree?.FilePath ?? "",
                    lineSpan.StartLinePosition.Line,
                    lineSpan.StartLinePosition.Character,
                    new[] { targetType.ToDisplayString(), memberName }.AsEquatableArray(),
                    location.SourceSpan.Start,
                    location.SourceSpan.Length));
                return new Models.ConversionStrategy.BuiltinConversion($"({targetFqn})({{0}})");
            }

            diagnostics.Add(new Models.DiagnosticInfo(
                DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.Id,
                DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.Category,
                (int)DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.DefaultSeverity,
                DiagnosticDescriptors.NarrowingConversionPotentialDataLoss.IsEnabledByDefault,
                location.SourceTree?.FilePath ?? "",
                lineSpan.StartLinePosition.Line,
                lineSpan.StartLinePosition.Character,
                new[] { sourceType.ToDisplayString(), targetType.ToDisplayString(), memberName }.AsEquatableArray(),
                location.SourceSpan.Start,
                location.SourceSpan.Length));

            return IsBinaryFloatingPoint(dstNum)
                ? new Models.ConversionStrategy.BuiltinConversion($"({targetFqn})({{0}})")
                : new Models.ConversionStrategy.BuiltinConversion($"checked(({targetFqn})({{0}}))");
        }

        // 3. Enum → Enum mapping (ByName, ByValue, IgnoreCase, MapEnumValue, [Flags]) (ADR-016 / T010 / Gate 1 / ELM-AUDIT-CONV-004)
        if (sourceType.TypeKind == TypeKind.Enum && targetType.TypeKind == TypeKind.Enum)
        {
            string targetEnumFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string sourceEnumFqn = sourceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var srcFields = sourceType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToList();
            var dstFields = targetType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToList();
            bool hasSourceFlags = HasFlagsAttribute(sourceType);
            bool hasTargetFlags = HasFlagsAttribute(targetType);
            var srcUnderlying = (sourceType as INamedTypeSymbol)?.EnumUnderlyingType?.SpecialType ?? SpecialType.System_Int32;
            var dstUnderlying = (targetType as INamedTypeSymbol)?.EnumUnderlyingType?.SpecialType ?? SpecialType.System_Int32;

            // Strategy 1: ByValue
            if (enumStrategy == 1)
            {
                var dstValues = new HashSet<object?>(dstFields.Select(f => f.ConstantValue));
                ulong definedMask = 0UL;
                if (hasTargetFlags)
                {
                    foreach (var df in dstFields)
                    {
                        definedMask |= ToUInt64Mask(df.ConstantValue, dstUnderlying);
                    }
                }

                if (isStrict)
                {
                    var unmappedValues = srcFields
                        .Where(sf =>
                        {
                            if (dstValues.Contains(sf.ConstantValue)) return false;
                            if (hasSourceFlags && hasTargetFlags)
                            {
                                ulong sfMask = ToUInt64Mask(sf.ConstantValue, srcUnderlying);
                                return (sfMask & ~definedMask) != 0UL;
                            }
                            return true;
                        })
                        .Select(sf => sf.Name)
                        .ToList();

                    if (unmappedValues.Count > 0)
                    {
                        var lineSpan = location.GetLineSpan();
                        foreach (var missing in unmappedValues)
                        {
                            diagnostics.Add(new Models.DiagnosticInfo(
                                DiagnosticDescriptors.EnumMappingMissingDestinationMember.Id,
                                DiagnosticDescriptors.EnumMappingMissingDestinationMember.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                DiagnosticDescriptors.EnumMappingMissingDestinationMember.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                                DiagnosticDescriptors.EnumMappingMissingDestinationMember.Category,
                                (int)DiagnosticSeverity.Error,
                                DiagnosticDescriptors.EnumMappingMissingDestinationMember.IsEnabledByDefault,
                                location.SourceTree != null ? location.SourceTree.FilePath : "",
                                lineSpan.StartLinePosition.Line,
                                lineSpan.StartLinePosition.Character,
                                new[] { missing, sourceType.ToDisplayString(), targetType.ToDisplayString() }.AsEquatableArray(),
                                location.SourceSpan.Start,
                                location.SourceSpan.Length));
                        }
                        return new Models.ConversionStrategy.Unsupported();
                    }
                }

                if (hasTargetFlags)
                {
                    string dstUnderlyingKw = GetEnumUnderlyingKeyword(dstUnderlying);
                    string maskLiteral = FormatMaskLiteral(definedMask, dstUnderlying);
                    return new Models.ConversionStrategy.BuiltinConversion(
                        $"(({{0}}) switch {{ var _ev{{1}} => (checked(({dstUnderlyingKw})_ev{{1}}) & ~{maskLiteral}) == 0 ? ({targetEnumFqn})_ev{{1}} : throw new global::System.InvalidOperationException($\"Undefined value '{{_ev{{1}}}}' for enum '{targetEnumFqn}'.\") }})");
                }

                return new Models.ConversionStrategy.BuiltinConversion(
                    $"global::System.Enum.IsDefined<{targetEnumFqn}>(({targetEnumFqn})({{0}})) ? ({targetEnumFqn})({{0}}) : throw new global::System.InvalidOperationException(\"Undefined value '\" + ({{0}}) + \"' for enum '{targetEnumFqn}'.\")");
            }

            // Strategy 0: ByName
            var comp = enumIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var mappedPairs = new List<(IFieldSymbol SourceField, IFieldSymbol TargetField)>();
            var unmapped = new List<string>();

            foreach (var sf in srcFields)
            {
                IFieldSymbol? matchedDf = null;
                if (explicitEnumValues != null && explicitEnumValues.TryGetValue(sf.Name, out var explicitTargetName))
                {
                    matchedDf = dstFields.FirstOrDefault(df => string.Equals(df.Name, explicitTargetName, StringComparison.OrdinalIgnoreCase));
                }
                if (matchedDf == null)
                {
                    matchedDf = dstFields.FirstOrDefault(df => string.Equals(df.Name, sf.Name, comp));
                }

                if (matchedDf != null)
                {
                    mappedPairs.Add((sf, matchedDf));
                }
                else
                {
                    unmapped.Add(sf.Name);
                }
            }

            if (unmapped.Count > 0)
            {
                var lineSpan = location.GetLineSpan();
                foreach (var missing in unmapped)
                {
                    diagnostics.Add(new Models.DiagnosticInfo(
                        DiagnosticDescriptors.EnumMappingMissingDestinationMember.Id,
                        DiagnosticDescriptors.EnumMappingMissingDestinationMember.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        DiagnosticDescriptors.EnumMappingMissingDestinationMember.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        DiagnosticDescriptors.EnumMappingMissingDestinationMember.Category,
                        isStrict ? (int)DiagnosticSeverity.Error : (int)DiagnosticSeverity.Warning,
                        DiagnosticDescriptors.EnumMappingMissingDestinationMember.IsEnabledByDefault,
                        location.SourceTree?.FilePath ?? "",
                        lineSpan.StartLinePosition.Line,
                        lineSpan.StartLinePosition.Character,
                        new[] { missing, sourceType.ToDisplayString(), targetType.ToDisplayString() }.AsEquatableArray(),
                        location.SourceSpan.Start,
                        location.SourceSpan.Length));
                }

                if (isStrict)
                {
                    return new Models.ConversionStrategy.Unsupported();
                }
            }

            // Gate 1: Check if all matching enum members have identical names AND identical underlying constant values
            bool allMatchedValuesMatch = mappedPairs.All(p => p.SourceField.Name == p.TargetField.Name && object.Equals(p.SourceField.ConstantValue, p.TargetField.ConstantValue));
            if (allMatchedValuesMatch && unmapped.Count == 0 && (explicitEnumValues == null || explicitEnumValues.Count == 0))
            {
                // All matched underlying numeric values are compatible: emit zero-cost numeric cast
                return new Models.ConversionStrategy.BuiltinConversion($"({targetEnumFqn})({{0}})");
            }

            // Both enums carry [Flags]: emit zero-allocation bitwise flag decomposition
            if (hasSourceFlags && hasTargetFlags)
            {
                string srcUnderlyingKw = GetEnumUnderlyingKeyword(srcUnderlying);
                string dstUnderlyingKw = GetEnumUnderlyingKeyword(dstUnderlying);

                ulong mappedMask = 0UL;
                var nonZeroPairs = new List<(IFieldSymbol SourceField, IFieldSymbol TargetField)>();
                foreach (var pair in mappedPairs)
                {
                    ulong sfMask = ToUInt64Mask(pair.SourceField.ConstantValue, srcUnderlying);
                    if (sfMask != 0UL)
                    {
                        mappedMask |= sfMask;
                        nonZeroPairs.Add(pair);
                    }
                }

                if (nonZeroPairs.Count == 0)
                {
                    return new Models.ConversionStrategy.BuiltinConversion(
                        $"(({{0}}) switch {{ var _f{{1}} => (({srcUnderlyingKw})_f{{1}} != 0 ? throw new global::System.ArgumentOutOfRangeException(null, _f{{1}}, null) : default({targetEnumFqn})) }})");
                }

                string srcMaskLiteral = FormatMaskLiteral(mappedMask, srcUnderlying);
                var flagExprs = new System.Text.StringBuilder();
                for (int i = 0; i < nonZeroPairs.Count; i++)
                {
                    if (i > 0) flagExprs.Append(" | ");
                    var pair = nonZeroPairs[i];
                    string sfFqn = $"{sourceEnumFqn}.{pair.SourceField.Name}";
                    string dfFqn = $"{targetEnumFqn}.{pair.TargetField.Name}";
                    flagExprs.Append($"((_f{{1}} & {sfFqn}) == {sfFqn} ? ({dstUnderlyingKw}){dfFqn} : ({dstUnderlyingKw})0)");
                }

                return new Models.ConversionStrategy.BuiltinConversion(
                    $"(({{0}}) switch {{ var _f{{1}} => (({srcUnderlyingKw})_f{{1}} & ~{srcMaskLiteral}) != 0 ? throw new global::System.ArgumentOutOfRangeException(null, _f{{1}}, null) : ({targetEnumFqn})({flagExprs}) }})");
            }

            // Underlying numeric values or member names differ: emit an explicit member switch expression
            var switchBuilder = new System.Text.StringBuilder();
            switchBuilder.Append("({0}) switch { ");
            var seenValues = new HashSet<object?>();
            foreach (var pair in mappedPairs)
            {
                if (seenValues.Add(pair.SourceField.ConstantValue))
                {
                    switchBuilder.Append($"{sourceEnumFqn}.{pair.SourceField.Name} => {targetEnumFqn}.{pair.TargetField.Name}, ");
                }
            }
            switchBuilder.Append("var _unmatched{1} => throw new global::System.ArgumentOutOfRangeException(null, _unmatched{1}, null) }");
            return new Models.ConversionStrategy.BuiltinConversion(switchBuilder.ToString());
        }

        // 4. Integral ↔ Enum (T011)
        if (IsIntegralType(srcSpec) && targetType.TypeKind == TypeKind.Enum)
        {
            string targetEnumFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return new Models.ConversionStrategy.BuiltinConversion($"({targetEnumFqn})({{0}})");
        }
        if (sourceType.TypeKind == TypeKind.Enum && IsIntegralType(dstSpec))
        {
            string targetIntegralFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return new Models.ConversionStrategy.BuiltinConversion($"({targetIntegralFqn})({{0}})");
        }

        if (sourceType.TypeKind == TypeKind.Enum && dstSpec is SpecialType.System_Decimal or SpecialType.System_Double or SpecialType.System_Single)
        {
            string targetNumFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return new Models.ConversionStrategy.BuiltinConversion($"({targetNumFqn})({{0}})");
        }

        // 5. enum → string
        if (sourceType.TypeKind == TypeKind.Enum && dstSpec == SpecialType.System_String)
        {
            if (HasFlagsAttribute(sourceType))
            {
                return new Models.ConversionStrategy.BuiltinConversion("{0}.ToString()");
            }

            var enumFields = sourceType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToList();
            if (enumFields.Count == 0)
            {
                return new Models.ConversionStrategy.BuiltinConversion("{0}.ToString()");
            }

            string sourceEnumFqn = sourceType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var switchBuilder = new System.Text.StringBuilder();
            switchBuilder.Append("({0}) switch { ");
            var seenValues = new HashSet<object?>();
            foreach (var field in enumFields)
            {
                if (seenValues.Add(field.ConstantValue))
                {
                    string memberIdent = CodeEmitter.EscapeIdentifier(field.Name);
                    switchBuilder.Append($"{sourceEnumFqn}.{memberIdent} => nameof({sourceEnumFqn}.{memberIdent}), ");
                }
            }
            switchBuilder.Append("var _e{1} => _e{1}.ToString() }");
            return new Models.ConversionStrategy.BuiltinConversion(switchBuilder.ToString());
        }

        // 6. string → enum — emit ELM016 warning: potential ArgumentException at runtime (ADR-020 / T051)
        if (srcSpec == SpecialType.System_String && targetType.TypeKind == TypeKind.Enum)
        {
            var lineSpan = location.GetLineSpan();
            diagnostics.Add(new Models.DiagnosticInfo(
                DiagnosticDescriptors.StringToEnumRuntimeRisk.Id,
                DiagnosticDescriptors.StringToEnumRuntimeRisk.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DiagnosticDescriptors.StringToEnumRuntimeRisk.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DiagnosticDescriptors.StringToEnumRuntimeRisk.Category,
                (int)DiagnosticDescriptors.StringToEnumRuntimeRisk.DefaultSeverity,
                DiagnosticDescriptors.StringToEnumRuntimeRisk.IsEnabledByDefault,
                location.SourceTree?.FilePath ?? "",
                lineSpan.StartLinePosition.Line,
                lineSpan.StartLinePosition.Character,
                new[] { memberName, targetType.ToDisplayString() }.AsEquatableArray(),
                location.SourceSpan.Start,
                location.SourceSpan.Length));

            string enumFqn = targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            string ignoreCaseArg = enumIgnoreCase ? "true" : "false";
            if (HasFlagsAttribute(targetType))
            {
                var dstFields = targetType.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToList();
                var dstUnderlying = (targetType as INamedTypeSymbol)?.EnumUnderlyingType?.SpecialType ?? SpecialType.System_Int32;
                ulong definedMask = 0UL;
                foreach (var df in dstFields)
                {
                    definedMask |= ToUInt64Mask(df.ConstantValue, dstUnderlying);
                }
                string dstUnderlyingKw = GetEnumUnderlyingKeyword(dstUnderlying);
                string maskLiteral = FormatMaskLiteral(definedMask, dstUnderlying);
                return new Models.ConversionStrategy.BuiltinConversion(
                    $"(global::System.Enum.Parse<{enumFqn}>({{0}}, {ignoreCaseArg}) switch {{ var _ev{{1}} => (({dstUnderlyingKw})_ev{{1}} & ~{maskLiteral}) == 0 ? _ev{{1}} : throw new global::System.ArgumentOutOfRangeException(null, _ev{{1}}, null) }})");
            }

            return new Models.ConversionStrategy.BuiltinConversion(
                $"(global::System.Enum.Parse<{enumFqn}>({{0}}, {ignoreCaseArg}) switch {{ var _ev{{1}} => global::System.Enum.IsDefined<{enumFqn}>(_ev{{1}}) ? _ev{{1}} : throw new global::System.ArgumentOutOfRangeException(null, _ev{{1}}, null) }})");
        }

        // 7. Guid → string / string → Guid
        if (sourceType is INamedTypeSymbol srcNamed && srcNamed.ToDisplayString() == "System.Guid" && dstSpec == SpecialType.System_String)
            return new Models.ConversionStrategy.BuiltinConversion("{0}.ToString()");

        if (srcSpec == SpecialType.System_String && targetType is INamedTypeSymbol dstNamed && dstNamed.ToDisplayString() == "System.Guid")
            return new Models.ConversionStrategy.BuiltinConversion("global::System.Guid.Parse({0})");

        // 8. Temporal Conversions (T012)
        // DateTime ↔ DateOnly
        if (sourceType is INamedTypeSymbol srcDt && srcDt.ToDisplayString() == "System.DateTime"
            && targetType is INamedTypeSymbol dstDo && dstDo.ToDisplayString() == "System.DateOnly")
            return new Models.ConversionStrategy.BuiltinConversion("global::System.DateOnly.FromDateTime({0})");

        if (sourceType is INamedTypeSymbol srcDo && srcDo.ToDisplayString() == "System.DateOnly"
            && targetType is INamedTypeSymbol dstDt2 && dstDt2.ToDisplayString() == "System.DateTime")
            return new Models.ConversionStrategy.BuiltinConversion("({0}).ToDateTime(global::System.TimeOnly.MinValue)");

        // DateTime ↔ DateTimeOffset (evaluate DateTime once; Kind=Unspecified -> TimeSpan.Zero; Local -> ToUniversalTime() to avoid Min/MaxValue tz overflow)
        if (sourceType is INamedTypeSymbol srcDt3 && srcDt3.ToDisplayString() == "System.DateTime"
            && targetType is INamedTypeSymbol dstDto && dstDto.ToDisplayString() == "System.DateTimeOffset")
            return new Models.ConversionStrategy.BuiltinConversion(
                "({0}) switch { var _dt{1} => _dt{1}.Kind == global::System.DateTimeKind.Unspecified ? new global::System.DateTimeOffset(_dt{1}, global::System.TimeSpan.Zero) : _dt{1}.Kind == global::System.DateTimeKind.Utc ? new global::System.DateTimeOffset(_dt{1}) : new global::System.DateTimeOffset(_dt{1}.ToUniversalTime()) }");

        if (sourceType is INamedTypeSymbol srcDto && srcDto.ToDisplayString() == "System.DateTimeOffset"
            && targetType is INamedTypeSymbol dstDt4 && dstDt4.ToDisplayString() == "System.DateTime")
        {
            var lineSpan = location.GetLineSpan();
            var descriptor = DiagnosticDescriptors.TemporalPrecisionLoss;
            diagnostics.Add(new Models.DiagnosticInfo(
                descriptor.Id,
                descriptor.Title.ToString(System.Globalization.CultureInfo.InvariantCulture),
                descriptor.MessageFormat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                descriptor.Category,
                (int)descriptor.DefaultSeverity,
                descriptor.IsEnabledByDefault,
                location.SourceTree?.FilePath ?? "",
                lineSpan.StartLinePosition.Line,
                lineSpan.StartLinePosition.Character,
                new[] { memberName }.AsEquatableArray(),
                location.SourceSpan.Start,
                location.SourceSpan.Length));
            return new Models.ConversionStrategy.BuiltinConversion("({0}).UtcDateTime");
        }

        // DateOnly → DateTimeOffset
        if (sourceType is INamedTypeSymbol srcDo2 && srcDo2.ToDisplayString() == "System.DateOnly"
            && targetType is INamedTypeSymbol dstDto2 && dstDto2.ToDisplayString() == "System.DateTimeOffset")
            return new Models.ConversionStrategy.BuiltinConversion("new global::System.DateTimeOffset(({0}).ToDateTime(global::System.TimeOnly.MinValue, global::System.DateTimeKind.Utc))");

        // DateTimeOffset → DateOnly
        if (sourceType is INamedTypeSymbol srcDto3 && srcDto3.ToDisplayString() == "System.DateTimeOffset"
            && targetType is INamedTypeSymbol dstDo3 && dstDo3.ToDisplayString() == "System.DateOnly")
            return new Models.ConversionStrategy.BuiltinConversion("global::System.DateOnly.FromDateTime(({0}).DateTime)");

        return null;
    }

    private static bool HasFlagsAttribute(ITypeSymbol enumType)
        => enumType.GetAttributes().Any(a =>
            a.AttributeClass?.Name == "FlagsAttribute" &&
            a.AttributeClass.ContainingNamespace?.ToDisplayString() == "System");

    private static string GetEnumUnderlyingKeyword(SpecialType underlyingType)
    {
        return underlyingType switch
        {
            SpecialType.System_SByte => "sbyte",
            SpecialType.System_Byte => "byte",
            SpecialType.System_Int16 => "short",
            SpecialType.System_UInt16 => "ushort",
            SpecialType.System_Int32 => "int",
            SpecialType.System_UInt32 => "uint",
            SpecialType.System_Int64 => "long",
            SpecialType.System_UInt64 => "ulong",
            _ => "int"
        };
    }

    private static ulong ToUInt64Mask(object? constantValue, SpecialType underlyingType)
    {
        if (constantValue == null) return 0UL;
        return underlyingType switch
        {
            SpecialType.System_SByte => unchecked((byte)Convert.ToSByte(constantValue, System.Globalization.CultureInfo.InvariantCulture)),
            SpecialType.System_Byte => Convert.ToByte(constantValue, System.Globalization.CultureInfo.InvariantCulture),
            SpecialType.System_Int16 => unchecked((ushort)Convert.ToInt16(constantValue, System.Globalization.CultureInfo.InvariantCulture)),
            SpecialType.System_UInt16 => Convert.ToUInt16(constantValue, System.Globalization.CultureInfo.InvariantCulture),
            SpecialType.System_Int32 => unchecked((uint)Convert.ToInt32(constantValue, System.Globalization.CultureInfo.InvariantCulture)),
            SpecialType.System_UInt32 => Convert.ToUInt32(constantValue, System.Globalization.CultureInfo.InvariantCulture),
            SpecialType.System_Int64 => unchecked((ulong)Convert.ToInt64(constantValue, System.Globalization.CultureInfo.InvariantCulture)),
            SpecialType.System_UInt64 => Convert.ToUInt64(constantValue, System.Globalization.CultureInfo.InvariantCulture),
            _ => unchecked((ulong)Convert.ToInt64(constantValue, System.Globalization.CultureInfo.InvariantCulture))
        };
    }

    private static string FormatMaskLiteral(ulong mask, SpecialType underlyingType)
    {
        string hex = $"0x{mask.ToString("X", System.Globalization.CultureInfo.InvariantCulture)}UL";
        return underlyingType switch
        {
            SpecialType.System_SByte => $"unchecked((sbyte){hex})",
            SpecialType.System_Byte => $"unchecked((byte){hex})",
            SpecialType.System_Int16 => $"unchecked((short){hex})",
            SpecialType.System_UInt16 => $"unchecked((ushort){hex})",
            SpecialType.System_Int32 => $"unchecked((int){hex})",
            SpecialType.System_UInt32 => $"unchecked((uint){hex})",
            SpecialType.System_Int64 => $"unchecked((long){hex})",
            SpecialType.System_UInt64 => hex,
            _ => $"unchecked((int){hex})"
        };
    }

    private static bool IsIntegralType(SpecialType type)
    {
        return type is SpecialType.System_Byte or SpecialType.System_SByte
                    or SpecialType.System_Int16 or SpecialType.System_UInt16
                    or SpecialType.System_Int32 or SpecialType.System_UInt32
                    or SpecialType.System_Int64 or SpecialType.System_UInt64;
    }

    private static NumericKind GetNumericKind(ITypeSymbol type)
    {
        switch (type.SpecialType)
        {
            case SpecialType.System_SByte: return NumericKind.SByte;
            case SpecialType.System_Byte: return NumericKind.Byte;
            case SpecialType.System_Int16: return NumericKind.Int16;
            case SpecialType.System_UInt16: return NumericKind.UInt16;
            case SpecialType.System_Int32: return NumericKind.Int32;
            case SpecialType.System_UInt32: return NumericKind.UInt32;
            case SpecialType.System_Int64: return NumericKind.Int64;
            case SpecialType.System_UInt64: return NumericKind.UInt64;
            case SpecialType.System_IntPtr when type.IsNativeIntegerType: return NumericKind.IntPtr;
            case SpecialType.System_UIntPtr when type.IsNativeIntegerType: return NumericKind.UIntPtr;
            case SpecialType.System_Single: return NumericKind.Single;
            case SpecialType.System_Double: return NumericKind.Double;
            case SpecialType.System_Decimal: return NumericKind.Decimal;
        }

        if (type is INamedTypeSymbol named &&
            string.Equals(named.ContainingNamespace?.ToDisplayString(), "System", StringComparison.Ordinal))
        {
            return named.Name switch
            {
                "Int128" => NumericKind.Int128,
                "UInt128" => NumericKind.UInt128,
                "Half" => NumericKind.Half,
                _ => NumericKind.None
            };
        }

        return NumericKind.None;
    }

    private static bool IsBinaryFloatingPoint(NumericKind kind)
        => kind is NumericKind.Half or NumericKind.Single or NumericKind.Double;

    private static bool IsImplicitWideningNumeric(NumericKind source, NumericKind target)
    {
        return (source, target) switch
        {
            // sbyte
            (NumericKind.SByte, NumericKind.Int16 or NumericKind.Int32 or NumericKind.Int64 or NumericKind.IntPtr or NumericKind.Int128 or NumericKind.Half or NumericKind.Single or NumericKind.Double or NumericKind.Decimal) => true,
            // byte
            (NumericKind.Byte, NumericKind.Int16 or NumericKind.UInt16 or NumericKind.Int32 or NumericKind.UInt32 or NumericKind.Int64 or NumericKind.UInt64 or NumericKind.IntPtr or NumericKind.UIntPtr or NumericKind.Int128 or NumericKind.UInt128 or NumericKind.Half or NumericKind.Single or NumericKind.Double or NumericKind.Decimal) => true,
            // short
            (NumericKind.Int16, NumericKind.Int32 or NumericKind.Int64 or NumericKind.IntPtr or NumericKind.Int128 or NumericKind.Single or NumericKind.Double or NumericKind.Decimal) => true,
            // ushort
            (NumericKind.UInt16, NumericKind.Int32 or NumericKind.UInt32 or NumericKind.Int64 or NumericKind.UInt64 or NumericKind.IntPtr or NumericKind.UIntPtr or NumericKind.Int128 or NumericKind.UInt128 or NumericKind.Single or NumericKind.Double or NumericKind.Decimal) => true,
            // int
            (NumericKind.Int32, NumericKind.Int64 or NumericKind.IntPtr or NumericKind.Int128 or NumericKind.Double or NumericKind.Decimal) => true,
            // uint
            (NumericKind.UInt32, NumericKind.Int64 or NumericKind.UInt64 or NumericKind.UIntPtr or NumericKind.Int128 or NumericKind.UInt128 or NumericKind.Double or NumericKind.Decimal) => true,
            // long
            (NumericKind.Int64, NumericKind.Int128 or NumericKind.Decimal) => true,
            // ulong
            (NumericKind.UInt64, NumericKind.Int128 or NumericKind.UInt128 or NumericKind.Decimal) => true,
            // nint
            (NumericKind.IntPtr, NumericKind.Int64 or NumericKind.Int128 or NumericKind.Decimal) => true,
            // nuint
            (NumericKind.UIntPtr, NumericKind.UInt64 or NumericKind.Int128 or NumericKind.UInt128 or NumericKind.Decimal) => true,
            // float
            (NumericKind.Single, NumericKind.Double) => true,
            _ => false
        };
    }

    private static bool IsExplicitWideningNumeric(NumericKind source, NumericKind target)
        => (source, target) is (NumericKind.Half, NumericKind.Single or NumericKind.Double);
}
