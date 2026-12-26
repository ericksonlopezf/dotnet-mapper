// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class GeneratorCodeFixIntegrationTests
{
    private static async Task<(Document Document, ImmutableArray<Diagnostic> Diagnostics, Compilation OutputCompilation)> RunRealGeneratorOnWorkspaceAsync(string source)
    {
        var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();

        var coreRefs = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Console).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location),
            MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Collections").Location)
        };

        var solution = workspace.CurrentSolution
            .AddProject(projectId, "RealGenProject", "RealGenProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithProjectMetadataReferences(projectId, coreRefs);

        var docId = DocumentId.CreateNewId(projectId);
        solution = solution.AddDocument(docId, "Mapper.cs", SourceText.From(source));

        var document = solution.GetDocument(docId)!;
        var compilation = (await document.Project.GetCompilationAsync())!;

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);

        return (document, diagnostics, outputCompilation);
    }

    private static async Task<List<CodeAction>> RegisterFixesForRealDiagnosticAsync(CodeFixProvider provider, Document document, Diagnostic diagnostic)
    {
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(
            document,
            diagnostic,
            (action, _) => actions.Add(action),
            CancellationToken.None);

        await provider.RegisterCodeFixesAsync(context);
        return actions;
    }

    [Fact]
    public void ANA_001_RoslynCompilerVersion_IsAlignedAt5_9_0()
    {
        var roslynVersion = typeof(CSharpCompilation).Assembly.GetName().Version!;
        roslynVersion.Major.Should().Be(5);
        roslynVersion.Minor.Should().Be(9);
    }

    [Fact]
    public async Task FIX_001_PragmaWarningDisableELM016_SuppressesRealGeneratorDiagnostic()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public enum Status { Active, Inactive }
public class Source { public string StatusText { get; set; } = string.Empty; }
public class Dest { public Status Status { get; set; } }

[Mapper]
public partial class StatusMapper
{
    [MapProperty(""StatusText"", ""Status"")]
#pragma warning disable ELM016
    public partial Dest Map(Source source);
#pragma warning restore ELM016
}
";
        var (_, generatorDiagnostics, outputCompilation) = await RunRealGeneratorOnWorkspaceAsync(source);

        // The generator reports ELM016 mapped into the user source span; C# #pragma suppresses it in compilation diagnostics
        var allCompDiagnostics = outputCompilation.GetDiagnostics();
        allCompDiagnostics.Where(d => d.Id == "ELM016" && !d.IsSuppressed).Should().BeEmpty();
        generatorDiagnostics.Where(d => d.Id == "ELM016").Should().AllSatisfy(d =>
        {
            d.Location.IsInSource.Should().BeTrue();
            d.Location.SourceSpan.Length.Should().BeGreaterThan(0);
        });
    }

    [Fact]
    public async Task FIX_001_AllFiveGeneratorCoupledCodeFixProviders_RegisterValidCodeActionsAgainstRealGeneratorDiagnostics()
    {
        // 1 & 2: ELM001 -> MapIgnoreCodeFixProvider & MapPropertyCodeFixProvider
        string elm001Source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src1 { public int Id { get; set; } public string SourceUnmappedTarget { get; set; } = string.Empty; }
public class Dst1 { public int Id { get; set; } public string UnmappedTarget { get; set; } = string.Empty; }
[Mapper]
public partial class Mapper1
{
    public partial Dst1 Map(Src1 source);
}
";
        var (doc1, diags1, _) = await RunRealGeneratorOnWorkspaceAsync(elm001Source);
        var elm001 = diags1.Should().Contain(d => d.Id == "ELM001").Subject;
        elm001.Location.IsInSource.Should().BeTrue();
        elm001.Location.SourceSpan.Length.Should().BeGreaterThan(0);

        var ignoreFixes = await RegisterFixesForRealDiagnosticAsync(new MapIgnoreCodeFixProvider(), doc1, elm001);
        ignoreFixes.Should().NotBeEmpty();

        var propFixes = await RegisterFixesForRealDiagnosticAsync(new MapPropertyCodeFixProvider(), doc1, elm001);
        propFixes.Should().NotBeEmpty();

        // 3: ELM003 -> AddPartialMappingMethodCodeFixProvider
        string elm003Source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class SubSrc { public int X { get; set; } }
public class SubDst { public int X { get; set; } }
public class Src3 { public SubSrc Sub { get; set; } = new(); }
public class Dst3 { public SubDst Sub { get; set; } = new(); }
[Mapper]
public partial class Mapper3
{
    public partial Dst3 Map(Src3 source);
}
";
        var (doc3, diags3, _) = await RunRealGeneratorOnWorkspaceAsync(elm003Source);
        var elm003 = diags3.Should().Contain(d => d.Id == "ELM003").Subject;
        elm003.Location.IsInSource.Should().BeTrue();
        elm003.Location.SourceSpan.Length.Should().BeGreaterThan(0);

        var addMethodFixes = await RegisterFixesForRealDiagnosticAsync(new AddPartialMappingMethodCodeFixProvider(), doc3, elm003);
        addMethodFixes.Should().NotBeEmpty();

        // 4: ELM004 -> MapNullFallbackCodeFixProvider
        string elm004Source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src4 { public string? Name { get; set; } }
public class Dst4 { public string Name { get; set; } = string.Empty; }
[Mapper]
public partial class Mapper4
{
    public partial Dst4 Map(Src4 source);
}
";
        var (doc4, diags4, _) = await RunRealGeneratorOnWorkspaceAsync(elm004Source);
        var elm004 = diags4.Should().Contain(d => d.Id == "ELM004").Subject;
        elm004.Location.IsInSource.Should().BeTrue();
        elm004.Location.SourceSpan.Length.Should().BeGreaterThan(0);

        var fallbackFixes = await RegisterFixesForRealDiagnosticAsync(new MapNullFallbackCodeFixProvider(), doc4, elm004);
        fallbackFixes.Should().NotBeEmpty();

        // 5: ELM007 -> MapFactoryCodeFixProvider
        string elm007Source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src7 { public int Id { get; set; } public string Name { get; set; } = string.Empty; }
public class Dst7
{
    public Dst7(int id, string name) { }
    public Dst7(string name, int id) { }
    public static Dst7 Create(int id, string name) => new(id, name);
}
[Mapper]
public partial class Mapper7
{
    public partial Dst7 Map(Src7 source);
}
";
        var (doc7, diags7, _) = await RunRealGeneratorOnWorkspaceAsync(elm007Source);
        var elm007 = diags7.Should().Contain(d => d.Id == "ELM007").Subject;
        elm007.Location.IsInSource.Should().BeTrue();
        elm007.Location.SourceSpan.Length.Should().BeGreaterThan(0);

        var factoryFixes = await RegisterFixesForRealDiagnosticAsync(new MapFactoryCodeFixProvider(), doc7, elm007);
        factoryFixes.Should().NotBeEmpty();
    }

    [Fact]
    public async Task MakePartialCodeFixProvider_WhenClassImplementsInterfaces_PreservesBaseList()
    {
        var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public interface IMyMapper { }
[Mapper]
public class MyMapper : IMyMapper
{
}
";
        var docId = DocumentId.CreateNewId(projectId);
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "FixTest", "FixTest", LanguageNames.CSharp)
            .AddDocument(docId, "MyMapper.cs", SourceText.From(source));
        var document = solution.GetDocument(docId)!;

        var root = await document.GetSyntaxRootAsync();
        var classDecl = root!.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>().First();
        var diag = Diagnostic.Create(
            new DiagnosticDescriptor("ELM012", "Not partial", "Type '{0}' must be partial", "EricksonLopez.Mapper", DiagnosticSeverity.Error, true),
            classDecl.Identifier.GetLocation(),
            "MyMapper");

        var actions = await RegisterFixesForRealDiagnosticAsync(new MakePartialCodeFixProvider(), document, diag);
        actions.Should().ContainSingle();

        var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
        var applyOp = ops.OfType<ApplyChangesOperation>().Single();
        var updatedDoc = applyOp.ChangedSolution.GetDocument(document.Id)!;
        var updatedText = (await updatedDoc.GetTextAsync()).ToString();

        updatedText.Should().Contain("public partial class MyMapper : IMyMapper");
    }

    [Fact]
    public async Task FIX_002_AllSixCodeFixProviders_ApplyCleanlyAndCompileZeroErrors()
    {
        // 1. AddPartialMappingMethodCodeFixProvider on static partial class
        string staticSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class SubSrc { public int X { get; set; } }
public class SubDst { public int X { get; set; } }
public class Src { public SubSrc Sub { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }
[Mapper]
public static partial class StaticMapper
{
    public static partial Dst Map(Src source);
}
";
        var (staticActions, staticUpdated, staticErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new AddPartialMappingMethodCodeFixProvider(),
            staticSrc,
            "ELM003");
        staticActions.Should().ContainSingle();
        staticUpdated.Should().Contain("public static partial SubDst MapSubDst(SubSrc source);");
        staticErrors.Should().BeEmpty();

        // 2. MapNullFallbackCodeFixProvider: safe literal (no default!)
        string nullFallbackSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public string? Name { get; set; } }
public class Dst { public string Name { get; set; } = string.Empty; }
[Mapper]
public partial class NullFallbackMapper
{
    public partial Dst Map(Src source);
}
";
        var (nfActions, nfUpdated, nfErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapNullFallbackCodeFixProvider(),
            nullFallbackSrc,
            "ELM004");
        nfActions.Should().ContainSingle();
        nfUpdated.Should().Contain("[MapNullFallback(\"Name\", \"string.Empty\")]");
        nfUpdated.Should().NotContain("default!");
        nfErrors.Should().BeEmpty();

        // 3. MapPropertyCodeFixProvider: real source property
        string propSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int SourceTotal { get; set; } }
public class Dst { public int Total { get; set; } }
[Mapper]
public partial class PropMapper
{
    public partial Dst Map(Src source);
}
";
        var (propActions, propUpdated, propErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapPropertyCodeFixProvider(),
            propSrc,
            "ELM001");
        propActions.Should().ContainSingle();
        propUpdated.Should().Contain("[MapProperty(\"SourceTotal\", \"Total\")]");
        propErrors.Should().BeEmpty();

        // 4. MapFactoryCodeFixProvider: real factory method
        string factorySrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } public string Name { get; set; } = string.Empty; }
public class Dst
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Dst(int id, string name) { Id = id; Name = name; }
    public Dst(string name, int id) { Id = id; Name = name; }
    public static Dst Create(int id, string name) => new Dst(id, name);
}
[Mapper]
public partial class FactoryMapper
{
    public partial Dst Map(Src source);
}
";
        var (factoryActions, factoryUpdated, factoryErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapFactoryCodeFixProvider(),
            factorySrc,
            "ELM007");
        factoryActions.Should().ContainSingle();
        factoryUpdated.Should().Contain("[MapFactory(\"Create\")]");
        factoryErrors.Should().BeEmpty();

        // 5. MakePartialCodeFixProvider on partial record (against real MapperAnalyzer ELM012)
        string recordSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
[Mapper]
public record RecordMapper
{
    public partial Dst Map(Src source);
}
";
        using (var workspace = new AdhocWorkspace())
        {
            var projectId = ProjectId.CreateNewId();
            var solution = workspace.CurrentSolution
                .AddProject(projectId, "RecordProj", "RecordProj", LanguageNames.CSharp)
                .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
                .WithProjectMetadataReferences(projectId, CodeFixTestHelper.StandardReferences);
            var docId = DocumentId.CreateNewId(projectId);
            solution = solution.AddDocument(docId, "RecordMapper.cs", SourceText.From(recordSrc));
            var doc = solution.GetDocument(docId)!;
            var comp = (await doc.Project.GetCompilationAsync())!;
            var compWithAnalyzers = Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzerExtensions.WithAnalyzers(
                comp,
                ImmutableArray.Create<Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer>(new MapperAnalyzer()));
            var analyzerDiags = await compWithAnalyzers.GetAnalyzerDiagnosticsAsync();
            var elm012 = analyzerDiags.Should().Contain(d => d.Id == "ELM012").Subject;
            var makePartialFixes = await RegisterFixesForRealDiagnosticAsync(new MakePartialCodeFixProvider(), doc, elm012);
            makePartialFixes.Should().ContainSingle();
            var ops = await makePartialFixes[0].GetOperationsAsync(CancellationToken.None);
            var applyOp = ops.OfType<ApplyChangesOperation>().Single();
            var fixedDoc = applyOp.ChangedSolution.GetDocument(docId)!;
            var fixedText = (await fixedDoc.GetTextAsync()).ToString();
            fixedText.Should().Contain("public partial record RecordMapper");

            var fixedComp = (await fixedDoc.Project.GetCompilationAsync())!;
            CSharpGeneratorDriver.Create(new MapperGenerator()).RunGeneratorsAndUpdateCompilation(fixedComp, out var finalComp, out var postGenDiags);
            finalComp.GetDiagnostics().Concat(postGenDiags).Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        }

        // 6. MapIgnoreCodeFixProvider: guards required properties (no offer on required), offers & compiles cleanly on optional
        string requiredSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public required string RequiredNote { get; set; } }
[Mapper]
public partial class RequiredGuardMapper
{
    public partial Dst Map(Src source);
}
";
        var (reqActions, _, _) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapIgnoreCodeFixProvider(),
            requiredSrc,
            "ELM001",
            applyFirstFix: false);
        reqActions.Should().BeEmpty();

        string optionalSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public string? OptionalNote { get; set; } }
[Mapper]
public partial class OptionalIgnoreMapper
{
    public partial Dst Map(Src source);
}
";
        var (optActions, optUpdated, optErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapIgnoreCodeFixProvider(),
            optionalSrc,
            "ELM001");
        optActions.Should().ContainSingle();
        optUpdated.Should().Contain("[MapIgnore(\"OptionalNote\")]");
        optErrors.Should().BeEmpty();
    }
}
