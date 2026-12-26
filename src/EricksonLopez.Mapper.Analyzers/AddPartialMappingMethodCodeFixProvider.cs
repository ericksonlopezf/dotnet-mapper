// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Globalization;
using System.Linq;
using System.Text;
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
/// Provides a code fix for <c>ELM003</c> that generates a partial or interface mapping method stub
/// to allow custom conversion logic for unsupported type pairs.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddPartialMappingMethodCodeFixProvider)), Shared]
public class AddPartialMappingMethodCodeFixProvider : CodeFixProvider
{
    private static readonly SymbolDisplayFormat MinimalTypeDisplayFormat =
        SymbolDisplayFormat.MinimallyQualifiedFormat
            .WithMiscellaneousOptions(
                SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
                SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
                SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <inheritdoc/>
    public sealed override ImmutableArray<string> FixableDiagnosticIds => ImmutableArray.Create("ELM003");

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
            if (diagnostic.Id != "ELM003") continue;

            var diagnosticSpan = await CodeFixHelpers.ResolveDiagnosticSpanAsync(
                context.Document, root, diagnostic, context.CancellationToken).ConfigureAwait(false);
            if (diagnosticSpan == null) continue;

            var token = root.FindToken(diagnosticSpan.Value.Start);
            var methodDecl = token.Parent?.AncestorsAndSelf().OfType<MethodDeclarationSyntax>().FirstOrDefault();
            if (methodDecl == null) continue;

            var typeDecl = methodDecl.Parent as TypeDeclarationSyntax;
            if (!IsSupportedContainerType(typeDecl)) continue;

            var methodSymbol = semanticModel.GetDeclaredSymbol(methodDecl, context.CancellationToken);
            if (methodSymbol == null) continue;

            var message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            var parts = ExtractTypes(message);
            if (parts == null) continue;

            var (rawSourceType, rawDestType, _) = parts.Value;
            var position = typeDecl!.OpenBraceToken.SpanStart;

            var sourceTypeSymbol = ResolveTypeSymbol(rawSourceType, methodSymbol, semanticModel, position);
            var destTypeSymbol = ResolveTypeSymbol(rawDestType, methodSymbol, semanticModel, position);

            if (!IsValidConversionPair(sourceTypeSymbol, destTypeSymbol, methodSymbol.ContainingType))
            {
                continue;
            }

            string sourceTypeDisplay = sourceTypeSymbol!.ToMinimalDisplayString(semanticModel, position, MinimalTypeDisplayFormat);
            string destTypeDisplay = destTypeSymbol!.ToMinimalDisplayString(semanticModel, position, MinimalTypeDisplayFormat);
            string methodName = BuildMethodName(destTypeSymbol!);

            bool isInterface = typeDecl is InterfaceDeclarationSyntax;
            bool isStatic = !isInterface &&
                            (typeDecl.Modifiers.Any(SyntaxKind.StaticKeyword) ||
                             methodDecl.Modifiers.Any(SyntaxKind.StaticKeyword));

            context.RegisterCodeFix(
                CodeAction.Create(
                    title: $"Add partial mapping method for {sourceTypeDisplay} → {destTypeDisplay}",
                    createChangedDocument: c => AddMappingMethodAsync(
                        context.Document, typeDecl, sourceTypeDisplay, destTypeDisplay, methodName, isInterface, isStatic, c),
                    equivalenceKey: $"AddPartialMapping_{sourceTypeSymbol!.ToDisplayString()}_{destTypeSymbol!.ToDisplayString()}"),
                diagnostic);
        }
    }

    private static bool IsSupportedContainerType(TypeDeclarationSyntax? typeDecl)
    {
        if (typeDecl is ClassDeclarationSyntax or InterfaceDeclarationSyntax)
        {
            return true;
        }

        if (typeDecl is RecordDeclarationSyntax recordDecl)
        {
            return !recordDecl.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword);
        }

        return false;
    }

    private static bool IsValidConversionPair(
        ITypeSymbol? sourceType,
        ITypeSymbol? destType,
        INamedTypeSymbol? mapperSymbol)
    {
        if (sourceType == null || destType == null)
        {
            return false;
        }

        if (sourceType.TypeKind is TypeKind.Error or TypeKind.Dynamic ||
            destType.TypeKind is TypeKind.Error or TypeKind.Dynamic)
        {
            return false;
        }

        if (sourceType.SpecialType == SpecialType.System_Void ||
            destType.SpecialType == SpecialType.System_Void)
        {
            return false;
        }

        var unwrappedSrc = CodeFixHelpers.UnwrapNullable(sourceType);
        var unwrappedDst = CodeFixHelpers.UnwrapNullable(destType);
        if (SymbolEqualityComparer.Default.Equals(unwrappedSrc, unwrappedDst))
        {
            return false;
        }

        if (mapperSymbol != null)
        {
            foreach (var member in mapperSymbol.GetMembers().OfType<IMethodSymbol>())
            {
                if (member.Parameters.Length == 1 &&
                    SymbolEqualityComparer.Default.Equals(member.Parameters[0].Type, sourceType) &&
                    SymbolEqualityComparer.Default.Equals(member.ReturnType, destType))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static ITypeSymbol? ResolveTypeSymbol(
        string rawTypeName,
        IMethodSymbol methodSymbol,
        SemanticModel semanticModel,
        int position)
    {
        if (string.IsNullOrWhiteSpace(rawTypeName))
        {
            return null;
        }

        // 1. Search type graph reachable from the mapping method's parameters and return type.
        var visited = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<(ITypeSymbol Type, int Depth)>();

        foreach (var param in methodSymbol.Parameters)
        {
            EnqueueIfNew(param.Type, 0, visited, queue);
        }
        EnqueueIfNew(methodSymbol.ReturnType, 0, visited, queue);

        while (queue.Count > 0)
        {
            var (current, depth) = queue.Dequeue();
            if (MatchesDisplayName(current, rawTypeName))
            {
                return current;
            }

            if (depth >= 4)
            {
                continue;
            }

            var unwrapped = CodeFixHelpers.UnwrapNullable(current);
            if (!SymbolEqualityComparer.Default.Equals(unwrapped, current))
            {
                EnqueueIfNew(unwrapped, depth, visited, queue);
            }

            if (current is IArrayTypeSymbol arrayType)
            {
                EnqueueIfNew(arrayType.ElementType, depth + 1, visited, queue);
            }
            else if (current is INamedTypeSymbol named)
            {
                foreach (var typeArg in named.TypeArguments)
                {
                    EnqueueIfNew(typeArg, depth + 1, visited, queue);
                }

                if (named.IsTupleType)
                {
                    foreach (var elem in named.TupleElements)
                    {
                        EnqueueIfNew(elem.Type, depth + 1, visited, queue);
                    }
                }

                if (named.SpecialType == SpecialType.None && depth < 3)
                {
                    foreach (var member in named.GetMembers())
                    {
                        if (member is IPropertySymbol { IsStatic: false, IsIndexer: false } prop)
                        {
                            EnqueueIfNew(prop.Type, depth + 1, visited, queue);
                        }
                        else if (member is IFieldSymbol { IsStatic: false } field)
                        {
                            EnqueueIfNew(field.Type, depth + 1, visited, queue);
                        }
                    }

                    foreach (var ctor in named.InstanceConstructors)
                    {
                        foreach (var ctorParam in ctor.Parameters)
                        {
                            EnqueueIfNew(ctorParam.Type, depth + 1, visited, queue);
                        }
                    }
                }
            }
        }

        // 2. Metadata lookup fallback.
        var byMetadata = semanticModel.Compilation.GetTypeByMetadataName(rawTypeName);
        if (byMetadata != null)
        {
            return byMetadata;
        }

        // 3. Speculative type resolution in the SemanticModel at the mapper scope.
        var parsedType = SyntaxFactory.ParseTypeName(rawTypeName);
        if (!parsedType.ContainsDiagnostics)
        {
            var speculativeType = semanticModel.GetSpeculativeTypeInfo(
                position, parsedType, SpeculativeBindingOption.BindAsTypeOrNamespace).Type;
            if (speculativeType != null && speculativeType.TypeKind != TypeKind.Error)
            {
                return speculativeType;
            }
        }

        return null;
    }

    private static void EnqueueIfNew(
        ITypeSymbol type,
        int depth,
        HashSet<ITypeSymbol> visited,
        Queue<(ITypeSymbol Type, int Depth)> queue)
    {
        if (visited.Add(type))
        {
            queue.Enqueue((type, depth));
        }
    }

    private static bool MatchesDisplayName(ITypeSymbol symbol, string rawTypeName)
    {
        return string.Equals(symbol.ToDisplayString(), rawTypeName, StringComparison.Ordinal) ||
               string.Equals(symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), rawTypeName, StringComparison.Ordinal) ||
               string.Equals(symbol.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(), rawTypeName, StringComparison.Ordinal);
    }

    private static async Task<Document> AddMappingMethodAsync(
        Document document,
        TypeDeclarationSyntax typeDecl,
        string sourceTypeDisplay,
        string destTypeDisplay,
        string methodName,
        bool isInterface,
        bool isStatic,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root == null) return document;

        _ = SyntaxGenerator.GetGenerator(document);

        var methodDecl = SyntaxFactory.MethodDeclaration(
                SyntaxFactory.ParseTypeName(destTypeDisplay),
                SyntaxFactory.Identifier(methodName))
            .AddParameterListParameters(
                SyntaxFactory.Parameter(SyntaxFactory.Identifier("source"))
                    .WithType(SyntaxFactory.ParseTypeName(sourceTypeDisplay)))
            .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken))
            .WithLeadingTrivia(SyntaxFactory.ElasticMarker)
            .WithAdditionalAnnotations(Formatter.Annotation);

        if (!isInterface)
        {
            if (isStatic)
            {
                methodDecl = methodDecl.AddModifiers(
                    SyntaxFactory.Token(SyntaxKind.PublicKeyword),
                    SyntaxFactory.Token(SyntaxKind.StaticKeyword),
                    SyntaxFactory.Token(SyntaxKind.PartialKeyword));
            }
            else
            {
                methodDecl = methodDecl.AddModifiers(
                    SyntaxFactory.Token(SyntaxKind.PublicKeyword),
                    SyntaxFactory.Token(SyntaxKind.PartialKeyword));
            }
        }

        var updatedTypeDecl = typeDecl.AddMembers(methodDecl);
        var newRoot = root.ReplaceNode(typeDecl, updatedTypeDecl);

        return document.WithSyntaxRoot(newRoot);
    }

    internal static (string sourceType, string destType, string memberName)? ExtractTypes(string message)
    {
        // Format: "Cannot convert from '{0}' to '{1}' for member '{2}'"
        var fromIdx = message.IndexOf("from '", StringComparison.Ordinal);
        if (fromIdx == -1) return null;

        var srcStart = fromIdx + 6;
        var srcEnd = message.IndexOf('\'', srcStart);
        if (srcEnd == -1) return null;

        var toIdx = message.IndexOf("to '", srcEnd + 1, StringComparison.Ordinal);
        if (toIdx == -1) return null;

        var dstStart = toIdx + 4;
        var dstEnd = message.IndexOf('\'', dstStart);
        if (dstEnd == -1) return null;

        var memberIdx = message.IndexOf("for member '", dstEnd + 1, StringComparison.Ordinal);
        if (memberIdx == -1) return null;

        var memStart = memberIdx + 12;
        var memEnd = message.IndexOf('\'', memStart);
        if (memEnd == -1) return null;

        var sourceType = message.Substring(srcStart, srcEnd - srcStart);
        var destType = message.Substring(dstStart, dstEnd - dstStart);
        var member = message.Substring(memStart, memEnd - memStart);

        if (string.IsNullOrWhiteSpace(sourceType) || string.IsNullOrWhiteSpace(destType))
        {
            return null;
        }

        return (sourceType, destType, member);
    }

    internal static string BuildMethodName(ITypeSymbol destType)
    {
        string raw = BuildTypeIdentifierPart(destType);
        string candidate = $"Map{raw}";
        return SyntaxFacts.IsValidIdentifier(candidate) ? candidate : "MapValue";
    }

    private static string BuildTypeIdentifierPart(ITypeSymbol type)
    {
        var unwrapped = CodeFixHelpers.UnwrapNullable(type);

        if (unwrapped is IArrayTypeSymbol arrayType)
        {
            return BuildTypeIdentifierPart(arrayType.ElementType) + "Array";
        }

        if (unwrapped is IPointerTypeSymbol ptrType)
        {
            return BuildTypeIdentifierPart(ptrType.PointedAtType) + "Ptr";
        }

        if (unwrapped is INamedTypeSymbol named)
        {
            if (named.IsTupleType)
            {
                var sb = new StringBuilder("TupleOf");
                for (int i = 0; i < named.TupleElements.Length; i++)
                {
                    if (i > 0) sb.Append("And");
                    var elem = named.TupleElements[i];
                    sb.Append(BuildTypeIdentifierPart(elem.Type));
                    if (elem.IsExplicitlyNamedTupleElement)
                    {
                        sb.Append(CapitalizeFirst(elem.Name));
                    }
                }
                return sb.ToString();
            }

            if (named.IsGenericType)
            {
                var sb = new StringBuilder(CapitalizeFirst(named.Name));
                sb.Append("Of");
                for (int i = 0; i < named.TypeArguments.Length; i++)
                {
                    if (i > 0) sb.Append("And");
                    sb.Append(BuildTypeIdentifierPart(named.TypeArguments[i]));
                }
                return sb.ToString();
            }

            return GetSpecialOrSimpleName(named);
        }

        return SanitizeIdentifier(unwrapped.Name);
    }

    private static string GetSpecialOrSimpleName(INamedTypeSymbol named)
    {
        return named.SpecialType switch
        {
            SpecialType.System_Boolean => "Bool",
            SpecialType.System_Byte => "Byte",
            SpecialType.System_SByte => "SByte",
            SpecialType.System_Int16 => "Short",
            SpecialType.System_UInt16 => "UShort",
            SpecialType.System_Int32 => "Int",
            SpecialType.System_UInt32 => "UInt",
            SpecialType.System_Int64 => "Long",
            SpecialType.System_UInt64 => "ULong",
            SpecialType.System_Single => "Float",
            SpecialType.System_Double => "Double",
            SpecialType.System_Decimal => "Decimal",
            SpecialType.System_Char => "Char",
            SpecialType.System_String => "String",
            SpecialType.System_Object => "Object",
            _ => SanitizeIdentifier(named.Name)
        };
    }

    internal static string SanitizeIdentifier(string typeName)
    {
        if (string.IsNullOrEmpty(typeName)) return "Value";

        var s = typeName.Trim()
            .Replace("[]", "Array")
            .Replace("?", "")
            .Replace("*", "Ptr");

        if (!s.Contains('<') && !s.Contains('(') && !s.Contains(',') && !s.Contains(' ') && !s.Contains('.'))
        {
            return CapitalizeFirst(s);
        }

        var sb = new StringBuilder();
        bool capitalizeNext = true;

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '<')
            {
                sb.Append("Of");
                capitalizeNext = true;
            }
            else if (c is '>' or ')')
            {
                // omit closing brackets
            }
            else if (c == '(')
            {
                sb.Append("TupleOf");
                capitalizeNext = true;
            }
            else if (c == ',')
            {
                sb.Append("And");
                capitalizeNext = true;
            }
            else if (char.IsWhiteSpace(c) || c == '.')
            {
                capitalizeNext = true;
            }
            else if (char.IsLetterOrDigit(c) || c == '_')
            {
                sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
                capitalizeNext = false;
            }
        }

        var result = sb.ToString();
        if (string.IsNullOrEmpty(result)) return "Value";
        if (char.IsDigit(result[0])) result = "_" + result;

        return CapitalizeFirst(result);
    }

    private static string CapitalizeFirst(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return char.ToUpperInvariant(s[0]) + s.Substring(1);
    }
}
