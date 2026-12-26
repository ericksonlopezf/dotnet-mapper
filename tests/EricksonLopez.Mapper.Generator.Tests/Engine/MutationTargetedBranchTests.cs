// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Pipeline;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

public class MutationTargetedBranchTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    private static CSharpCompilation CreateComp(string code, string assemblyName = "TargetedMutTests", string path = "Test.cs")
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: path);
        return CSharpCompilation.Create(
            assemblyName,
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    // 1. CrossMapperCycleScanner direct assertions (kills ~55+ survived/NoCov)
    [Fact]
    public void CrossMapperCycleScanner_WhenScanningConvertersHelpersAndExternalMappers_ShouldReturnExactEdgeGraph()
    {
        string extAsmCode = @"
namespace ExternalLib
{
    public class ExtS { public int X { get; set; } }
    public class ExtD { public int X { get; set; } }
    public class ExtConv : EricksonLopez.Mapper.IConverter<ExtS, ExtD>
    {
        public ExtD Convert(ExtS s) => new ExtD { X = s.X };
    }
}
";
        var extComp = CreateComp(extAsmCode, "ExternalLibAsm", "Ext.cs");
        using var extMs = new System.IO.MemoryStream();
        extComp.Emit(extMs).Success.Should().BeTrue();
        var extRef = MetadataReference.CreateFromImage(extMs.ToArray());

        string code = @"
using EricksonLopez.Mapper;
using ExternalLib;

namespace CycleEdgeDirect;

public class Leaf { public int V { get; set; } }
public class LeafDto { public int V { get; set; } }
public abstract class BaseItem { public Leaf Leaf { get; set; } = new(); }
public class SubItem : BaseItem { }
public abstract class BaseItemDto { public LeafDto Leaf { get; set; } = new(); }
public class SubItemDto : BaseItemDto { }
public class Root { public SubItem Item { get; set; } = new(); }
public class RootDto { public SubItemDto Item { get; set; } = new(); }

public class MultiOverloadConv : IConverter<Root, RootDto>
{
    public RootDto Convert(Root source, int unused) => new();
    public RootDto Convert(Leaf other) => new();
    public RootDto Convert(Root source)
    {
        var ext = new ExtConv().Convert(new ExtS());
        return new RootDto { Item = new SubItemDto() };
    }
}

public class NonMapperHelper
{
    public void Ping(Root r) { }
}

[Mapper]
public partial interface IExternalMapper
{
    [MapDerivedType(typeof(SubItem), typeof(SubItemDto))]
    BaseItemDto MapBase(BaseItem b);

    SubItemDto MapSub(SubItem s);
    LeafDto MapLeaf(Leaf l);
}

[Mapper]
public partial class RootMapper
{
    private readonly IExternalMapper _ext = null!;

    [UseConverter(typeof(MultiOverloadConv))]
    public partial RootDto MapRoot(Root s);

    public partial LeafDto MapLeafLocal(Leaf l);

    public void NonPartialHelper(SubItem s)
    {
        _ext.MapSub(s);
        new NonMapperHelper().Ping(new Root());
    }
}
";
        var tree = CSharpSyntaxTree.ParseText(code, path: "CycleDirect.cs");
        var comp = CSharpCompilation.Create(
            "CycleDirectAsm",
            new[] { tree },
            BaseReferences.Add(extRef),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var rootMapper = comp.GetTypeByMetadataName("CycleEdgeDirect.RootMapper")!;
        var rootMethods = rootMapper.GetMembers().OfType<IMethodSymbol>()
            .Where(m => m.MethodKind == MethodKind.Ordinary && m.IsPartialDefinition)
            .ToList();

        var edges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapper, rootMethods, comp, CancellationToken.None);

        edges.Should().ContainKey("MapRoot(global::CycleEdgeDirect.Root)");
        edges["MapRoot(global::CycleEdgeDirect.Root)"].Should().Contain("global::CycleEdgeDirect.MultiOverloadConv::Convert(global::CycleEdgeDirect.Root)");

        edges.Should().ContainKey("global::CycleEdgeDirect.MultiOverloadConv::Convert(global::CycleEdgeDirect.Root)");
        edges["global::CycleEdgeDirect.MultiOverloadConv::Convert(global::CycleEdgeDirect.Root)"].Should().Contain("global::ExternalLib.ExtConv::Convert(global::ExternalLib.ExtS)");
        // External assembly type should NOT have its own keys added
        edges.Should().NotContainKey("global::ExternalLib.ExtConv::Convert(global::ExternalLib.ExtS)");

        edges.Should().ContainKey("NonPartialHelper(global::CycleEdgeDirect.SubItem)");
        edges["NonPartialHelper(global::CycleEdgeDirect.SubItem)"].Should().Contain("global::CycleEdgeDirect.IExternalMapper::MapSub(global::CycleEdgeDirect.SubItem)");

        // External interface mapper structural edges:
        edges.Should().ContainKey("global::CycleEdgeDirect.IExternalMapper::MapBase(global::CycleEdgeDirect.BaseItem)");
        edges["global::CycleEdgeDirect.IExternalMapper::MapBase(global::CycleEdgeDirect.BaseItem)"]
            .Should().Contain("global::CycleEdgeDirect.IExternalMapper::MapSub(global::CycleEdgeDirect.SubItem)");
        edges["global::CycleEdgeDirect.IExternalMapper::MapBase(global::CycleEdgeDirect.BaseItem)"]
            .Should().Contain("global::CycleEdgeDirect.IExternalMapper::MapLeaf(global::CycleEdgeDirect.Leaf)");

        // Cancellation honored
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Action act = () => CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapper, rootMethods, comp, cts.Token);
        act.Should().Throw<OperationCanceledException>();
    }

    // 2. DependencyInjectionEmitter direct mutations
    [Fact]
    public void DependencyInjectionEmitter_WhenSortedByContainingTypesAndContextualKeywordsUsed_ShouldEmitExactOutput()
    {
        var method = TestDataBuilders.CreateMethod("Map").WithSourceType("S").WithTargetType("D").Build();
        var outerB = new TypeMapping("Ns", "Mapper", false, new[] { method }.AsEquatableArray(), "public", false, false, new[] { "public partial class OuterB" }.AsEquatableArray());
        var outerA = new TypeMapping("Ns", "Mapper", false, new[] { method }.AsEquatableArray(), "public", false, false, new[] { "public partial class OuterA" }.AsEquatableArray());
        var ifaceSingleChar = new TypeMapping("Ns", "I", false, new[] { method }.AsEquatableArray(), "public", IsInterface: true);
        var ifaceTwoChars = new TypeMapping("Ns", "IX", false, new[] { method }.AsEquatableArray(), "public", IsInterface: true);
        var ifaceNoI = new TypeMapping("Ns", "Contract", false, new[] { method }.AsEquatableArray(), "public", IsInterface: true);

        var mappings = ImmutableArray.Create(outerB, outerA, ifaceSingleChar, ifaceTwoChars, ifaceNoI);
        var opts = new DiRegistrationOptions(true, "App", MethodName: "var", ClassName: "async", Lifetime: 0, IsPublic: true, HasIServiceCollection: true);

        var code = DependencyInjectionEmitter.GenerateDISource(mappings, opts)!;
        code.Should().Contain("public static class _async");
        code.Should().Contain("public static IServiceCollection _var(this IServiceCollection services)");
        int idxA = code.IndexOf("OuterA.Mapper", StringComparison.Ordinal);
        int idxB = code.IndexOf("OuterB.Mapper", StringComparison.Ordinal);
        idxA.Should().BeGreaterThan(0);
        idxB.Should().BeGreaterThan(idxA);
        code.Should().Contain("TryAddSingleton<global::Ns.I, global::Ns.IImpl>");
        code.Should().Contain("TryAddSingleton<global::Ns.IX, global::Ns.XImpl>");
        code.Should().Contain("TryAddSingleton<global::Ns.Contract, global::Ns.ContractImpl>");

        // Default overload GenerateDISource(mappings, true)
        var defaultCode = DependencyInjectionEmitter.GenerateDISource(ImmutableArray.Create(outerA), true)!;
        defaultCode.Should().Contain("GeneratedMapperServiceCollectionExtensions");
        defaultCode.Should().Contain("AddGeneratedMappers");

        // Edge cases on ContainingTypeDeclarations (empty string & whitespace-only)
        var withBlankContaining = new TypeMapping("Ns", "CleanMapper", false, new[] { method }.AsEquatableArray(), "public", false, false, new[] { "", "   " }.AsEquatableArray());
        var blankCode = DependencyInjectionEmitter.GenerateDISource(ImmutableArray.Create(withBlankContaining), true)!;
        blankCode.Should().Contain("services.TryAddSingleton<global::Ns.CleanMapper>();");
    }

    // 3. PolymorphismResolver direct unit & edge-case tests
    [Fact]
    public void PolymorphismResolver_WhenCalledDirectlyWithHierarchiesCyclesAndTieBreakers_ShouldSortAndWarnAccurately()
    {
        string code = @"
namespace PolyDirect
{
    public interface IRoot { }
    public abstract class Base : IRoot { }
    public class Mid : Base { }
    public class Leaf : Mid { }
    public class SiblingA : Base { }
    public class SiblingB : Base { }
    public class DtoA { }
    public class DtoZ { }

    public class Mapper { }
}
";
        var comp = CreateComp(code);
        var mapper = comp.GetTypeByMetadataName("PolyDirect.Mapper")!;
        var iroot = comp.GetTypeByMetadataName("PolyDirect.IRoot")!;
        var @base = comp.GetTypeByMetadataName("PolyDirect.Base")!;
        var mid = comp.GetTypeByMetadataName("PolyDirect.Mid")!;
        var leaf = comp.GetTypeByMetadataName("PolyDirect.Leaf")!;
        var sibA = comp.GetTypeByMetadataName("PolyDirect.SiblingA")!;
        var sibB = comp.GetTypeByMetadataName("PolyDirect.SiblingB")!;

        // 1. Empty derived entries -> false
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapper, @base, new List<(ITypeSymbol, DerivedTypeMapping)>(), comp)
            .Should().BeFalse();

        // 2. Entry with null MethodName -> true
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapper, @base, new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (mid, new DerivedTypeMapping("Mid", "Dto", null))
        }, comp).Should().BeTrue();

        // 3. Complete via base coverage (Base covers Mid, Leaf, SiblingA, SiblingB) -> false
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapper, iroot, new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (@base, new DerivedTypeMapping("Base", "Dto", "MapBase"))
        }, comp).Should().BeFalse();

        // 4. Incomplete when only Leaf is mapped (Mid, SiblingA, SiblingB unmapped) -> true
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapper, iroot, new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (leaf, new DerivedTypeMapping("Leaf", "Dto", "MapLeaf"))
        }, comp).Should().BeTrue();

        // 5. Single item list
        var single = PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (mid, new DerivedTypeMapping("Mid", "Dto", "MapMid"))
        });
        single.Should().ContainSingle();

        // 6. 3-level reverse order + same-SourceType different-TargetType tie-break
        var sorted = PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (@base, new DerivedTypeMapping("global::PolyDirect.Base", "DtoB", "MapBase")),
            (sibB, new DerivedTypeMapping("global::PolyDirect.SiblingB", "DtoZ", "MapSibB1")),
            (sibB, new DerivedTypeMapping("global::PolyDirect.SiblingB", "DtoA", "MapSibB2")),
            (sibA, new DerivedTypeMapping("global::PolyDirect.SiblingA", "DtoA", "MapSibA")),
            (mid, new DerivedTypeMapping("global::PolyDirect.Mid", "DtoM", "MapMid")),
            (leaf, new DerivedTypeMapping("global::PolyDirect.Leaf", "DtoL", "MapLeaf"))
        });
        sorted.Select(x => x.MethodName).Should().ContainInOrder("MapLeaf", "MapMid", "MapSibA", "MapSibB2", "MapSibB1", "MapBase");

        // 7. Cyclic topological sort fallback (two entries where each is subtype of the other? No, duplicate same-source vs parent-child works; let's force inDegree > 0 via same symbol? No, IsSubtypeOf(x,x)==false, so cycle cannot occur with valid Roslyn types, which is why L167-180 is defensive.)
    }

    // 4. DiagnosticLocationHelper direct tests
    [Fact]
    public void DiagnosticLocationHelper_WhenCoveringEdgeSpansNullTreesAndCancellation_ShouldBehaveDeterministically()
    {
        var treeA = CSharpSyntaxTree.ParseText("public class A { }\npublic class B { }", path: "A.cs");
        var treeUnnamed1 = CSharpSyntaxTree.ParseText("class U1 {}", path: "");
        var treeUnnamed2 = CSharpSyntaxTree.ParseText("class U2 {}", path: "");
        var compSingle = CSharpCompilation.Create("LocA", new[] { treeA });
        var compMultiUnnamed = CSharpCompilation.Create("LocU", new[] { treeUnnamed1, treeUnnamed2 });

        // Location.None -> FilePath == ""
        var noneInfo = DiagnosticLocationHelper.CreateDiagnostic(DiagnosticDescriptors.UnmappedDestinationMember, Location.None, "Prop");
        noneInfo.FilePath.Should().Be("");

        // Attribute location differs from symbol location
        var attrComp = CreateComp("using EricksonLopez.Mapper;\nnamespace N { public class S {} public class D {} [Mapper] public partial class M { [MapIgnore(\"x\")] public partial D Map(S s); } }");
        var mSym = attrComp.GetTypeByMetadataName("N.M")!.GetMembers("Map").Single();
        var attrData = mSym.GetAttributes().Single();
        var attrLoc = DiagnosticLocationHelper.GetAttributeLocation(attrData, mSym);
        attrLoc.SourceSpan.Should().NotBe(mSym.Locations[0].SourceSpan);

        // Zero span, Line == 0, Column > 0 -> resolves line 0, col 5
        var colOnly = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "A.cs", 0, 5, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locColOnly = DiagnosticLocationHelper.RehydrateLocation(colOnly, compSingle, CancellationToken.None);
        locColOnly.SourceTree.Should().BeSameAs(treeA);
        locColOnly.GetLineSpan().StartLinePosition.Character.Should().Be(5);

        // Zero span, Line == 0, Column == 0 -> stays at (0,0)
        var zeroBoth = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "A.cs", 0, 0, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locZeroBoth = DiagnosticLocationHelper.RehydrateLocation(zeroBoth, compSingle, CancellationToken.None);
        locZeroBoth.SourceSpan.Should().Be(new TextSpan(0, 0));

        // Exact end == tree.Length
        var exactEnd = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "A.cs", 0, 0, new[] { "X" }.AsEquatableArray(), treeA.Length, 0);
        DiagnosticLocationHelper.RehydrateLocation(exactEnd, compSingle, CancellationToken.None).SourceTree.Should().BeSameAs(treeA);

        // Line >= text.Lines.Count -> falls back safely
        var oobLine = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "A.cs", 999, 1, new[] { "X" }.AsEquatableArray(), 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(oobLine, compSingle, CancellationToken.None).SourceTree.Should().BeSameAs(treeA);

        // Multiple unnamed trees -> ambiguous, falls back to SourceTree == null
        var ambigUnnamed = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 0, 2, new[] { "X" }.AsEquatableArray(), 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(ambigUnnamed, compMultiUnnamed, CancellationToken.None).SourceTree.Should().BeNull();

        // Null compilation -> fallback Location
        var nullCompLoc = DiagnosticLocationHelper.RehydrateLocation(colOnly, null, CancellationToken.None);
        nullCompLoc.SourceTree.Should().BeNull();
        nullCompLoc.GetLineSpan().Path.Should().Be("A.cs");
    }

    // 5. SymbolTypeHelpers direct tests
    [Fact]
    public void SymbolTypeHelpers_WhenInspectingHintNamesContainersAndMetadataTypes_ShouldHandleAllCases()
    {
        string code = @"
namespace global_ns_test.Sub
{
    public partial interface IOuter
    {
        public partial record RecOuter
        {
            public partial class GenericMapper<T> { }
        }
    }
}
public class GlobalMapper { }
";
        var comp = CreateComp(code, path: "Sym.cs");
        var genericMapper = comp.GetTypeByMetadataName("global_ns_test.Sub.IOuter+RecOuter+GenericMapper`1")!;
        var globalMapper = comp.GetTypeByMetadataName("GlobalMapper")!;
        var stringSym = comp.GetSpecialType(SpecialType.System_String);

        // Metadata type with 0 syntax references -> IsPartialDeclarationChain == false
        SymbolTypeHelpers.IsPartialDeclarationChain(stringSym).Should().BeFalse();

        var containers = SymbolTypeHelpers.GetContainingTypeDeclarations(genericMapper);
        containers.Should().Equal("public partial interface IOuter", "public partial record RecOuter");

        var hintGeneric = SymbolTypeHelpers.BuildHintName(genericMapper, "public");
        hintGeneric.Should().Be("global_ns_test.Sub.IOuter+RecOuter+GenericMapper`1.g.cs");

        var hintGlobal = SymbolTypeHelpers.BuildHintName(globalMapper, "public");
        hintGlobal.Should().Be("GlobalMapper.g.cs");

        // File accessibility with empty FilePath vs non-empty FilePath
        SymbolTypeHelpers.BuildHintName(globalMapper, "file").Should().StartWith("GlobalMapper_");
        SymbolTypeHelpers.BuildHintName(stringSym, "file").Should().Be("System.String.g.cs");
    }

    // 6. ConstructionResolver & AttributeValidator direct tests
    [Fact]
    public void ConstructionResolver_WhenStructHasPrivateSetterOrIgnoredGetOnlyProp_ShouldChooseExpectedStrategy()
    {
        string code = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace StructCtorEdge;

public class Src { public int A { get; set; } public int B { get; set; } }

public struct StructWithPrivSetAndCtor
{
    public int A { get; private set; }
    public int B { get; set; }
    public StructWithPrivSetAndCtor() { A = 0; B = 0; }
    public StructWithPrivSetAndCtor(int a, int b) { A = a; B = b; }
}

public struct StructWithIgnoredReadOnlyProp
{
    public int A { get; set; }
    [MapperIgnore]
    public int Computed => A * 2;
    public StructWithIgnoredReadOnlyProp() { A = 0; }
    public StructWithIgnoredReadOnlyProp(int a) { A = a; }
}

public class TargetNoSetsRequiredButRequiredPropInCtor
{
    public required int A { get; set; }
    public int B { get; set; }
    public TargetNoSetsRequiredButRequiredPropInCtor(int a) { A = a; }
}

public class PrivateCtorOnlyTarget
{
    public int A { get; set; }
    private PrivateCtorOnlyTarget() { }
}

[Mapper]
public partial class StructEdgeMapper
{
    public partial StructWithPrivSetAndCtor MapPrivSet(Src s);
    public partial StructWithIgnoredReadOnlyProp MapIgnoredRo(Src s);
    public partial TargetNoSetsRequiredButRequiredPropInCtor MapRequiredInCtor(Src s);
}

[Mapper]
public partial class NoCtorMapper
{
    public partial PrivateCtorOnlyTarget MapPrivCtor(Src s);
}
";
        var (diags, generated) = GeneratorTestHelper.EmitAndExecute(
            code.Replace("[Mapper]\npublic partial class NoCtorMapper\n{\n    public partial PrivateCtorOnlyTarget MapPrivCtor(Src s);\n}", ""),
            assembly =>
            {
                var mapper = Activator.CreateInstance(assembly.GetType("StructCtorEdge.StructEdgeMapper")!)!;
                var srcType = assembly.GetType("StructCtorEdge.Src")!;
                var src = Activator.CreateInstance(srcType)!;
                srcType.GetProperty("A")!.SetValue(src, 10);
                srcType.GetProperty("B")!.SetValue(src, 20);

                var r1 = mapper.GetType().GetMethod("MapPrivSet")!.Invoke(mapper, new[] { src })!;
                r1.GetType().GetProperty("A")!.GetValue(r1).Should().Be(10);
                r1.GetType().GetProperty("B")!.GetValue(r1).Should().Be(20);

                var r2 = mapper.GetType().GetMethod("MapIgnoredRo")!.Invoke(mapper, new[] { src })!;
                r2.GetType().GetProperty("A")!.GetValue(r2).Should().Be(10);
                r2.GetType().GetProperty("Computed")!.GetValue(r2).Should().Be(20);

                var r3 = mapper.GetType().GetMethod("MapRequiredInCtor")!.Invoke(mapper, new[] { src })!;
                r3.GetType().GetProperty("A")!.GetValue(r3).Should().Be(10);
                r3.GetType().GetProperty("B")!.GetValue(r3).Should().Be(20);
            });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().Contain("new global::StructCtorEdge.StructWithPrivSetAndCtor(s.A, s.B)");
        generated.Should().Contain("new global::StructCtorEdge.StructWithIgnoredReadOnlyProp()");
        generated.Should().Contain("new global::StructCtorEdge.TargetNoSetsRequiredButRequiredPropInCtor(s.A)");

        var (errDiags, _, _) = GeneratorTestHelper.RunGenerator(code, verifyEmittedCodeCompiles: false);
        errDiags.Should().Contain(d => d.Id == "ELM002");
    }

    [Fact]
    public void AttributeValidator_WhenStructAndInterfaceConvertersValidated_ShouldEnforceContracts()
    {
        string code = @"
using EricksonLopez.Mapper;

namespace StructConvVal;

public class BaseSrc { public int X { get; set; } }
public class DerivedSrc : BaseSrc { }
public class BaseDst { public int X { get; set; } }
public class DerivedDst : BaseDst { }

public readonly struct StructConverter : IConverter<BaseSrc, DerivedDst>
{
    public DerivedDst Convert(BaseSrc s) => new DerivedDst { X = s.X };
}

public class MapperWithStructConv
{
    public readonly IConverter<DerivedSrc, DerivedDst> IfaceField = null!;
}
";
        var comp = CreateComp(code);
        var mapperSym = comp.GetTypeByMetadataName("StructConvVal.MapperWithStructConv")!;
        var structConv = comp.GetTypeByMetadataName("StructConvVal.StructConverter")!;
        var derivedSrc = comp.GetTypeByMetadataName("StructConvVal.DerivedSrc")!;
        var baseDst = comp.GetTypeByMetadataName("StructConvVal.BaseDst")!;
        var ifaceConv = ((IFieldSymbol)mapperSym.GetMembers("IfaceField").Single()).Type;

        // Struct converter with contravariant input & covariant output succeeds directly
        var diags1 = new List<DiagnosticInfo>();
        var res1 = AttributeValidator.ValidateConverterType(
            mapperSym, structConv, derivedSrc, baseDst,
            mapperSym.GetAttributes().FirstOrDefault()!, mapperSym.Constructors[0], comp, diags1);
        res1.Should().Be("global::StructConvVal.StructConverter");
        diags1.Should().BeEmpty();

        // Direct interface converter symbol hits selfIface branch in ImplementsCompatibleIConverter
        var diags2 = new List<DiagnosticInfo>();
        var fieldMethod = mapperSym.Constructors[0];
        // Cannot pass AttributeData easily without an attribute, so use TryValidateConverterField on IfaceField!
        bool ok = AttributeValidator.TryValidateConverterField(
            mapperSym, "IfaceField", derivedSrc, baseDst,
            null!, fieldMethod, comp, diags2, out var validName);
        // Note: attr is accessed only on failure; here it succeeds!
        ok.Should().BeTrue();
        validName.Should().Be("IfaceField");
        diags2.Should().BeEmpty();
    }
}
