// Copyright © Erickson Lopez. MIT License.
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Formatting;

namespace EricksonLopez.Mapper.Analyzers;

/// <summary>
/// Provides a code fix for <c>ELM012</c> that adds the <see langword="partial"/> modifier to a mapper declaration
/// and any enclosing non-partial containing types.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MakePartialCodeFixProvider)), Shared]
public class MakePartialCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create("ELM012");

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
            if (diagnostic.Id != "ELM012") continue;

            var diagnosticSpan = await CodeFixHelpers.ResolveDiagnosticSpanAsync(
                context.Document, root, diagnostic, context.CancellationToken).ConfigureAwait(false);
            if (diagnosticSpan == null) continue;

            var token = root.FindToken(diagnosticSpan.Value.Start);
            var declaration = token.Parent?.AncestorsAndSelf().OfType<TypeDeclarationSyntax>().FirstOrDefault();
            if (!IsSupportedTargetTypeDeclaration(declaration)) continue;

            bool needsPartial = declaration!.AncestorsAndSelf()
                .OfType<TypeDeclarationSyntax>()
                .Any(t => !t.Modifiers.Any(SyntaxKind.PartialKeyword));

            if (!needsPartial) continue;

            var typeKind = declaration.Keyword.Text;
            context.RegisterCodeFix(
                CodeAction.Create(
                    title: $"Make {typeKind} partial",
                    createChangedDocument: c => MakePartialAsync(context.Document, declaration, c),
                    equivalenceKey: $"Make {typeKind} partial"),
                diagnostic);
        }
    }

    private static bool IsSupportedTargetTypeDeclaration(TypeDeclarationSyntax? declaration)
    {
        if (declaration is ClassDeclarationSyntax)
        {
            return true;
        }

        if (declaration is RecordDeclarationSyntax recordDecl)
        {
            return !recordDecl.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword);
        }

        return false;
    }

    private static async Task<Document> MakePartialAsync(
        Document document,
        TypeDeclarationSyntax typeDeclaration,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root == null) return document;

        var nodesToFix = typeDeclaration.AncestorsAndSelf()
            .OfType<TypeDeclarationSyntax>()
            .Where(t => !t.Modifiers.Any(SyntaxKind.PartialKeyword))
            .ToList();

        if (nodesToFix.Count == 0)
        {
            return document;
        }

        _ = SyntaxGenerator.GetGenerator(document);
        var currentRoot = root.TrackNodes(nodesToFix);

        foreach (var target in nodesToFix)
        {
            var current = currentRoot.GetCurrentNode(target);
            if (current == null || current.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                continue;
            }

            var partialToken = SyntaxFactory.Token(SyntaxKind.PartialKeyword);
            TypeDeclarationSyntax updated;

            if (current.Modifiers.Count == 0 && current.Keyword.HasLeadingTrivia)
            {
                var movedTrivia = current.Keyword.LeadingTrivia;
                partialToken = partialToken.WithLeadingTrivia(movedTrivia);
                var updatedKeyword = current.Keyword.WithLeadingTrivia(SyntaxTriviaList.Empty);
                updated = current.WithModifiers(SyntaxFactory.TokenList(partialToken))
                    .WithKeyword(updatedKeyword)
                    .WithAdditionalAnnotations(Formatter.Annotation);
            }
            else
            {
                updated = current.WithModifiers(current.Modifiers.Add(partialToken))
                    .WithAdditionalAnnotations(Formatter.Annotation);
            }

            currentRoot = currentRoot.ReplaceNode(current, updated);
        }

        return document.WithSyntaxRoot(currentRoot);
    }
}
