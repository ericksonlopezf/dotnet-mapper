// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Analyzers;

/// <summary>
/// Provides a code fix for <c>ELM004</c> that adds a type-appropriate <c>[MapNullFallback("MemberName", "fallbackExpression")]</c>
/// attribute to handle nullable-to-non-nullable assignments safely.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MapNullFallbackCodeFixProvider)), Shared]
public class MapNullFallbackCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create("ELM004");

    /// <inheritdoc/>
    public sealed override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public sealed override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root == null) return;

        var semanticModel = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (semanticModel == null) return;

        foreach (var diagnostic in context.Diagnostics)
        {
            if (diagnostic.Id != "ELM004") continue;

            var diagnosticSpan = await CodeFixHelpers.ResolveDiagnosticSpanAsync(
                context.Document, root, diagnostic, context.CancellationToken).ConfigureAwait(false);
            if (diagnosticSpan == null) continue;

            var token = root.FindToken(diagnosticSpan.Value.Start);
            var methodDecl = token.Parent?.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (methodDecl == null) continue;

            var methodSymbol = semanticModel.GetDeclaredSymbol(methodDecl, context.CancellationToken) as IMethodSymbol;
            if (methodSymbol == null) continue;

            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            var propertyName = CodeFixHelpers.ExtractFirstQuotedString(message);
            if (propertyName == null) continue;

            if (HasExistingNullFallback(methodSymbol, propertyName)) continue;

            var targetMemberType = ResolveDestinationMemberType(methodSymbol, propertyName);
            if (targetMemberType == null) continue;

            var fallbackExpression = InferSafeFallbackExpression(
                targetMemberType, methodSymbol.ContainingType, semanticModel.Compilation);
            if (fallbackExpression == null) continue;

            context.RegisterCodeFix(
                CodeAction.Create(
                    title: $"Add [MapNullFallback(\"{propertyName}\", \"{fallbackExpression}\")]",
                    createChangedDocument: c => CodeFixHelpers.AddMethodAttributeAsync(
                        context.Document,
                        methodDecl,
                        "EricksonLopez.Mapper.MapNullFallback",
                        new[] { propertyName, fallbackExpression },
                        c),
                    equivalenceKey: $"MapNullFallback_{propertyName}"),
                diagnostic);
        }
    }

    private static bool HasExistingNullFallback(IMethodSymbol methodSymbol, string memberName)
    {
        foreach (var attr in methodSymbol.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassFullName(attr) == "EricksonLopez.Mapper.MapNullFallbackAttribute" &&
                attr.ConstructorArguments.Length >= 1 &&
                attr.ConstructorArguments[0].Value is string existing &&
                string.Equals(existing, memberName, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static ITypeSymbol? ResolveDestinationMemberType(IMethodSymbol methodSymbol, string memberName)
    {
        var unwrappedTarget = CodeFixHelpers.UnwrapNullable(methodSymbol.ReturnType);

        // 1. Check destination properties
        var prop = CodeFixHelpers.GetAllProperties(unwrappedTarget)
            .FirstOrDefault(p => string.Equals(p.Name, memberName, StringComparison.Ordinal));
        if (prop != null)
        {
            return prop.Type;
        }

        // 2. Check destination constructors and static factory methods (parameter mapping)
        if (unwrappedTarget is INamedTypeSymbol namedTarget)
        {
            foreach (var ctor in namedTarget.InstanceConstructors)
            {
                var param = ctor.Parameters.FirstOrDefault(p => string.Equals(p.Name, memberName, StringComparison.Ordinal));
                if (param != null)
                {
                    return param.Type;
                }
            }

            foreach (var factory in namedTarget.GetMembers().OfType<IMethodSymbol>().Where(m => m.IsStatic))
            {
                var param = factory.Parameters.FirstOrDefault(p => string.Equals(p.Name, memberName, StringComparison.Ordinal));
                if (param != null)
                {
                    return param.Type;
                }
            }
        }

        // 3. Direct conversion method (ELM004 emitted with methodSymbol.Name)
        if (string.Equals(methodSymbol.Name, memberName, StringComparison.Ordinal))
        {
            return methodSymbol.ReturnType;
        }

        return null;
    }

    internal static string? InferSafeFallbackExpression(
        ITypeSymbol targetType,
        INamedTypeSymbol? mapperSymbol,
        Compilation compilation)
    {
        var nonNullType = targetType.WithNullableAnnotation(NullableAnnotation.None);

        switch (nonNullType.SpecialType)
        {
            case SpecialType.System_String:
                return "string.Empty";
            case SpecialType.System_Boolean:
                return "false";
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_IntPtr:
            case SpecialType.System_UIntPtr:
                return "0";
            case SpecialType.System_Int64:
                return "0L";
            case SpecialType.System_UInt64:
                return "0UL";
            case SpecialType.System_Single:
                return "0f";
            case SpecialType.System_Double:
                return "0d";
            case SpecialType.System_Decimal:
                return "0m";
            case SpecialType.System_Char:
                return "(char)0";
        }

        if (nonNullType.TypeKind == TypeKind.Enum)
        {
            var enumFqn = nonNullType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            foreach (var field in nonNullType.GetMembers().OfType<IFieldSymbol>())
            {
                if (field.HasConstantValue && IsZeroConstant(field.ConstantValue))
                {
                    return $"{enumFqn}.{field.Name}";
                }
            }
            return $"default({enumFqn})";
        }

        if (nonNullType is IArrayTypeSymbol { Rank: 1 } arrayType)
        {
            var elemFqn = arrayType.ElementType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            return $"global::System.Array.Empty<{elemFqn}>()";
        }

        if (nonNullType is not INamedTypeSymbol namedType)
        {
            return null;
        }

        string fullMetaName = GetFullMetadataName(namedType);
        switch (fullMetaName)
        {
            case "System.Guid":
                return "global::System.Guid.Empty";
            case "System.DateTime":
                return "global::System.DateTime.MinValue";
            case "System.DateTimeOffset":
                return "global::System.DateTimeOffset.MinValue";
            case "System.TimeSpan":
                return "global::System.TimeSpan.Zero";
            case "System.DateOnly":
                return "global::System.DateOnly.MinValue";
            case "System.TimeOnly":
                return "global::System.TimeOnly.MinValue";
            case "System.Int128":
            case "System.UInt128":
            case "System.Half":
                return "0";
        }

        if (namedType.IsGenericType)
        {
            string origDefName = GetFullMetadataName(namedType.OriginalDefinition);
            if (namedType.TypeArguments.Length == 1)
            {
                string elemFqn = namedType.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                switch (origDefName)
                {
                    case "System.Collections.Generic.IEnumerable`1":
                    case "System.Collections.Generic.IReadOnlyCollection`1":
                    case "System.Collections.Generic.IReadOnlyList`1":
                        return $"global::System.Array.Empty<{elemFqn}>()";
                    case "System.Collections.Generic.ICollection`1":
                    case "System.Collections.Generic.IList`1":
                        return $"new global::System.Collections.Generic.List<{elemFqn}>()";
                    case "System.Collections.Generic.ISet`1":
                    case "System.Collections.Generic.IReadOnlySet`1":
                        return $"new global::System.Collections.Generic.HashSet<{elemFqn}>()";
                    case "System.Collections.Immutable.ImmutableArray`1":
                        return $"global::System.Collections.Immutable.ImmutableArray<{elemFqn}>.Empty";
                    case "System.Collections.Immutable.ImmutableList`1":
                        return $"global::System.Collections.Immutable.ImmutableList<{elemFqn}>.Empty";
                    case "System.Collections.Immutable.ImmutableHashSet`1":
                        return $"global::System.Collections.Immutable.ImmutableHashSet<{elemFqn}>.Empty";
                }
            }
            else if (namedType.TypeArguments.Length == 2)
            {
                string keyFqn = namedType.TypeArguments[0].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                string valFqn = namedType.TypeArguments[1].ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                switch (origDefName)
                {
                    case "System.Collections.Generic.IDictionary`2":
                    case "System.Collections.Generic.IReadOnlyDictionary`2":
                        return $"new global::System.Collections.Generic.Dictionary<{keyFqn}, {valFqn}>()";
                    case "System.Collections.Immutable.ImmutableDictionary`2":
                        return $"global::System.Collections.Immutable.ImmutableDictionary<{keyFqn}, {valFqn}>.Empty";
                }
            }
        }

        if (namedType.IsAbstract || namedType.TypeKind is TypeKind.Interface or TypeKind.Delegate or TypeKind.Error)
        {
            return null;
        }

        bool hasRequired = CodeFixHelpers.HasRequiredMembers(namedType);

        if (namedType.IsValueType)
        {
            if (hasRequired)
            {
                return null;
            }

            return $"default({namedType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})";
        }

        var paramlessCtor = namedType.InstanceConstructors.FirstOrDefault(c =>
            c.Parameters.Length == 0 &&
            (mapperSymbol == null || compilation.IsSymbolAccessibleWithin(c, mapperSymbol)));

        if (paramlessCtor == null)
        {
            return null;
        }

        if (hasRequired && !CodeFixHelpers.HasSetsRequiredMembers(paramlessCtor))
        {
            return null;
        }

        return $"new {namedType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}()";
    }

    private static bool IsZeroConstant(object? constantValue)
    {
        return constantValue switch
        {
            byte v => v == 0,
            sbyte v => v == 0,
            short v => v == 0,
            ushort v => v == 0,
            int v => v == 0,
            uint v => v == 0,
            long v => v == 0,
            ulong v => v == 0,
            _ => false
        };
    }

    private static string GetFullMetadataName(INamedTypeSymbol type)
    {
        var ns = RoslynInvariants.GetContainingNamespace(type);
        string name = type.MetadataName;
        return string.IsNullOrEmpty(ns) ? name : $"{ns}.{name}";
    }
}
