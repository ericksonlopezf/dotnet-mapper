// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Host;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

/// <summary>
/// High-precision mutation-gate tests targeting surviving branches across <see cref="MapperAnalyzer"/>,
/// <see cref="CodeFixHelpers"/>, and all code fix providers in <see cref="EricksonLopez.Mapper.Analyzers"/>.
/// </summary>
public sealed class AnalyzersMutation95GateTests
{
    private enum LanguageFilterMode
    {
        NullRootThrowsOnCompilation,
        ValidRootNullSemanticModel
    }

    private sealed class FilteringHostServices : HostServices
    {
        private readonly HostWorkspaceServices _templateWorkspaceServices;
        private readonly LanguageFilterMode _mode;

        public FilteringHostServices(HostWorkspaceServices templateWorkspaceServices, LanguageFilterMode mode)
        {
            _templateWorkspaceServices = templateWorkspaceServices;
            _mode = mode;
        }

        public bool Armed { get; set; }

        protected override HostWorkspaceServices CreateWorkspaceServices(Workspace workspace)
            => new FilteringWorkspaceServices(this, workspace, _templateWorkspaceServices, _mode);
    }

    private sealed class FilteringWorkspaceServices : HostWorkspaceServices
    {
        private readonly FilteringHostServices _hostServices;
        private readonly Workspace _workspace;
        private readonly HostWorkspaceServices _inner;
        private readonly LanguageFilterMode _mode;

        public FilteringWorkspaceServices(
            FilteringHostServices hostServices,
            Workspace workspace,
            HostWorkspaceServices inner,
            LanguageFilterMode mode)
        {
            _hostServices = hostServices;
            _workspace = workspace;
            _inner = inner;
            _mode = mode;
        }

        public override HostServices HostServices => _hostServices;

        public override Workspace Workspace => _workspace;

        public override IEnumerable<string> SupportedLanguages => _inner.SupportedLanguages;

        public override bool IsSupported(string languageName) => _inner.IsSupported(languageName);

        public override TWorkspaceService? GetService<TWorkspaceService>() where TWorkspaceService : default
            => _inner.GetService<TWorkspaceService>();

        public override HostLanguageServices GetLanguageServices(string languageName)
            => new FilteringLanguageServices(this, _hostServices, _inner.GetLanguageServices(languageName), _mode);

        public override IEnumerable<TLanguageService> FindLanguageServices<TLanguageService>(MetadataFilter filter)
            => _inner.FindLanguageServices<TLanguageService>(filter);
    }

    private sealed class FilteringLanguageServices : HostLanguageServices
    {
        private readonly HostWorkspaceServices _workspaceServices;
        private readonly FilteringHostServices _hostServices;
        private readonly HostLanguageServices _inner;
        private readonly LanguageFilterMode _mode;

        public FilteringLanguageServices(
            HostWorkspaceServices workspaceServices,
            FilteringHostServices hostServices,
            HostLanguageServices inner,
            LanguageFilterMode mode)
        {
            _workspaceServices = workspaceServices;
            _hostServices = hostServices;
            _inner = inner;
            _mode = mode;
        }

        public override HostWorkspaceServices WorkspaceServices => _workspaceServices;

        public override string Language => _inner.Language;

        public override TLanguageService? GetService<TLanguageService>() where TLanguageService : default
        {
            string serviceName = typeof(TLanguageService).Name;
            if (_mode == LanguageFilterMode.NullRootThrowsOnCompilation)
            {
                if (serviceName == "ISyntaxTreeFactoryService")
                {
                    return default;
                }

                if (_hostServices.Armed &&
                    (serviceName == "ISemanticModelService" || serviceName == "ICompilationFactoryService"))
                {
                    throw new InvalidOperationException("GetSemanticModelAsync should not execute when GetSyntaxRootAsync returns null.");
                }
            }
            else if (_mode == LanguageFilterMode.ValidRootNullSemanticModel)
            {
                if (serviceName == "ICompilationFactoryService")
                {
                    return default;
                }
            }

            return _inner.GetService<TLanguageService>();
        }
    }

    [Fact]
    public void MapperAnalyzer_DescriptorCategories_MatchCanonicalNamespace()
    {
        MapperAnalyzer.UsesReflection.Category.Should().Be("EricksonLopez.Mapper");
        MapperAnalyzer.UsesDynamic.Category.Should().Be("EricksonLopez.Mapper");
        MapperAnalyzer.MustBePartial.Category.Should().Be("EricksonLopez.Mapper");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenSyntaxRootIsNull_ReturnsImmediatelyAcrossAllProviders()
    {
        using var templateWorkspace = new AdhocWorkspace();
        var hostServices = new FilteringHostServices(templateWorkspace.Services, LanguageFilterMode.NullRootThrowsOnCompilation);
        using var customWorkspace = new AdhocWorkspace(hostServices);

        var projectId = ProjectId.CreateNewId();
        var docId = DocumentId.CreateNewId(projectId);
        var solution = customWorkspace.CurrentSolution
            .AddProject(projectId, "NoSyntaxProject", "NoSyntaxProject", LanguageNames.CSharp)
            .AddDocument(docId, "Test.cs", SourceText.From("public class NonPartialMapper { }"));
        var document = solution.GetDocument(docId)!;
        hostServices.Armed = true;

        (await document.GetSyntaxRootAsync()).Should().BeNull();

        var providers = new (CodeFixProvider Provider, string Id)[]
        {
            (new AddPartialMappingMethodCodeFixProvider(), "ELM003"),
            (new MakePartialCodeFixProvider(), "ELM012"),
            (new MapIgnoreCodeFixProvider(), "ELM001"),
            (new MapNullFallbackCodeFixProvider(), "ELM004"),
            (new MapPropertyCodeFixProvider(), "ELM001")
        };

        foreach (var (provider, id) in providers)
        {
            var descriptor = CodeFixTestHelper.CreateDescriptor(id, "Diagnostic '{0}' from '{1}' to '{2}' for member '{3}'");
            var diagnostic = Diagnostic.Create(descriptor, Location.None, "Prop", "Src", "Dst", "Prop");
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (a, _) => actions.Add(a), CancellationToken.None);

            await provider.RegisterCodeFixesAsync(context);

            actions.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenSemanticModelIsNull_ReturnsImmediatelyAcrossAllProviders()
    {
        const string source = @"
namespace TestNamespace;
public class Src { public string Name { get; set; } = string.Empty; }
public class Dst { public string Extra { get; set; } = string.Empty; }
public class NonPartialMapper
{
    public Dst Map(Src s) => new();
}";
        using var templateWorkspace = new AdhocWorkspace();
        var hostServices = new FilteringHostServices(templateWorkspace.Services, LanguageFilterMode.ValidRootNullSemanticModel);
        using var customWorkspace = new AdhocWorkspace(hostServices);

        var projectId = ProjectId.CreateNewId();
        var docId = DocumentId.CreateNewId(projectId);
        var solution = customWorkspace.CurrentSolution
            .AddProject(projectId, "NoSemanticProject", "NoSemanticProject", LanguageNames.CSharp)
            .AddDocument(docId, "Test.cs", SourceText.From(source));
        var document = solution.GetDocument(docId)!;

        var syntaxTree = (await document.GetSyntaxTreeAsync())!;
        (await document.GetSyntaxRootAsync()).Should().NotBeNull();
        (await document.GetSemanticModelAsync()).Should().BeNull();

        int classPos = source.IndexOf("NonPartialMapper", StringComparison.Ordinal);
        int methodPos = source.IndexOf("Map(Src", StringComparison.Ordinal);

        var cases = new (CodeFixProvider Provider, Diagnostic Diagnostic)[]
        {
            (
                new AddPartialMappingMethodCodeFixProvider(),
                Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
                    Location.Create(syntaxTree, new TextSpan(methodPos, 3)),
                    "TestNamespace.Src",
                    "TestNamespace.Dst",
                    "Extra")
            ),
            (
                new MakePartialCodeFixProvider(),
                Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor("ELM012", "Mapper class '{0}' must be declared as partial"),
                    Location.Create(syntaxTree, new TextSpan(classPos, "NonPartialMapper".Length)),
                    "NonPartialMapper")
            ),
            (
                new MapIgnoreCodeFixProvider(),
                Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}'"),
                    Location.Create(syntaxTree, new TextSpan(methodPos, 3)),
                    "Extra")
            ),
            (
                new MapNullFallbackCodeFixProvider(),
                Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch for '{0}'"),
                    Location.Create(syntaxTree, new TextSpan(methodPos, 3)),
                    "Extra")
            ),
            (
                new MapPropertyCodeFixProvider(),
                Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}'"),
                    Location.Create(syntaxTree, new TextSpan(methodPos, 3)),
                    "Name")
            )
        };

        foreach (var (provider, diagnostic) in cases)
        {
            var actions = new List<CodeAction>();
            var context = new CodeFixContext(document, diagnostic, (a, _) => actions.Add(a), CancellationToken.None);

            await provider.RegisterCodeFixesAsync(context);

            actions.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_MismatchedDiagnosticIdOnValidTargetsAndSpanPastDocumentEnd_RegistersNoFixes()
    {
        const string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class ChildSrc { public int Id { get; set; } }
public class ChildDst { public int Id { get; set; } }
public class Src { public string UserName { get; set; } = string.Empty; public ChildSrc Child { get; set; } = new(); }
public class Dst { public string Name { get; set; } = string.Empty; public string Extra { get; set; } = string.Empty; public ChildDst Child { get; set; } = new(); }
[Mapper]
public class TargetMapper
{
    public Dst Map(Src s) => new();
}";
        int classIdx = source.IndexOf("TargetMapper", StringComparison.Ordinal);
        int methodIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);

        // 1. Wrong diagnostic ID on otherwise 100% fixable targets and messages
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new AddPartialMappingMethodCodeFixProvider(),
            source,
            CodeFixTestHelper.CreateDescriptor("ELM999", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(methodIdx, 3),
            "TestNamespace.ChildSrc",
            "TestNamespace.ChildDst",
            "Child")).Should().BeEmpty();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MakePartialCodeFixProvider(),
            source,
            CodeFixTestHelper.CreateDescriptor("ELM999", "Mapper class '{0}' must be declared as partial"),
            new TextSpan(classIdx, "TargetMapper".Length),
            "TargetMapper")).Should().BeEmpty();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapIgnoreCodeFixProvider(),
            source,
            CodeFixTestHelper.CreateDescriptor("ELM999", "Unmapped property '{0}'"),
            new TextSpan(methodIdx, 3),
            "Extra")).Should().BeEmpty();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapPropertyCodeFixProvider(),
            source,
            CodeFixTestHelper.CreateDescriptor("ELM999", "Unmapped property '{0}'"),
            new TextSpan(methodIdx, 3),
            "Name")).Should().BeEmpty();

        // 2. Span starting strictly past root.FullSpan.End so ResolveDiagnosticSpanAsync returns null
        var providersWithIds = new (CodeFixProvider Provider, string Id)[]
        {
            (new AddPartialMappingMethodCodeFixProvider(), "ELM003"),
            (new MakePartialCodeFixProvider(), "ELM012"),
            (new MapIgnoreCodeFixProvider(), "ELM001"),
            (new MapNullFallbackCodeFixProvider(), "ELM004"),
            (new MapPropertyCodeFixProvider(), "ELM001")
        };

        foreach (var (provider, id) in providersWithIds)
        {
            var outOfBoundsActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider,
                source,
                tree => Diagnostic.Create(
                    CodeFixTestHelper.CreateDescriptor(id, "Cannot convert from '{0}' to '{1}' for member '{2}'"),
                    Location.Create(tree, new TextSpan(tree.Length + 25, 2)),
                    "TestNamespace.ChildSrc",
                    "TestNamespace.ChildDst",
                    "Extra"));

            outOfBoundsActions.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task MapIgnoreCodeFixProvider_StructAndRecordStructWithExplicitSetsRequiredParameterlessCtor_AllowsIgnoringRequiredProperty()
    {
        const string source = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;
namespace TestNamespace;

public class Src { public int Id { get; set; } }

public struct StructWithExplicitSetsRequired
{
    public int Id { get; set; }
    public required string Req { get; set; }

    [SetsRequiredMembers]
    public StructWithExplicitSetsRequired()
    {
        Id = 0;
        Req = string.Empty;
    }
}

public record struct DupCtorRecordStruct()
{
    public required string Req { get; set; }

    [SetsRequiredMembers]
    public DupCtorRecordStruct()
    {
        Req = string.Empty;
    }
}

[Mapper]
public partial class StructIgnoreMapper
{
    public partial StructWithExplicitSetsRequired MapStruct(Src s);
    public partial DupCtorRecordStruct MapDupRecordStruct(Src s);
}";
        var provider = new MapIgnoreCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}'");

        int structIdx = source.IndexOf("MapStruct(Src", StringComparison.Ordinal);
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(structIdx, 9), "Req")).Should().ContainSingle();

        int dupIdx = source.IndexOf("MapDupRecordStruct(Src", StringComparison.Ordinal);
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(dupIdx, 18), "Req")).Should().BeEmpty();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_SystemVoidOrNamespaceSpeculativeType_RegistersNoFixes()
    {
        const string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
[Mapper]
public partial class VoidCheckMapper
{
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'");

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "System.Void", "TestNamespace.Dst", "Id")).Should().BeEmpty();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "TestNamespace.Src", "System.Void", "Id")).Should().BeEmpty();

        // "System" binds to INamespaceSymbol so GetSpeculativeTypeInfo(...).Type is null
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "System", "TestNamespace.Dst", "Id")).Should().BeEmpty();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_AliasedTypeGraphTraversalAndMetadataLookup_EnforcesExactDepthsAndFormats()
    {
        const string externalCode = @"
using System.Collections.Generic;
namespace HiddenNs;

public static class Holder
{
    public class TargetDst { }
    public class ParamDirectSrc { }
    public class ReturnOnlyDst { }

    public class Depth4ArrayLeafSrc { }
    public class Depth5ArrayTooDeepSrc { }
    public class Depth5GenericTooDeepSrc { }
    public class NullableDepth4RefLeafSrc { }

    public class NullableStructPropSrc { }
    public struct NullableStructWrapper
    {
        public NullableStructPropSrc Inner { get; set; }
    }

    public class Tuple8Depth4LeafSrc { }
    public class Tuple8TooDeepPropSrc { }
    public class Tuple8Wrapper
    {
        public Tuple8TooDeepPropSrc TooDeep { get; set; } = new();
    }

    public class Depth4PropTooDeepSrc { }
    public class PropL3 { public Depth4PropTooDeepSrc Leaf { get; set; } = new(); }
    public class PropL2
    {
        public PropL3 NextProp { get; set; } = new();
        public Depth4ArrayLeafSrc[] ArrDepth3 { get; set; } = [];
        public NullableDepth4RefLeafSrc?[] NullableArrDepth3 { get; set; } = [];
        public Depth5ArrayTooDeepSrc[][] DeepArr { get; set; } = [];
        public List<List<Depth5GenericTooDeepSrc>> DeepGeneric { get; set; } = new();
        public (int, int, int, int, int, int, int, Tuple8Depth4LeafSrc) Tuple8AtDepth3 { get; set; }
    }
    public class PropL1
    {
        public PropL2 NextProp { get; set; } = new();
        public NullableStructWrapper? NullableWrapperAtDepth2 { get; set; }
        public (int, int, int, int, int, int, int, Tuple8Wrapper) Tuple8AtDepth2 { get; set; }
    }

    public class Depth4FieldTooDeepSrc { }
    public class FieldL3 { public Depth4FieldTooDeepSrc LeafField = new(); }
    public class FieldL2 { public FieldL3 NextField = new(); }
    public class FieldL1 { public FieldL2 NextField = new(); }

    public class Depth4CtorTooDeepSrc { }
    public class CtorL3 { public CtorL3(Depth4CtorTooDeepSrc p) { } }
    public class CtorL2 { public CtorL2(CtorL3 p) { } }
    public class CtorL1 { public CtorL1(CtorL2 p) { } }
}";

        var extTree = CSharpSyntaxTree.ParseText(externalCode);
        var extCompilation = CSharpCompilation.Create(
            "HiddenExternalAssembly",
            new[] { extTree },
            CodeFixTestHelper.StandardReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        using var peStream = new MemoryStream();
        var emitResult = extCompilation.Emit(peStream);
        emitResult.Success.Should().BeTrue();
        var aliasedRef = MetadataReference.CreateFromImage(
            peStream.ToArray(),
            new MetadataReferenceProperties(aliases: ImmutableArray.Create("Ext")));

        const string bridgeModelsCode = @"
extern alias Ext;
namespace TestNamespace;

public class BridgeSrc
{
    public Ext::HiddenNs.Holder.ParamDirectSrc Direct { get; set; } = new();
    public Ext::HiddenNs.Holder.PropL1 PropRoot { get; set; } = new();
    public Ext::HiddenNs.Holder.FieldL1 FieldRoot = new();
    public BridgeSrc(Ext::HiddenNs.Holder.CtorL1 ctorRoot) { }
}

public class BridgeDst
{
    public Ext::HiddenNs.Holder.ReturnOnlyDst RetLeaf { get; set; } = new();
    public Ext::HiddenNs.Holder.TargetDst Target { get; set; } = new();
}

public class OuterMeta
{
    public class MetaNestedSrc { }
    public class MetaNestedDst { }
}";

        const string mapperCode = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

[Mapper]
public partial class GraphMapper
{
    public partial BridgeDst Map(BridgeSrc src);
}";

        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var bridgeDocId = DocumentId.CreateNewId(projectId);
        var mapperDocId = DocumentId.CreateNewId(projectId);

        var solution = workspace.CurrentSolution
            .AddProject(projectId, "GraphTestProject", "GraphTestProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(
                projectId,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithProjectMetadataReferences(projectId, CodeFixTestHelper.StandardReferences.Add(aliasedRef))
            .AddDocument(bridgeDocId, "BridgeModels.cs", SourceText.From(bridgeModelsCode))
            .AddDocument(mapperDocId, "Mapper.cs", SourceText.From(mapperCode));

        var mapperDoc = solution.GetDocument(mapperDocId)!;
        var mapperTree = (await mapperDoc.GetSyntaxTreeAsync())!;
        int mapIdx = mapperCode.IndexOf("Map(BridgeSrc", StringComparison.Ordinal);
        var span = new TextSpan(mapIdx, 3);
        var desc = CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'");
        var provider = new AddPartialMappingMethodCodeFixProvider();

        async Task<List<CodeAction>> RunAsync(string srcType, string dstType)
        {
            var diag = Diagnostic.Create(desc, Location.Create(mapperTree, span), srcType, dstType, "Target");
            var list = new List<CodeAction>();
            var ctx = new CodeFixContext(mapperDoc, diag, (a, _) => list.Add(a), CancellationToken.None);
            await provider.RegisterCodeFixesAsync(ctx);
            return list;
        }

        // 1. ReturnType root enqueue (L181)
        (await RunAsync("HiddenNs.Holder.ParamDirectSrc", "HiddenNs.Holder.ReturnOnlyDst")).Should().ContainSingle();

        // 2. MatchesDisplayName FullyQualifiedFormat ("global::...") and nullable unannotated format at depth 4 (L282 x2)
        (await RunAsync("global::HiddenNs.Holder.ParamDirectSrc", "global::HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.NullableDepth4RefLeafSrc", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();

        // 3. Depth 4 array element found vs Depth 5 array & generic elements excluded (L191, L193, L204, L210)
        (await RunAsync("HiddenNs.Holder.Depth4ArrayLeafSrc", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.Depth5ArrayTooDeepSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();
        (await RunAsync("HiddenNs.Holder.Depth5GenericTooDeepSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();

        // 4. Nullable<T> struct unwrapped at same depth=2 so its property at depth=3 is discovered (L197, L199)
        (await RunAsync("HiddenNs.Holder.NullableStructPropSrc", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();

        // 5. 8-element ValueTuple TRest element discovered directly at depth+1, and depth+1 enforced (L217 x2)
        (await RunAsync("HiddenNs.Holder.Tuple8Depth4LeafSrc", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.Tuple8TooDeepPropSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();

        // 6. Property, field, and constructor-parameter depth < 3 limits enforced (L221 x2, L227, L231, L239)
        (await RunAsync("HiddenNs.Holder.PropL3", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.Depth4PropTooDeepSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();

        (await RunAsync("HiddenNs.Holder.FieldL3", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.Depth4FieldTooDeepSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();

        (await RunAsync("HiddenNs.Holder.CtorL3", "HiddenNs.Holder.TargetDst")).Should().ContainSingle();
        (await RunAsync("HiddenNs.Holder.Depth4CtorTooDeepSrc", "HiddenNs.Holder.TargetDst")).Should().BeEmpty();

        // 7. CLR metadata '+' nested type fallback when neither BFS nor C# ParseTypeName matches (L249)
        (await RunAsync("TestNamespace.OuterMeta+MetaNestedSrc", "TestNamespace.OuterMeta+MetaNestedDst")).Should().ContainSingle();
    }

    [Fact]
    public void AddPartialMappingMethodCodeFixProvider_ExtractTypesBuildMethodNameAndSanitizeIdentifier_EnforcesContracts()
    {
        // fromIdx == +1 must succeed; missing 'from' or missing 'to' must return null (L339, L346)
        var atPlusOne = AddPartialMappingMethodCodeFixProvider.ExtractTypes("Xfrom 'Alpha' to 'Beta' for member 'Item'");
        atPlusOne.Should().NotBeNull();
        atPlusOne!.Value.sourceType.Should().Be("Alpha");
        atPlusOne.Value.destType.Should().Be("Beta");
        atPlusOne.Value.memberName.Should().Be("Item");

        AddPartialMappingMethodCodeFixProvider.ExtractTypes("Missing origin to 'Beta' for member 'Item'").Should().BeNull();
        AddPartialMappingMethodCodeFixProvider.ExtractTypes("Cannot convert from 'Alpha' without target for member 'Item'").Should().BeNull();

        // Invalid C# identifier fallback in BuildMethodName (L375 x2)
        var compilation = CSharpCompilation.Create("ErrorSymTest");
        var invalidErrorType = compilation.CreateErrorTypeSymbol(container: null, name: "Invalid-Identifier!", arity: 0);
        AddPartialMappingMethodCodeFixProvider.BuildMethodName(invalidErrorType).Should().Be("MapValue");

        // SanitizeIdentifier comma without space, dot vs whitespace, all-punctuation fallback, leading digit prefix (L488, L490, L502, L503)
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("Dict<string,int>").Should().Be("DictOfStringAndInt");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("my.nested.dto").Should().Be("MyNestedDto");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("unsigned int").Should().Be("UnsignedInt");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("...").Should().Be("Value");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("9lives.dto").Should().Be("_9livesDto");
    }

    [Fact]
    public async Task CodeFixHelpers_ResolveDiagnosticSpanExtractQuotedAndGetReadableProperties_EnforcesExactBoundaries()
    {
        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var docId = DocumentId.CreateNewId(projectId);
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "HelpersProject", "HelpersProject", LanguageNames.CSharp)
            .AddDocument(docId, "Test.cs", SourceText.From("line0\nline1\n"));
        var doc = solution.GetDocument(docId)!;
        var root = (await doc.GetSyntaxRootAsync())!;
        var text = await doc.GetTextAsync();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Msg");

        // Exact Start.Character == SpanIncludingLineBreak.Length must resolve to non-zero TextSpan(line0Len, 0) (L35)
        int line0Len = text.Lines[0].SpanIncludingLineBreak.Length;
        var exactCharDiag = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(0, line0Len), new LinePosition(0, line0Len))));
        var resolvedExact = await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, exactCharDiag, CancellationToken.None);
        resolvedExact.Should().Be(new TextSpan(line0Len, 0));

        // Span starting strictly past root.FullSpan.End must return null (L43, L44)
        var pastEndDiag = Diagnostic.Create(desc, Location.Create(root.SyntaxTree, new TextSpan(root.FullSpan.End + 5, 1)));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, pastEndDiag, CancellationToken.None)).Should().BeNull();

        // Whitespace-only quoted string must return null (L60)
        CodeFixHelpers.ExtractFirstQuotedString("Property '   ' is unmapped").Should().BeNull();
        CodeFixHelpers.ExtractFirstQuotedString("Property '' is unmapped").Should().BeNull();
        CodeFixHelpers.ExtractFirstQuotedString("Property 'Code' is unmapped").Should().Be("Code");

        // GetReadableProperties with withinSymbol: null on a record must exclude EqualityContract (L154)
        const string recordCode = "namespace TestNamespace; public record SampleRecord(int Id, string Title);";
        var recordTree = CSharpSyntaxTree.ParseText(recordCode);
        var recordCompilation = CSharpCompilation.Create(
            "RecordAsm",
            new[] { recordTree },
            CodeFixTestHelper.StandardReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var recordSymbol = recordCompilation.GetTypeByMetadataName("TestNamespace.SampleRecord")!;

        var readableProps = CodeFixHelpers.GetReadableProperties(recordSymbol, withinSymbol: null, recordCompilation);
        readableProps.Select(p => p.Name).Should().BeEquivalentTo(new[] { "Id", "Title" });
    }

    [Fact]
    public async Task MapNullFallbackCodeFixProvider_SingleConstructorArgAbstractClassAndIllegalEnumUnderlyingType_EnforcesContracts()
    {
        // 1. Custom 1-parameter MapNullFallbackAttribute verifies ConstructorArguments.Length >= 1 (L86)
        const string singleArgAttrCode = @"
namespace EricksonLopez.Mapper
{
    [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MapNullFallbackAttribute : System.Attribute
    {
        public MapNullFallbackAttribute(string destinationName) { }
    }
}
namespace TestNamespace
{
    public class Src { public string? Title { get; set; } }
    public class Dst { public string Title { get; set; } = string.Empty; }
    public partial class CustomMapper
    {
        [EricksonLopez.Mapper.MapNullFallback(""Title"")]
        public partial Dst Map(Src s);
    }
}";
        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var docId = DocumentId.CreateNewId(projectId);
        var refsWithoutAbstractions = CodeFixTestHelper.StandardReferences
            .Where(r => !string.Equals(r.Display, typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.Location, StringComparison.OrdinalIgnoreCase))
            .ToImmutableArray();

        var solution = workspace.CurrentSolution
            .AddProject(projectId, "CustomFallbackProj", "CustomFallbackProj", LanguageNames.CSharp)
            .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .WithProjectMetadataReferences(projectId, refsWithoutAbstractions)
            .AddDocument(docId, "Test.cs", SourceText.From(singleArgAttrCode));
        var doc = solution.GetDocument(docId)!;
        var tree = (await doc.GetSyntaxTreeAsync())!;
        int mapIdx = singleArgAttrCode.IndexOf("Map(Src", StringComparison.Ordinal);

        var singleArgDiag = Diagnostic.Create(
            CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch for '{0}'"),
            Location.Create(tree, new TextSpan(mapIdx, 3)),
            "Title");
        var singleArgActions = new List<CodeAction>();
        await new MapNullFallbackCodeFixProvider().RegisterCodeFixesAsync(
            new CodeFixContext(doc, singleArgDiag, (a, _) => singleArgActions.Add(a), CancellationToken.None));
        singleArgActions.Should().BeEmpty();

        // 2. Abstract class with accessible parameterless constructor must NOT emit 'new AbstractChild()' (L261)
        const string abstractTargetCode = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public abstract class AbstractChild
{
    public AbstractChild() { }
}
public class Src { public AbstractChild? Child { get; set; } }
public class Dst { public AbstractChild Child { get; set; } = null!; }
[Mapper]
public partial class AbstractMapper
{
    public partial Dst Map(Src s);
}";
        int absIdx = abstractTargetCode.IndexOf("Map(Src", StringComparison.Ordinal);
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            abstractTargetCode,
            CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch for '{0}'"),
            new TextSpan(absIdx, 3),
            "Child")).Should().BeEmpty();

        // 3. Invalid enum underlying type (char) produces non-integer ConstantValue hitting IsZeroConstant '_ => false' (L307)
        const string charEnumCode = @"
namespace TestNamespace;
public enum IllegalCharEnum : char
{
    First = 'a'
}";
        var enumTree = CSharpSyntaxTree.ParseText(charEnumCode);
        var enumCompilation = CSharpCompilation.Create("CharEnumAsm", new[] { enumTree }, CodeFixTestHelper.StandardReferences);
        var enumSymbol = enumCompilation.GetTypeByMetadataName("TestNamespace.IllegalCharEnum")!;

        MapNullFallbackCodeFixProvider.InferSafeFallbackExpression(enumSymbol, mapperSymbol: null, enumCompilation)
            .Should().Be("default(global::TestNamespace.IllegalCharEnum)");
    }

    [Fact]
    public async Task MapPropertyCodeFixProvider_PrefixSubstringAndEqualPathLengthTypoOrdering_RanksDeterministically()
    {
        const string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class ABox
{
    public string Konfiguratio { get; set; } = string.Empty;
}

public class Src
{
    public string Codebook { get; set; } = string.Empty;
    public ABox A { get; set; } = new();
    public string Zonfigurationx { get; set; } = string.Empty;
}

public class Dst
{
    public string Code { get; set; } = string.Empty;
    public string Configuration { get; set; } = string.Empty;
}

[Mapper]
public partial class RankingMapper
{
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}'");

        // 1. Index 0 prefix match without PascalCase token split or Levenshtein match (L184)
        var prefixActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Code");
        prefixActions.Select(a => a.Title).Should().ContainSingle()
            .Which.Should().Be("Add [MapProperty(\"Codebook\", \"Code\")]");

        // 2. Direct typo "Zonfigurationx" (len 14, 'Z', score 7) vs flattened typo "A.Konfiguratio" (len 14, 'A', score 8) (L208 x2)
        var typoActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Configuration");
        typoActions.Should().HaveCount(2);
        typoActions[0].Title.Should().Be("Add [MapProperty(\"Zonfigurationx\", \"Configuration\")]");
        typoActions[1].Title.Should().Be("Add [MapProperty(\"A.Konfiguratio\", \"Configuration\")]");
    }

    [Fact]
    public async Task MapperAnalyzer_ShadowedUnsafeAccessorNestedTypesDynamicOperationsAndNonTypeProperties_ReportsExactDiagnostics()
    {
        static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string code, bool includeDuplicateUnsafeAccessor = false)
        {
            var trees = new List<SyntaxTree>
            {
                CSharpSyntaxTree.ParseText(code)
            };
            if (includeDuplicateUnsafeAccessor)
            {
                trees.Add(CSharpSyntaxTree.ParseText(@"
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.All)]
    internal sealed class UnsafeAccessorAttribute : System.Attribute
    {
        public UnsafeAccessorAttribute(int kind) { }
    }
}"));
            }

            var compilation = CSharpCompilation.Create(
                "AnalyzerGateAsm",
                trees,
                CodeFixTestHelper.StandardReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

            var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new MapperAnalyzer()));
            return await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        }

        // 1. File-local 'file sealed class UnsafeAccessorAttribute' shadows BCL UnsafeAccessorAttribute while unsafeAccessorAttrSymbol != null (L168, L169)
        const string fileShadowedUnsafeAccessorCode = @"
using EricksonLopez.Mapper;
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.Method)]
    file sealed class UnsafeAccessorAttribute : System.Attribute
    {
    }
}
namespace TestNamespace
{
    [Mapper]
    public partial class FileShadowMapper
    {
        [System.Runtime.CompilerServices.UnsafeAccessor]
        public void NotBclUnsafeAccessor()
        {
            [System.Runtime.CompilerServices.UnsafeAccessor]
            static void LocalNotBcl() { }
            LocalNotBcl();
        }
    }
}";
        (await AnalyzeAsync(fileShadowedUnsafeAccessorCode)).Should().BeEmpty();

        // 2. Ambiguous UnsafeAccessorAttribute (unsafeAccessorAttrSymbol == null) with unrelated attribute on method and [UnsafeAccessor] on nested type (L172, L229, L231)
        const string ambiguousAndNestedTypeCode = @"
using EricksonLopez.Mapper;
using System.Runtime.CompilerServices;
namespace TestNamespace
{
    [Mapper]
    public partial class AmbiguousCheckMapper
    {
        [System.CLSCompliant(false)]
        public int SafeAnnotatedMethod() => 42;

        [UnsafeAccessor(0)]
        private sealed class NestedAnnotatedCarrier
        {
        }
    }
}";
        (await AnalyzeAsync(ambiguousAndNestedTypeCode, includeDuplicateUnsafeAccessor: true)).Should().BeEmpty();

        // 3. External dynamic static call (Operation.Type == Dynamic, receiver == null) vs dynamic object creation (Operation.Type != Dynamic, receiver == null) (L320 x3)
        const string externalDynamicCode = @"
using System.Collections.Generic;
using EricksonLopez.Mapper;
namespace TestNamespace
{
    public static class ExternalDynSource
    {
        public static dynamic TextValue => ""ok"";
        public static dynamic Capacity => 4;
    }

    [Mapper]
    public partial class DynamicOpMapper
    {
        public string FormatIt() => string.Format(""{0}"", ExternalDynSource.TextValue);
    }

    [Mapper]
    public partial class DynamicCtorOnlyMapper
    {
        public List<int> CreateList() => new List<int>(ExternalDynSource.Capacity);
    }
}";
        var dynDiags = await AnalyzeAsync(externalDynamicCode);
        dynDiags.Where(d => d.Location.GetLineSpan().StartLinePosition.Line < 17)
            .Select(d => d.Id).Should().NotBeEmpty().And.OnlyContain(id => id == "ELM009");
        dynDiags.Should().OnlyContain(d => d.Descriptor.Category == "EricksonLopez.Mapper");
        dynDiags.Where(d => d.Location.GetLineSpan().StartLinePosition.Line >= 17)
            .Should().BeEmpty();

        // 4. Property returning System.Reflection.BindingFlags on a user class (NOT System.Type) must NOT trigger ELM008 (L361)
        const string nonTypeReflectionPropCode = @"
using System.Reflection;
using EricksonLopez.Mapper;
namespace TestNamespace
{
    public sealed class FlagHolder
    {
        public BindingFlags CurrentFlags { get; set; }
    }

    [Mapper]
    public partial class SafePropMapper
    {
        public int ReadFlag(FlagHolder holder) => (int)holder.CurrentFlags;
    }

    [Mapper]
    public class NonPartialWithReflectionMapper
    {
        public MemberInfo[] Reflect() => typeof(int).GetMembers();
    }
}";
        var catDiags = await AnalyzeAsync(nonTypeReflectionPropCode);
        catDiags.Select(d => d.Id).Should().BeEquivalentTo(new[] { "ELM008", "ELM012" });
        catDiags.Should().OnlyContain(d => d.Descriptor.Category == "EricksonLopez.Mapper");
    }
}
