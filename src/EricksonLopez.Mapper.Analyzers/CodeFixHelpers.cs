// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mapper.Analyzers;

internal static class CodeFixHelpers
{
    public static async Task<TextSpan?> ResolveDiagnosticSpanAsync(
        Document document,
        SyntaxNode root,
        Diagnostic diagnostic,
        CancellationToken cancellationToken)
    {
        var diagnosticSpan = diagnostic.Location.SourceSpan;
        if (diagnosticSpan.IsEmpty)
        {
            var lineSpan = diagnostic.Location.GetLineSpan();
            if (lineSpan.IsValid)
            {
                var text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
                var span = lineSpan.Span;
                if (span.Start.Line >= 0 && span.Start.Line < text.Lines.Count &&
                    span.End.Line >= 0 && span.End.Line < text.Lines.Count &&
                    span.Start.Character <= text.Lines[span.Start.Line].SpanIncludingLineBreak.Length &&
                    span.End.Character <= text.Lines[span.End.Line].SpanIncludingLineBreak.Length)
                {
                    diagnosticSpan = text.Lines.GetTextSpan(span);
                }
            }
        }

        if (diagnosticSpan.Start < 0 || diagnosticSpan.Start > root.FullSpan.End)
        {
            return null;
        }

        return diagnosticSpan;
    }

    public static string? ExtractFirstQuotedString(string message)
    {
        var startIndex = message.IndexOf('\'');
        if (startIndex == -1) return null;

        var endIndex = message.IndexOf('\'', startIndex + 1);
        if (endIndex == -1) return null;

        var value = message.Substring(startIndex + 1, endIndex - startIndex - 1);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static ITypeSymbol UnwrapNullable(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol named &&
            named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
            named.TypeArguments.Length == 1)
        {
            return named.TypeArguments[0];
        }

        return type.WithNullableAnnotation(NullableAnnotation.None);
    }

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
            if (RoslynInvariants.GetAttributeClassFullName(attr) == "EricksonLopez.Mapper.MapperIgnoreAttribute")
            {
                return true;
            }
        }
        return false;
    }

    public static List<IPropertySymbol> GetReadableProperties(
        ITypeSymbol type,
        INamedTypeSymbol? withinSymbol,
        Compilation compilation)
    {
        var result = new List<IPropertySymbol>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        IEnumerable<ITypeSymbol> typesToInspect = type.TypeKind == TypeKind.Interface
            ? new[] { type }.Concat(type.AllInterfaces)
            : RoslynInvariants.GetBaseTypesAndSelf(type);

        foreach (var currentType in typesToInspect)
        {
            foreach (var prop in currentType.GetMembers().OfType<IPropertySymbol>())
            {
                if (prop.IsStatic || prop.IsIndexer || prop.Name == "EqualityContract")
                {
                    continue;
                }

                if (!seen.Add(prop.Name))
                {
                    continue;
                }

                if (prop.GetMethod == null || HasMapperIgnore(prop))
                {
                    continue;
                }

                if (withinSymbol != null && !compilation.IsSymbolAccessibleWithin(prop.GetMethod, withinSymbol))
                {
                    continue;
                }

                result.Add(prop);
            }
        }

        return result;
    }

    public static List<IPropertySymbol> GetAllProperties(ITypeSymbol type)
    {
        var result = new List<IPropertySymbol>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        IEnumerable<ITypeSymbol> typesToInspect = type.TypeKind == TypeKind.Interface
            ? new[] { type }.Concat(type.AllInterfaces)
            : RoslynInvariants.GetBaseTypesAndSelf(type);

        foreach (var currentType in typesToInspect)
        {
            foreach (var prop in currentType.GetMembers().OfType<IPropertySymbol>())
            {
                if (!prop.IsStatic && !prop.IsIndexer && seen.Add(prop.Name))
                {
                    result.Add(prop);
                }
            }
        }

        return result;
    }

    public static bool HasRequiredMembers(INamedTypeSymbol type)
    {
        foreach (var current in RoslynInvariants.GetBaseTypesAndSelf(type))
        {
            foreach (var member in current.GetMembers())
            {
                if (member is IPropertySymbol { IsStatic: false, IsRequired: true })
                {
                    return true;
                }
                if (member is IFieldSymbol { IsStatic: false, IsRequired: true })
                {
                    return true;
                }
            }
        }
        return false;
    }

    public static bool HasSetsRequiredMembers(IMethodSymbol method)
    {
        foreach (var attr in method.GetAttributes())
        {
            if (attr.AttributeClass?.Name == "SetsRequiredMembersAttribute" &&
                attr.AttributeClass.ContainingNamespace?.ToDisplayString() == "System.Diagnostics.CodeAnalysis")
            {
                return true;
            }
        }
        return false;
    }

    public static async Task<Document> AddMethodAttributeAsync(
        Document document,
        MethodDeclarationSyntax methodDecl,
        string attributeFullName,
        string[] stringArguments,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root == null) return document;

        var generator = SyntaxGenerator.GetGenerator(document);
        var argNodes = new SyntaxNode[stringArguments.Length];
        for (int i = 0; i < stringArguments.Length; i++)
        {
            argNodes[i] = generator.AttributeArgument(generator.LiteralExpression(stringArguments[i]));
        }

        var attribute = generator.Attribute(attributeFullName, argNodes)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var updatedMethod = generator.AddAttributes(methodDecl, attribute)
            .WithAdditionalAnnotations(Formatter.Annotation);

        var newRoot = root.ReplaceNode(methodDecl, updatedMethod);
        return document.WithSyntaxRoot(newRoot);
    }
}
