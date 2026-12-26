// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Analyzers;

/// <summary>
/// Provides a code fix for <c>ELM001</c> that adds a <c>[MapIgnore("MemberName")]</c> attribute
/// to ignore optional unmapped destination members.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MapIgnoreCodeFixProvider)), Shared]
public class MapIgnoreCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create("ELM001");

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
            if (diagnostic.Id != "ELM001") continue;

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

            if (HasExistingMapIgnore(methodSymbol, propertyName)) continue;

            if (!CanSafelyIgnoreMember(methodSymbol, propertyName, semanticModel.Compilation))
            {
                continue;
            }

            context.RegisterCodeFix(
                CodeAction.Create(
                    title: $"Add [MapIgnore(\"{propertyName}\")]",
                    createChangedDocument: c => CodeFixHelpers.AddMethodAttributeAsync(
                        context.Document,
                        methodDecl,
                        "EricksonLopez.Mapper.MapIgnore",
                        new[] { propertyName },
                        c),
                    equivalenceKey: $"MapIgnore_{propertyName}"),
                diagnostic);
        }
    }

    private static bool HasExistingMapIgnore(IMethodSymbol methodSymbol, string propertyName)
    {
        foreach (var attr in methodSymbol.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassFullName(attr) == "EricksonLopez.Mapper.MapIgnoreAttribute" &&
                attr.ConstructorArguments.Length == 1 &&
                attr.ConstructorArguments[0].Value is string existing &&
                string.Equals(existing, propertyName, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static bool CanSafelyIgnoreMember(
        IMethodSymbol methodSymbol,
        string propertyName,
        Compilation compilation)
    {
        var unwrappedTarget = CodeFixHelpers.UnwrapNullable(methodSymbol.ReturnType);
        var prop = CodeFixHelpers.GetAllProperties(unwrappedTarget)
            .FirstOrDefault(p => string.Equals(p.Name, propertyName, StringComparison.Ordinal));

        if (prop == null || !prop.IsRequired)
        {
            return true;
        }

        // Required members cannot be omitted via [MapIgnore] unless a factory or [SetsRequiredMembers] constructor handles them.
        bool hasMapFactory = methodSymbol.GetAttributes()
            .Any(a => RoslynInvariants.GetAttributeClassFullName(a) == "EricksonLopez.Mapper.MapFactoryAttribute");
        if (hasMapFactory)
        {
            return true;
        }

        if (unwrappedTarget is INamedTypeSymbol namedTarget)
        {
            var mapperSymbol = methodSymbol.ContainingType;
            var accessibleCtors = namedTarget.InstanceConstructors
                .Where(c => mapperSymbol == null || compilation.IsSymbolAccessibleWithin(c, mapperSymbol))
                .ToList();

            var explicitParamless = accessibleCtors.FirstOrDefault(c => c.Parameters.Length == 0 && !c.IsImplicitlyDeclared);
            var paramless = explicitParamless ?? accessibleCtors.FirstOrDefault(c => c.Parameters.Length == 0);
            if (paramless != null)
            {
                return CodeFixHelpers.HasSetsRequiredMembers(paramless);
            }

            var parameterized = accessibleCtors.Where(c => c.Parameters.Length > 0).ToList();
            if (parameterized.Count == 1 && CodeFixHelpers.HasSetsRequiredMembers(parameterized[0]))
            {
                return true;
            }
        }

        return false;
    }
}
