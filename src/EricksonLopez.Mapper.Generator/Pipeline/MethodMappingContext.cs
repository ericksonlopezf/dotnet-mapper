// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal sealed class MethodMappingContext
{
    public INamedTypeSymbol MapperSymbol { get; }
    public IMethodSymbol MethodSymbol { get; }
    public Compilation Compilation { get; }
    public List<IMethodSymbol> AllMethods { get; }
    public ITypeSymbol SourceType { get; }
    public ITypeSymbol TargetType { get; }
    public ITypeSymbol UnwrappedSource { get; }
    public ITypeSymbol UnwrappedTarget { get; }
    public string ParameterName { get; }
    public string EscapedParamName { get; }
    public List<IPropertySymbol> SourceProperties { get; }
    public Dictionary<string, string> CustomMappings { get; }
    public HashSet<string> IgnoredDestinations { get; }
    public HashSet<string> IgnoredSources { get; }
    public Dictionary<string, string> NullFallbacks { get; }
    public Dictionary<string, string> MapValues { get; }
    public Dictionary<string, string> ExplicitEnumValues { get; }
    public bool IsStrict { get; }
    public int EnumStrategy { get; }
    public bool EnumIgnoreCase { get; }
    public List<Models.DiagnosticInfo> Diagnostics { get; }

    public MethodMappingContext(
        INamedTypeSymbol mapperSymbol,
        IMethodSymbol methodSymbol,
        Compilation compilation,
        List<IMethodSymbol> allMethods,
        ITypeSymbol sourceType,
        ITypeSymbol targetType,
        ITypeSymbol unwrappedSource,
        ITypeSymbol unwrappedTarget,
        string parameterName,
        List<IPropertySymbol> sourceProperties,
        Dictionary<string, string> customMappings,
        HashSet<string> ignoredDestinations,
        HashSet<string> ignoredSources,
        Dictionary<string, string> nullFallbacks,
        Dictionary<string, string> mapValues,
        Dictionary<string, string> explicitEnumValues,
        bool isStrict,
        int enumStrategy,
        bool enumIgnoreCase,
        List<Models.DiagnosticInfo> diagnostics)
    {
        MapperSymbol = mapperSymbol;
        MethodSymbol = methodSymbol;
        Compilation = compilation;
        AllMethods = allMethods;
        SourceType = sourceType;
        TargetType = targetType;
        UnwrappedSource = unwrappedSource;
        UnwrappedTarget = unwrappedTarget;
        ParameterName = parameterName;
        EscapedParamName = CodeEmitter.EscapeIdentifier(parameterName);
        SourceProperties = sourceProperties;
        CustomMappings = customMappings;
        IgnoredDestinations = ignoredDestinations;
        IgnoredSources = ignoredSources;
        NullFallbacks = nullFallbacks;
        MapValues = mapValues;
        ExplicitEnumValues = explicitEnumValues;
        IsStrict = isStrict;
        EnumStrategy = enumStrategy;
        EnumIgnoreCase = enumIgnoreCase;
        Diagnostics = diagnostics;
    }
}
