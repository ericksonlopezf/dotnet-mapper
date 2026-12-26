// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace EricksonLopez.Mapper.IntegrationTests;

public sealed class DocumentationSnippetTests
{
    private static readonly Regex CSharpFenceRegex = new(
        @"```csharp\s*\r?\n(?<code>[\s\S]*?)```",
        RegexOptions.Compiled);

    private static readonly Regex RuleIdHeadingRegex = new(
        @"^#\s+(?<id>ELM\d{3})\b",
        RegexOptions.Compiled | RegexOptions.Multiline);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "EricksonLopez.Mapper.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root containing EricksonLopez.Mapper.slnx.");
    }

    private static string ResolveProjectDll(string root, string projectName, string tfm)
    {
        string preferredConfig =
#if DEBUG
            "Debug";
#else
            "Release";
#endif
        string altConfig = preferredConfig == "Release" ? "Debug" : "Release";

        string preferred = Path.Combine(root, "src", projectName, "bin", preferredConfig, tfm, $"{projectName}.dll");
        if (File.Exists(preferred))
        {
            return preferred;
        }

        string fallback = Path.Combine(root, "src", projectName, "bin", altConfig, tfm, $"{projectName}.dll");
        if (File.Exists(fallback))
        {
            return fallback;
        }

        throw new FileNotFoundException($"Could not locate {projectName}.dll for {tfm}.", preferred);
    }

    private static IIncrementalGenerator CreateMapperGenerator(string root)
    {
        string genPath = ResolveProjectDll(root, "EricksonLopez.Mapper.Generator", "netstandard2.0");
        var genAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(genPath);
        var genType = genAsm.GetType("EricksonLopez.Mapper.Generator.MapperGenerator")!;
        return (IIncrementalGenerator)Activator.CreateInstance(genType)!;
    }

    private static DiagnosticAnalyzer CreateMapperAnalyzer(string root)
    {
        string analyzerPath = ResolveProjectDll(root, "EricksonLopez.Mapper.Analyzers", "netstandard2.0");
        var analyzerAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(analyzerPath);
        var analyzerType = analyzerAsm.GetType("EricksonLopez.Mapper.Analyzers.MapperAnalyzer")!;
        return (DiagnosticAnalyzer)Activator.CreateInstance(analyzerType)!;
    }

    private static string CurrentTfmFolder() => "net10.0";

    private static ImmutableArray<MetadataReference> BuildMetadataReferences(string root)
    {
        var refs = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (string path in tpa.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    refs.TryAdd(Path.GetFileName(path), MetadataReference.CreateFromFile(path));
                }
            }
        }

        foreach (var asmName in new[]
        {
            typeof(MapperAttribute).Assembly.GetName().Name!,
            typeof(IServiceCollection).Assembly.GetName().Name!,
            typeof(ServiceCollectionDescriptorExtensions).Assembly.GetName().Name!,
            typeof(ServiceCollection).Assembly.GetName().Name!
        })
        {
            string dllPath = Path.Combine(AppContext.BaseDirectory, $"{asmName}.dll");
            if (File.Exists(dllPath))
            {
                refs[$"{asmName}.dll"] = MetadataReference.CreateFromFile(dllPath);
            }
        }

        // Add satellite packages and their NuGet dependencies if built in src/*/bin
        string tfm = CurrentTfmFolder();
        string[] satelliteProjects =
        {
            "EricksonLopez.Mapper.DomainPrimitives",
            "EricksonLopez.Mapper.Result",
            "EricksonLopez.Mapper.Mapster"
        };

        foreach (string sat in satelliteProjects)
        {
            foreach (string cfg in new[] { "Release", "Debug" })
            {
                string dir = Path.Combine(root, "src", sat, "bin", cfg, tfm);
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                foreach (string dll in Directory.GetFiles(dir, "*.dll"))
                {
                    refs.TryAdd(Path.GetFileName(dll), MetadataReference.CreateFromFile(dll));
                }

                break;
            }
        }

        // Also check NuGet cache for satellite third-party dependencies (DomainPrimitives.Abstractions, Result, Mapster)
        string nugetPackages = Environment.GetEnvironmentVariable("NUGET_PACKAGES")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

        TryAddNuGetDll(refs, nugetPackages, "ericksonlopez.domainprimitives.abstractions", "lib/net10.0/EricksonLopez.DomainPrimitives.Abstractions.dll");
        TryAddNuGetDll(refs, nugetPackages, "ericksonlopez.result", "lib/net10.0/EricksonLopez.Result.dll");
        TryAddNuGetDll(refs, nugetPackages, "mapster", "lib/net10.0/Mapster.dll");
        TryAddNuGetDll(refs, nugetPackages, "mapster.core", "lib/netstandard2.0/Mapster.Core.dll");
        TryAddNuGetDll(refs, nugetPackages, "mapster.async", "lib/net10.0/Mapster.Async.dll");

        return refs.Values.ToImmutableArray();
    }

    private static void TryAddNuGetDll(
        Dictionary<string, MetadataReference> refs,
        string nugetRoot,
        string packageId,
        string relativeLibPath)
    {
        string pkgDir = Path.Combine(nugetRoot, packageId);
        if (!Directory.Exists(pkgDir))
        {
            return;
        }

        foreach (string versionDir in Directory.GetDirectories(pkgDir)
            .OrderByDescending(d => Version.TryParse(Path.GetFileName(d), out var v) ? v : new Version(0, 0)))
        {
            string candidate = Path.Combine(versionDir, relativeLibPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                refs.TryAdd(Path.GetFileName(candidate), MetadataReference.CreateFromFile(candidate));
                return;
            }
        }
    }

    private static async Task<IReadOnlyList<Diagnostic>> CompileSnippetAsync(
        string snippetName,
        IReadOnlyList<string> sources,
        ImmutableArray<MetadataReference> refs,
        IIncrementalGenerator generator,
        DiagnosticAnalyzer analyzer)
    {
        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
        var syntaxTrees = sources
            .Select((src, idx) => CSharpSyntaxTree.ParseText(src, parseOptions, path: $"{snippetName}_{idx + 1}.cs"))
            .ToArray();

        var compilation = CSharpCompilation.Create(
            assemblyName: $"DocSnippet_{snippetName}",
            syntaxTrees: syntaxTrees,
            references: refs,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new[] { generator.AsSourceGenerator() }, parseOptions: parseOptions);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);

        var compilationWithAnalyzers = outputCompilation.WithAnalyzers(ImmutableArray.Create(analyzer));
        var analyzerDiagnostics = await compilationWithAnalyzers.GetAnalyzerDiagnosticsAsync();

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);

        return genDiagnostics
            .Concat(analyzerDiagnostics)
            .Concat(emitResult.Diagnostics)
            .ToList();
    }

    private static IReadOnlyList<(string Name, string Code)> ExtractSelfContainedBlocks(string markdownPath, string prefix)
    {
        string content = File.ReadAllText(markdownPath);
        var matches = CSharpFenceRegex.Matches(content);
        var results = new List<(string Name, string Code)>();

        for (int i = 0; i < matches.Count; i++)
        {
            string code = matches[i].Groups["code"].Value.Trim();
            if (!IsSelfContainedSnippet(markdownPath, code))
            {
                continue;
            }

            results.Add(($"{prefix}_Block{i + 1}", code));
        }

        return results;
    }

    private static bool IsSelfContainedSnippet(string markdownPath, string code)
    {
        // All "### Full Code" style blocks in cookbook.md that declare types/attributes
        bool isCookbook = markdownPath.EndsWith("cookbook.md", StringComparison.OrdinalIgnoreCase);

        // Exclude non-compilable illustrative snippets (e.g., snippet fragments using builder/repository/DbContext/IRequestHandler/etc.)
        if (code.Contains("builder.Services", StringComparison.Ordinal) ||
            code.Contains("WebApplication.", StringComparison.Ordinal) ||
            code.Contains("IRequestHandler<", StringComparison.Ordinal) ||
            code.Contains("MyDbContext", StringComparison.Ordinal) ||
            code.Contains("app.MapPost", StringComparison.Ordinal) ||
            code.Contains("orderService.", StringComparison.Ordinal) ||
            code.Contains("_repository.", StringComparison.Ordinal) ||
            code.Contains("repository.", StringComparison.Ordinal) ||
            code.Contains("CreateOrderRequest", StringComparison.Ordinal) && !code.Contains("record CreateOrderRequest", StringComparison.Ordinal) ||
            code.Contains("OrderPersistenceModel", StringComparison.Ordinal) ||
            code.Contains("RawSensorReading", StringComparison.Ordinal) ||
            code.Contains("AwesomeAssertions", StringComparison.Ordinal) ||
            code.Contains("Profile", StringComparison.Ordinal) && code.Contains("CreateMap<", StringComparison.Ordinal) ||
            code.Contains("// Before:", StringComparison.Ordinal) ||
            code.Contains("// 1. For List<T>", StringComparison.Ordinal))
        {
            return false;
        }

        // Ignore small 1-6 line illustrative usage fragments without type/assembly declarations
        bool hasTypeOrAssemblyDecl =
            code.Contains("class ", StringComparison.Ordinal) ||
            code.Contains("record ", StringComparison.Ordinal) ||
            code.Contains("struct ", StringComparison.Ordinal) ||
            code.Contains("interface ", StringComparison.Ordinal) ||
            code.Contains("[assembly:", StringComparison.Ordinal);

        if (!hasTypeOrAssemblyDecl)
        {
            return false;
        }

        // In cookbook.md, skip illustrative generated-code preview blocks (inside ### Explanation) that don't have [Mapper] or `using`
        if (isCookbook && !code.Contains("using ", StringComparison.Ordinal))
        {
            return false;
        }

        // Must reference EricksonLopez.Mapper
        return code.Contains("using EricksonLopez.Mapper", StringComparison.Ordinal);
    }

    [Fact]
    public async Task DocumentationSnippets_AcrossReadmeAndCookbook_CompileWithZeroErrors()
    {
        string root = FindRepoRoot();
        var refs = BuildMetadataReferences(root);
        var generator = CreateMapperGenerator(root);
        var analyzer = CreateMapperAnalyzer(root);

        var snippetBatches = new List<(string Name, IReadOnlyList<string> Sources)>();
        foreach (var (name, code) in ExtractSelfContainedBlocks(Path.Combine(root, "README.md"), "README"))
        {
            snippetBatches.Add((name, new[] { code }));
        }
        foreach (var (name, code) in ExtractSelfContainedBlocks(Path.Combine(root, "docs", "cookbook.md"), "Cookbook"))
        {
            snippetBatches.Add((name, new[] { code }));
        }
        foreach (var (name, code) in ExtractSelfContainedBlocks(Path.Combine(root, "docs", "quickstart.md"), "QuickStart"))
        {
            snippetBatches.Add((name, new[] { code }));
        }

        // Getting Started splits models (block 1) and mapper (block 2) across two blocks
        string gettingStartedPath = Path.Combine(root, "docs", "getting-started.md");
        var gsMatches = CSharpFenceRegex.Matches(File.ReadAllText(gettingStartedPath));
        if (gsMatches.Count >= 2)
        {
            snippetBatches.Add(("GettingStarted_FirstMapper", new[]
            {
                "using System;\n" + gsMatches[0].Groups["code"].Value.Trim(),
                gsMatches[1].Groups["code"].Value.Trim()
            }));
        }

        snippetBatches.Count.Should().BeGreaterThanOrEqualTo(30,
            "README, Cookbook, QuickStart, and Getting Started must contain at least 30 self-contained compilable snippets");

        var failures = new StringBuilder();
        foreach (var (name, sources) in snippetBatches)
        {
            var diagnostics = await CompileSnippetAsync(name, sources, refs, generator, analyzer);
            var errors = diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            if (errors.Count > 0)
            {
                failures.AppendLine($"=== {name} failed with {errors.Count} error(s) ===");
                foreach (var err in errors)
                {
                    failures.AppendLine($"  {err.Id}: {err.GetMessage()} ({err.Location.GetLineSpan()})");
                }
            }
        }

        failures.Length.Should().Be(0, failures.ToString());
    }

    [Fact]
    public void DiagnosticRuleDocs_ComparedAgainstGeneratorAndAnalyzerDescriptors_HaveExactOneToOneParity()
    {
        string root = FindRepoRoot();

        // 1. Collect all active descriptors from Generator (DiagnosticDescriptors) and Analyzers (MapperAnalyzer)
        string genPath = ResolveProjectDll(root, "EricksonLopez.Mapper.Generator", "netstandard2.0");
        var genAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(genPath);
        var descriptorsType = genAsm.GetType("EricksonLopez.Mapper.Generator.DiagnosticDescriptors")!;

        var activeIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var field in descriptorsType.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is DiagnosticDescriptor descriptor)
            {
                activeIds.Add(descriptor.Id);
            }
        }

        var analyzer = CreateMapperAnalyzer(root);
        foreach (var descriptor in analyzer.SupportedDiagnostics)
        {
            activeIds.Add(descriptor.Id);
        }

        activeIds.Should().NotBeEmpty();

        // 2. Collect all docs/rules/elm*.md files
        string rulesDir = Path.Combine(root, "docs", "rules");
        var ruleFiles = Directory.GetFiles(rulesDir, "elm*.md", SearchOption.TopDirectoryOnly);
        var documentedIds = new SortedSet<string>(StringComparer.Ordinal);

        foreach (string file in ruleFiles)
        {
            string content = File.ReadAllText(file);
            var match = RuleIdHeadingRegex.Match(content);
            match.Success.Should().BeTrue($"rule file '{Path.GetFileName(file)}' must start with '# ELMxxx: ...' heading");
            string id = match.Groups["id"].Value;
            Path.GetFileNameWithoutExtension(file).Should().Be(id.ToLowerInvariant(),
                $"rule filename must match rule ID '{id}' in lowercase kebab-case");
            documentedIds.Add(id);
        }

        // 3. Assert 1:1 parity
        var missingDocs = activeIds.Except(documentedIds).ToList();
        var orphanDocs = documentedIds.Except(activeIds).ToList();

        missingDocs.Should().BeEmpty($"missing rule documentation in docs/rules/ for: {string.Join(", ", missingDocs)}");
        orphanDocs.Should().BeEmpty($"orphan rule documentation in docs/rules/ with no active descriptor: {string.Join(", ", orphanDocs)}");

        // 4. Verify docs/rules/index.md documents retired ELM019-ELM024 and all active rules
        string indexPath = Path.Combine(rulesDir, "index.md");
        File.Exists(indexPath).Should().BeTrue("docs/rules/index.md must exist");
        string indexContent = File.ReadAllText(indexPath);
        foreach (string id in activeIds)
        {
            indexContent.Should().Contain(id);
        }
        indexContent.Should().Contain("ELM019");
        indexContent.Should().Contain("ELM024");
    }
}
