// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace EricksonLopez.Mapper.Generator;

/// <summary>
/// Provides compile-time source generation for strongly-typed object mappers annotated with <c>MapperAttribute</c>.
/// </summary>
[Generator]
public class MapperGenerator : IIncrementalGenerator
{
    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Stream 1: Semantic extraction -> pure CodeGenerationModel (TypeMapping) with ZERO CompilationProvider or DiagnosticInfo.
        var extractionProvider = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                "EricksonLopez.Mapper.MapperAttribute",
                predicate: static (node, _) => node is ClassDeclarationSyntax or InterfaceDeclarationSyntax ||
                    (node is RecordDeclarationSyntax r && !r.IsKind(SyntaxKind.RecordStructDeclaration)),
                transform: static (ctx, ct) => Pipeline.MapperExtractor.Extract(ctx, ct))
            .Where(static r => r is not null)!;

        var codeGenProvider = extractionProvider
            .Select(static (r, _) => r!.Mapping)
            .Where(static m => m is not null)
            .Select(static (m, _) => m!);

        context.RegisterSourceOutput(
            codeGenProvider,
            static (spc, typeMapping) => EmitTypeMapping(typeMapping, spc.AddSource, spc.CancellationToken));

        // Stream 2: DiagnosticsModel rehydrated against CompilationProvider independently of code generation.
        var diagnosticsProvider = extractionProvider
            .Select(static (r, _) => r!.Diagnostics)
            .Where(static d => d.Diagnostics.Count > 0);

        context.RegisterSourceOutput(
            diagnosticsProvider.Combine(context.CompilationProvider),
            static (spc, tuple) => Pipeline.DiagnosticLocationHelper.ReportDiagnostics(tuple.Left, tuple.Right, spc));

        // Stream 3: Assembly-level [GenerateMapperRegistration] options via [assembly:] AttributeListSyntax provider.
        var diAttrProvider = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => node is AttributeListSyntax al &&
                    al.Target?.Identifier.IsKind(SyntaxKind.AssemblyKeyword) == true,
                transform: static (ctx, ct) => Pipeline.AssemblyAttributeExtractor.TryExtractDiAttribute((AttributeListSyntax)ctx.Node, ctx.SemanticModel, ct))
            .Where(static d => d is not null)
            .Select(static (d, _) => d!)
            .Collect()
            .Select(static (arr, _) => arr.Length > 0 ? arr[0] : new Models.DiRegistrationExtraction(false));

        var diStateProvider = diAttrProvider
            .Combine(context.CompilationProvider)
            .Select(static (tuple, _) => BuildDiState(tuple.Left, tuple.Right));

        var diOptionsProvider = diStateProvider
            .Select(static (s, _) => s.Options);

        var diProvider = codeGenProvider.Collect().Combine(diOptionsProvider);
        context.RegisterSourceOutput(
            diProvider,
            static (spc, source) => DependencyInjectionEmitter.EmitDIRegistration(source.Left, source.Right, spc));

        var diMissingServiceCollectionProvider = diStateProvider
            .Select(static (s, _) => s.MissingServiceCollectionDiagnostic);

        context.RegisterSourceOutput(
            diMissingServiceCollectionProvider.Combine(context.CompilationProvider),
            static (spc, tuple) =>
            {
                if (tuple.Left is not null)
                {
                    Pipeline.DiagnosticLocationHelper.ReportDiagnostic(
                        tuple.Left, tuple.Right, spc.ReportDiagnostic, spc.CancellationToken);
                }
            });
    }

    private static (Models.DiRegistrationOptions Options, Models.DiagnosticInfo? MissingServiceCollectionDiagnostic) BuildDiState(
        Models.DiRegistrationExtraction diAttr,
        Compilation compilation)
    {
        string assemblyName = compilation.AssemblyName ?? "Generated";
        if (!diAttr.HasAttribute)
        {
            return (new Models.DiRegistrationOptions(false, assemblyName), null);
        }

        bool hasIServiceCollection = compilation.GetTypeByMetadataName("Microsoft.Extensions.DependencyInjection.IServiceCollection") != null;
        var options = new Models.DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: assemblyName,
            MethodName: diAttr.MethodName,
            ClassName: diAttr.ClassName,
            Lifetime: diAttr.Lifetime,
            IsPublic: diAttr.IsPublic,
            HasIServiceCollection: hasIServiceCollection);

        Models.DiagnosticInfo? missingDiag = !hasIServiceCollection
            ? diAttr.MissingServiceCollectionDiagnostic
            : null;

        return (options, missingDiag);
    }

    internal static Models.TypeMapping? ProcessMapperSymbol(
        INamedTypeSymbol mapperSymbol,
        Compilation compilation,
        CancellationToken cancellationToken)
        => ProcessMapperSymbolResult(mapperSymbol, compilation, cancellationToken)?.Mapping;

    internal static Models.MapperExtractionResult? ProcessMapperSymbolResult(
        INamedTypeSymbol mapperSymbol,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var assemblyDefaults = Pipeline.AssemblyAttributeExtractor.ExtractAssemblyDefaults(compilation.Assembly);
        return Pipeline.MapperExtractor.ProcessMapperSymbol(mapperSymbol, compilation, assemblyDefaults, cancellationToken);
    }

    internal static string GetAccessibilityModifier(ISymbol symbol)
        => Pipeline.SymbolTypeHelpers.GetAccessibilityModifier(symbol);

    internal static Models.TypeReference CreateTypeReference(ITypeSymbol type)
        => Pipeline.SymbolTypeHelpers.CreateTypeReference(type);

    internal static bool IsNullableType(ITypeSymbol type)
        => Pipeline.SymbolTypeHelpers.IsNullableType(type);

    internal static void EmitTypeMapping(
        Models.TypeMapping typeMapping,
        Action<string, SourceText> addSource,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string sourceCode = CodeEmitter.GenerateSourceCode(typeMapping);
        string safeClassName = CodeEmitter.EscapeIdentifier(typeMapping.ClassName).Replace("@", "");
        string sourceFileName = !string.IsNullOrWhiteSpace(typeMapping.HintName)
            ? typeMapping.HintName!
            : (string.IsNullOrWhiteSpace(typeMapping.Namespace)
                ? $"{safeClassName}.g.cs"
                : $"{CodeEmitter.EscapeIdentifier(typeMapping.Namespace).Replace("@", "")}.{safeClassName}.g.cs");
        addSource(sourceFileName, SourceText.From(sourceCode, Encoding.UTF8));
    }
}
