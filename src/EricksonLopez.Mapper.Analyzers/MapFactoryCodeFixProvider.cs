// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Analyzers;

/// <summary>
/// Provides a code fix for <c>ELM007</c> that adds a <c>[MapFactory("...")]</c> attribute
/// referencing an accessible static factory method discovered on the destination type.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MapFactoryCodeFixProvider)), Shared]
public class MapFactoryCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create("ELM007");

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
            if (diagnostic.Id != "ELM007") continue;

            var diagnosticSpan = await CodeFixHelpers.ResolveDiagnosticSpanAsync(
                context.Document, root, diagnostic, context.CancellationToken).ConfigureAwait(false);
            if (diagnosticSpan == null) continue;

            var token = root.FindToken(diagnosticSpan.Value.Start);
            var methodDecl = token.Parent?.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (methodDecl == null) continue;

            var methodSymbol = semanticModel.GetDeclaredSymbol(methodDecl, context.CancellationToken) as IMethodSymbol;
            if (methodSymbol == null) continue;

            if (HasExistingMapFactoryAttribute(methodSymbol)) continue;

            if (CodeFixHelpers.UnwrapNullable(methodSymbol.ReturnType) is not INamedTypeSymbol targetType)
            {
                continue;
            }

            var factoryNames = DiscoverAccessibleFactoryMethods(
                targetType, methodSymbol.ContainingType, semanticModel.Compilation);

            foreach (var factoryName in factoryNames)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        title: $"Add [MapFactory(\"{factoryName}\")]",
                        createChangedDocument: c => CodeFixHelpers.AddMethodAttributeAsync(
                            context.Document,
                            methodDecl,
                            "EricksonLopez.Mapper.MapFactory",
                            new[] { factoryName },
                            c),
                        equivalenceKey: $"MapFactory_{factoryName}"),
                    diagnostic);
            }
        }
    }

    private static bool HasExistingMapFactoryAttribute(IMethodSymbol methodSymbol)
    {
        foreach (var attr in methodSymbol.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassFullName(attr) == "EricksonLopez.Mapper.MapFactoryAttribute")
            {
                return true;
            }
        }
        return false;
    }

    private static List<string> DiscoverAccessibleFactoryMethods(
        INamedTypeSymbol targetType,
        INamedTypeSymbol? mapperSymbol,
        Compilation compilation)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var factories = new List<(string Name, bool HasParameters)>();

        foreach (var member in targetType.GetMembers())
        {
            if (member is not IMethodSymbol method ||
                method.MethodKind != MethodKind.Ordinary ||
                !method.IsStatic ||
                method.IsGenericMethod)
            {
                continue;
            }

            if (mapperSymbol != null && !compilation.IsSymbolAccessibleWithin(method, mapperSymbol))
            {
                continue;
            }

            if (!SymbolEqualityComparer.Default.Equals(CodeFixHelpers.UnwrapNullable(method.ReturnType), targetType))
            {
                continue;
            }

            if (!SyntaxFacts.IsValidIdentifier(method.Name))
            {
                continue;
            }

            if (seen.Add(method.Name))
            {
                factories.Add((method.Name, method.Parameters.Length > 0));
            }
        }

        // Prefer factories with parameters first (since ELM007 is ambiguous parameterized ctors), preserving declaration order otherwise.
        return factories
            .OrderByDescending(f => f.HasParameters)
            .Select(f => f.Name)
            .ToList();
    }
}
