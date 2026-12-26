// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VerifyXunit;

namespace EricksonLopez.Mapper.Generator.Tests.Infrastructure;

public static class GeneratorTestHelper
{
    public static ImmutableArray<MetadataReference> BclReferences => CachedBclReferences.Value;

    public static ImmutableArray<MetadataReference> DefaultReferences => CachedReferences.Value;

    private static readonly Lazy<ImmutableArray<MetadataReference>> CachedBclReferences = new(() =>
    {
        string runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var builder = ImmutableArray.CreateBuilder<MetadataReference>();
        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (string path in tpa.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path) &&
                    string.Equals(Path.GetDirectoryName(path), runtimeDir, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(path))
                {
                    builder.Add(MetadataReference.CreateFromFile(path));
                }
            }
        }

        return builder.ToImmutable();
    });

    private static readonly Lazy<ImmutableArray<MetadataReference>> CachedReferences = new(() =>
        CachedBclReferences.Value.Add(
            MetadataReference.CreateFromFile(typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.Location)));

    public static (INamedTypeSymbol Symbol, Compilation Compilation) CreateCompilation(string source, string typeName, bool normalize = true)
    {
        string normalizedSource = normalize ? SourceNormalizer.Normalize(source) : source;
        var syntaxTree = CSharpSyntaxTree.ParseText(normalizedSource);
        var compilation = CSharpCompilation.Create(
            assemblyName: "TestsAssembly",
            syntaxTrees: new[] { syntaxTree },
            references: CachedReferences.Value,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var model = compilation.GetSemanticModel(syntaxTree);
        var typeDecl = syntaxTree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>().First(t => t.Identifier.Text == typeName);
        var symbol = (INamedTypeSymbol)model.GetDeclaredSymbol(typeDecl)!;
        return (symbol, compilation);
    }



    public static (ImmutableArray<Diagnostic> Diagnostics, string GeneratedSource, Compilation OutputCompilation) RunGenerator(
        string source,
        bool verifyEmittedCodeCompiles = true,
        CancellationToken cancellationToken = default)
    {
        string normalizedSource = SourceNormalizer.Normalize(source);

        var syntaxTree = CSharpSyntaxTree.ParseText(normalizedSource, cancellationToken: cancellationToken);
        var references = CachedReferences.Value;

        var compilation = CSharpCompilation.Create(
            assemblyName: "TestsAssembly",
            syntaxTrees: new[] { syntaxTree },
            references: references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var initialDiagnostics = compilation.GetDiagnostics(cancellationToken);
        var initialErrors = initialDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error && d.Id != "CS8795").ToList();
        if (initialErrors.Any())
        {
            throw new InvalidOperationException("Test source compilation failed: " + string.Join(", ", initialErrors.Select(d => d.ToString())));
        }

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generateDiagnostics, cancellationToken);

        string generatedSource = string.Join(
            Environment.NewLine,
            outputCompilation.SyntaxTrees.Skip(1).Select(t => t.ToString()));

        if (verifyEmittedCodeCompiles && !string.IsNullOrWhiteSpace(generatedSource) && !generateDiagnostics.Any(d => d.Severity == DiagnosticSeverity.Error))
        {
            var finalDiagnostics = outputCompilation.GetDiagnostics(cancellationToken);
            var finalErrors = finalDiagnostics.Where(d =>
                d.Severity == DiagnosticSeverity.Error ||
                (d.Severity == DiagnosticSeverity.Warning &&
                 !d.IsSuppressed &&
                 d.Location.SourceTree != syntaxTree &&
                 !d.Id.StartsWith("ELM", StringComparison.Ordinal))).ToList();
            if (finalErrors.Any())
            {
                throw new InvalidOperationException("Generated code produced semantic compilation errors/warnings: " + string.Join(", ", finalErrors.Select(d => d.ToString())) + "\n\nGenerated Code:\n" + generatedSource);
            }
        }

        return (generateDiagnostics, generatedSource, outputCompilation);
    }

    private sealed class CollectibleAssemblyLoadContext : AssemblyLoadContext
    {
        public CollectibleAssemblyLoadContext() : base(isCollectible: true)
        {
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (string.Equals(assemblyName.Name, "EricksonLopez.Mapper.Abstractions", StringComparison.OrdinalIgnoreCase))
            {
                return typeof(EricksonLopez.Mapper.MapperAttribute).Assembly;
            }
            return null;
        }
    }

    public static (ImmutableArray<Diagnostic> Diagnostics, string GeneratedSource) EmitAndExecute(
        string source,
        Action<Assembly> execute,
        NullableContextOptions nullableContextOptions = NullableContextOptions.Enable,
        bool treatWarningsAsErrors = true,
        CancellationToken cancellationToken = default)
    {
        string normalizedSource = SourceNormalizer.Normalize(source);
        var syntaxTree = CSharpSyntaxTree.ParseText(normalizedSource, cancellationToken: cancellationToken);
        var references = CachedReferences.Value;

        var compilationOptions = new CSharpCompilationOptions(
            OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: nullableContextOptions);

        var compilation = CSharpCompilation.Create(
            assemblyName: $"TestEmit_{Guid.NewGuid():N}",
            syntaxTrees: new[] { syntaxTree },
            references: references,
            options: compilationOptions);

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var generateDiagnostics, cancellationToken);

        string generatedSource = string.Join(
            Environment.NewLine,
            outputCompilation.SyntaxTrees.Skip(1).Select(t => t.ToString()));

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream, cancellationToken: cancellationToken);
        var disallowedDiagnostics = emitResult.Diagnostics.Where(d =>
            d.Severity == DiagnosticSeverity.Error ||
            (d.Severity == DiagnosticSeverity.Warning &&
             !d.IsSuppressed &&
             !d.Id.StartsWith("ELM", StringComparison.Ordinal) &&
             (treatWarningsAsErrors || d.Location.SourceTree != syntaxTree))).ToList();
        if (!emitResult.Success || disallowedDiagnostics.Any())
        {
            string genDiagsText = generateDiagnostics.Any()
                ? "\nGenerator Diagnostics: " + string.Join("; ", generateDiagnostics.Select(d => d.ToString()))
                : string.Empty;
            throw new InvalidOperationException(
                "Emitting generated assembly failed: " +
                string.Join("; ", disallowedDiagnostics.Select(d => d.ToString())) +
                genDiagsText +
                "\n\nGenerated Code:\n" + generatedSource);
        }

        peStream.Position = 0;
        var alc = new CollectibleAssemblyLoadContext();
        try
        {
            var assembly = alc.LoadFromStream(peStream);
            execute(assembly);
        }
        finally
        {
            alc.Unload();
        }

        return (generateDiagnostics, generatedSource);
    }

    public static (ImmutableArray<Diagnostic> Diagnostics, string Output) RunGeneratorSimple(string source, CancellationToken cancellationToken = default)
    {
        var (diagnostics, output, _) = RunGenerator(source, verifyEmittedCodeCompiles: false, cancellationToken: cancellationToken);
        return (diagnostics, output);
    }

    public static (ImmutableArray<Diagnostic> Diagnostics, string Output) RunGeneratorWithValidation(string source, CancellationToken cancellationToken = default)
    {
        var (diagnostics, output, _) = RunGenerator(source, verifyEmittedCodeCompiles: true, cancellationToken: cancellationToken);
        return (diagnostics, output);
    }

    public static async Task RunGeneratorAndVerify(string source, [System.Runtime.CompilerServices.CallerMemberName] string testName = "", [System.Runtime.CompilerServices.CallerFilePath] string filePath = "")
    {
        string normalizedSource = SourceNormalizer.Normalize(source);

        var syntaxTree = CSharpSyntaxTree.ParseText(normalizedSource);
        var references = CachedReferences.Value;

        var compilation = CSharpCompilation.Create(
            assemblyName: "Tests",
            syntaxTrees: new[] { syntaxTree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var compDiags = compilation.GetDiagnostics();
        var errors = compDiags.Where(d => d.Severity == DiagnosticSeverity.Error && d.Id != "CS8795").ToList();
        if (errors.Any())
        {
            throw new InvalidOperationException("Test Compilation Failed: " + string.Join(", ", errors.Select(d => d.ToString())));
        }

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGenerators(compilation);

        var runResult = driver.GetRunResult();

        var output = SnapshotNormalizer.NormalizeOutput(runResult.Diagnostics, runResult.GeneratedTrees);

        string category = System.IO.Path.GetFileNameWithoutExtension(filePath).Replace("MapperGeneratorTests", "").Trim('.');
        string dir = string.IsNullOrEmpty(category) ? "../Snapshots/Core" : $"../Snapshots/{category}";

        await Verifier.Verify(output, sourceFile: filePath).UseDirectory(dir).UseMethodName(testName);
    }
}
