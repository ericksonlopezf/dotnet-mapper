// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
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
/// Provides a code fix for <c>ELM001</c> that adds a <c>[MapProperty("SourcePath", "Destination")]</c>
/// attribute using actual accessible properties discovered on the source type.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MapPropertyCodeFixProvider)), Shared]
public class MapPropertyCodeFixProvider : CodeFixProvider
{
    private const int MaxSuggestedCandidates = 5;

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
            if (methodSymbol == null || methodSymbol.Parameters.Length != 1) continue;

            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            var destPropertyName = CodeFixHelpers.ExtractFirstQuotedString(message);
            if (destPropertyName == null) continue;

            var ignoredSources = GetIgnoredSources(methodSymbol);
            var sourceType = CodeFixHelpers.UnwrapNullable(methodSymbol.Parameters[0].Type);
            var candidates = FindMatchingSourceCandidates(
                sourceType,
                destPropertyName,
                ignoredSources,
                methodSymbol.ContainingType,
                semanticModel.Compilation);

            foreach (var candidatePath in candidates)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        title: $"Add [MapProperty(\"{candidatePath}\", \"{destPropertyName}\")]",
                        createChangedDocument: c => CodeFixHelpers.AddMethodAttributeAsync(
                            context.Document,
                            methodDecl,
                            "EricksonLopez.Mapper.MapProperty",
                            new[] { candidatePath, destPropertyName },
                            c),
                        equivalenceKey: $"MapProperty_{candidatePath}_{destPropertyName}"),
                    diagnostic);
            }
        }
    }

    private static HashSet<string> GetIgnoredSources(IMethodSymbol methodSymbol)
    {
        var ignored = new HashSet<string>(StringComparer.Ordinal);
        foreach (var attr in methodSymbol.GetAttributes())
        {
            if (RoslynInvariants.GetAttributeClassFullName(attr) == "EricksonLopez.Mapper.MapIgnoreSourceAttribute" &&
                attr.ConstructorArguments.Length == 1 &&
                attr.ConstructorArguments[0].Value is string name)
            {
                ignored.Add(name);
            }
        }
        return ignored;
    }

    private static List<string> FindMatchingSourceCandidates(
        ITypeSymbol sourceType,
        string destName,
        HashSet<string> ignoredSources,
        INamedTypeSymbol? mapperSymbol,
        Compilation compilation)
    {
        var matches = new List<(int Score, string Path)>();
        var seenPaths = new HashSet<string>(StringComparer.Ordinal);
        var destTokens = TokenizeIdentifier(destName);

        var topLevelProps = CodeFixHelpers.GetReadableProperties(sourceType, mapperSymbol, compilation);

        foreach (var prop in topLevelProps)
        {
            if (ignoredSources.Contains(prop.Name))
            {
                continue;
            }

            int? topScore = ScoreCandidate(prop.Name, null, destName, destTokens);
            if (topScore != null && seenPaths.Add(prop.Name))
            {
                matches.Add((topScore.Value, prop.Name));
            }

            // 1-level flattened properties
            var propType = CodeFixHelpers.UnwrapNullable(prop.Type);
            if (propType.SpecialType == SpecialType.None &&
                propType.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface)
            {
                var nestedProps = CodeFixHelpers.GetReadableProperties(propType, mapperSymbol, compilation);
                foreach (var nested in nestedProps)
                {
                    string path = $"{prop.Name}.{nested.Name}";
                    if (ignoredSources.Contains(path))
                    {
                        continue;
                    }

                    int? nestedScore = ScoreCandidate(prop.Name + nested.Name, nested.Name, destName, destTokens);
                    if (nestedScore != null && seenPaths.Add(path))
                    {
                        // Slightly prefer top-level over nested when tied by adding +1 to flattened score except exact combined match
                        matches.Add((nestedScore.Value, path));
                    }
                }
            }
        }

        return matches
            .OrderBy(m => m.Score)
            .ThenBy(m => m.Path.Length)
            .ThenBy(m => m.Path, StringComparer.Ordinal)
            .Take(MaxSuggestedCandidates)
            .Select(m => m.Path)
            .ToList();
    }

    private static int? ScoreCandidate(
        string fullOrCombinedName,
        string? leafName,
        string destName,
        HashSet<string> destTokens)
    {
        bool isFlattened = leafName != null;

        // Tier 1: Exact case-insensitive match (e.g. name <-> Name, or Customer.Name <-> CustomerName)
        if (string.Equals(fullOrCombinedName, destName, StringComparison.OrdinalIgnoreCase))
        {
            return isFlattened ? 1 : 0;
        }

        // Tier 2: Exact flattened leaf match (e.g. Address.City <-> City)
        if (leafName != null && string.Equals(leafName, destName, StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        // Tier 3: Substring similarity (min length >= 2 to avoid single-char noise)
        string targetForSubstring = leafName ?? fullOrCombinedName;
        int minLen = Math.Min(targetForSubstring.Length, destName.Length);
        if (minLen >= 2 &&
            (targetForSubstring.IndexOf(destName, StringComparison.OrdinalIgnoreCase) >= 0 ||
             destName.IndexOf(targetForSubstring, StringComparison.OrdinalIgnoreCase) >= 0 ||
             (isFlattened && fullOrCombinedName.IndexOf(destName, StringComparison.OrdinalIgnoreCase) >= 0)))
        {
            return isFlattened ? 4 : 3;
        }

        // Tier 4: PascalCase/camelCase token overlap (shared token of length >= 2)
        var candidateTokens = TokenizeIdentifier(targetForSubstring);
        foreach (var token in candidateTokens)
        {
            if (token.Length >= 2 && destTokens.Contains(token))
            {
                return isFlattened ? 6 : 5;
            }
        }

        // Tier 5: Small Levenshtein edit distance for typos (e.g. Emial <-> Email)
        int maxLen = Math.Max(targetForSubstring.Length, destName.Length);
        if (maxLen >= 4)
        {
            int maxDist = Math.Min(2, maxLen / 3);
            if (maxDist >= 1 && ComputeLevenshteinDistance(targetForSubstring, destName) <= maxDist)
            {
                return isFlattened ? 8 : 7;
            }
        }

        return null;
    }

    private static HashSet<string> TokenizeIdentifier(string name)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(name)) return tokens;

        int start = 0;
        for (int i = 1; i < name.Length; i++)
        {
            char prev = name[i - 1];
            char curr = name[i];
            if (curr == '_')
            {
                if (i > start) tokens.Add(name.Substring(start, i - start));
                start = i + 1;
            }
            else if (char.IsUpper(curr) && (char.IsLower(prev) || char.IsDigit(prev)))
            {
                if (i > start) tokens.Add(name.Substring(start, i - start));
                start = i;
            }
        }

        if (start < name.Length)
        {
            tokens.Add(name.Substring(start));
        }

        return tokens;
    }

    private static int ComputeLevenshteinDistance(string a, string b)
    {
        int n = a.Length;
        int m = b.Length;
        var prev = new int[m + 1];
        var curr = new int[m + 1];

        for (int j = 0; j <= m; j++) prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            char ca = char.ToLowerInvariant(a[i - 1]);
            for (int j = 1; j <= m; j++)
            {
                char cb = char.ToLowerInvariant(b[j - 1]);
                int cost = ca == cb ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }

            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
}
