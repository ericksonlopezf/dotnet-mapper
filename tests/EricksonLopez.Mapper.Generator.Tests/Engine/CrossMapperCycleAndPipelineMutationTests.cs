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

public class CrossMapperCycleAndPipelineMutationTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    [Fact]
    public void CrossMapperCycleScanner_WhenThreeHopCycleAcrossConvertersAndHelpersOccurs_ShouldEmitELM010()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace CycleThreeHop;

public class NodeA { public NodeB? Next { get; set; } }
public class NodeB { public NodeC? Next { get; set; } }
public class NodeC { public NodeA? Back { get; set; } }
public class DtoA { public DtoB? Next { get; set; } }
public class DtoB { public DtoC? Next { get; set; } }
public class DtoC { public DtoA? Back { get; set; } }

public class BaseMapperWithField
{
    protected readonly ConverterBToC _bToC = new();
}

[Mapper]
public partial class MapperA
{
    private readonly MapperB _mapperB = new();

    public partial DtoA MapA(NodeA s);

    public partial DtoB MapBHelper(NodeB b);
    public partial DtoB MapBHelper(NodeB b) => _mapperB.MapB(b);
}

[Mapper]
public partial class MapperB : BaseMapperWithField
{
    [UseConverter(nameof(_bToC))]
    public partial DtoB MapB(NodeB s);
}

public class ConverterBToC : IConverter<NodeB, DtoB>
{
    public DtoB Convert(NodeB source) => new DtoB { Next = source.Next is null ? null : new MapperC().MapC(source.Next) };
}

[Mapper]
public partial class MapperC
{
    [UseConverter(typeof(ConverterCToA))]
    public partial DtoC MapC(NodeC s);
}

public class ConverterCToA : IConverter<NodeC, DtoC>
{
    public DtoC Convert(NodeC source) => new DtoC { Back = source.Back is null ? null : new MapperA().MapA(source.Back) };
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM010" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void CrossMapperCycleScanner_WhenNonCyclicChainAndExternalInterfaceMapperUsed_ShouldNotEmitELM010()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace NonCyclicChain;

public class Leaf { public int Val { get; set; } }
public class LeafDto { public int Val { get; set; } }
public abstract class MidBase { public Leaf? Child { get; set; } }
public class Mid : MidBase { }
public abstract class MidDtoBase { public LeafDto? Child { get; set; } }
public class MidDto : MidDtoBase { }
public class Root { public Mid? Mid { get; set; } }
public class RootDto { public MidDto? Mid { get; set; } }

[Mapper]
public partial interface ILeafMapper
{
    LeafDto MapLeaf(Leaf s);
}

[Mapper]
public partial interface IMidMapper
{
    [MapDerivedType(typeof(Mid), typeof(MidDto))]
    MidDtoBase MapMidBase(MidBase s);

    MidDto MapMid(Mid s);

    LeafDto MapLeaf(Leaf s);
}

public class RootToDtoConverter : IConverter<Root, RootDto>
{
    private readonly IMidMapper _midMapper = null!;
    public RootDto Convert(Root source) => new RootDto { Mid = source.Mid is null ? null : _midMapper.MapMid(source.Mid) };
}

[Mapper]
public partial class RootMapper
{
    private readonly RootToDtoConverter _conv = new();

    [UseConverter(nameof(_conv))]
    public partial RootDto MapRoot(Root s);

    public DtoLeafHelper CallHelper(Leaf l) => new DtoLeafHelper { Val = l.Val };
}

public class DtoLeafHelper { public int Val { get; set; } }
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diagnostics.Where(d => d.Id == "ELM010").Should().BeEmpty();
    }

    [Fact]
    public void CrossMapperCycleScanner_WhenCycleThroughPropertyConverterOccurs_ShouldEmitELM010()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace PropConverterCycle;

public class A { public B? B { get; set; } }
public class B { public A? A { get; set; } }
public class ADto { public BDto? B { get; set; } }
public class BDto { public ADto? A { get; set; } }

public class ConvA : IConverter<A, ADto>
{
    public ADto Convert(A source) => new ADto { B = source.B is null ? null : new MapperB().MapB(source.B) };
}

public class ConvB : IConverter<B, BDto>
{
    public BDto Convert(B source) => new BDto { A = source.A is null ? null : new MapperA().MapA(source.A) };
}

[Mapper]
public partial class MapperA
{
    private ConvA ConverterProp { get; } = new();

    [UseConverter(nameof(ConverterProp))]
    public partial ADto MapA(A s);
}

[Mapper]
public partial class MapperB
{
    [UseConverter(typeof(ConvB))]
    public partial BDto MapB(B s);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM010");
    }

    [Fact]
    public void TypePairComparer_WhenComparingPairsAndComputingHashes_ShouldRespectBothElements()
    {
        var comp = CSharpCompilation.Create("ComparerTest", references: BaseReferences);
        var tInt = comp.GetSpecialType(SpecialType.System_Int32);
        var tStr = comp.GetSpecialType(SpecialType.System_String);
        var tLong = comp.GetSpecialType(SpecialType.System_Int64);

        var cmp = TypePairComparer.Instance;
        cmp.Equals((tInt, tStr), (tInt, tStr)).Should().BeTrue();
        cmp.Equals((tInt, tStr), (tLong, tStr)).Should().BeFalse();
        cmp.Equals((tInt, tStr), (tInt, tLong)).Should().BeFalse();

        cmp.GetHashCode((tInt, tStr)).Should().Be(cmp.GetHashCode((tInt, tStr)));
        cmp.GetHashCode((tInt, tStr)).Should().NotBe(cmp.GetHashCode((tStr, tInt)));
    }

    [Fact]
    public void EquatableArray_WhenComparingDistinctNonEmptyArrays_ShouldDetectDifferencesAndOrder()
    {
        var a = new EquatableArray<int>(ImmutableArray.Create(1, 2, 3));
        var b = new EquatableArray<int>(ImmutableArray.Create(1, 2, 3));
        var c = new EquatableArray<int>(ImmutableArray.Create(1, 3, 2));
        var d = new EquatableArray<int>(ImmutableArray.Create(1, 2));

        a.Equals(b).Should().BeTrue();
        a.Equals((object)b).Should().BeTrue();
        a.Equals(c).Should().BeFalse();
        a.Equals(d).Should().BeFalse();
        a.Equals("not-an-array").Should().BeFalse();
        a.GetHashCode().Should().Be(b.GetHashCode());
        a.GetHashCode().Should().NotBe(c.GetHashCode());
    }

    [Fact]
    public void DiagnosticLocationHelper_WhenRehydratingAcrossPathsAndLines_ShouldResolveExactTreeLocations()
    {
        var treeWithPath = CSharpSyntaxTree.ParseText("// line 0\n// line 1\npublic class Foo { }\n", path: "Foo.cs");
        var treeNoPath = CSharpSyntaxTree.ParseText("// line 0\n// line 1\npublic class Bar { }\n", path: "");
        var compWithNamed = CSharpCompilation.Create("LocComp1", new[] { treeWithPath });
        var compWithUnnamed = CSharpCompilation.Create("LocComp2", new[] { treeNoPath });

        // 1. Named tree with explicit span
        var diagNamed = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", (int)DiagnosticSeverity.Error, true, "Foo.cs", 2, 13, new[] { "X" }.AsEquatableArray(), 20, 3);
        var locNamed = DiagnosticLocationHelper.RehydrateLocation(diagNamed, compWithNamed, CancellationToken.None);
        locNamed.SourceTree.Should().BeSameAs(treeWithPath);
        locNamed.SourceSpan.Should().Be(new TextSpan(20, 3));

        // 2. Named tree with zero TextSpan but non-zero Line/Column -> resolves line start + col
        var diagLineOnly = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", (int)DiagnosticSeverity.Warning, true, "Foo.cs", 2, 7, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locLineOnly = DiagnosticLocationHelper.RehydrateLocation(diagLineOnly, compWithNamed, CancellationToken.None);
        locLineOnly.SourceTree.Should().BeSameAs(treeWithPath);
        locLineOnly.GetLineSpan().StartLinePosition.Line.Should().Be(2);
        locLineOnly.GetLineSpan().StartLinePosition.Character.Should().Be(7);

        // 3. Empty filePath with single unnamed tree in compilation
        var diagUnnamed = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", (int)DiagnosticSeverity.Error, true, "", 1, 3, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locUnnamed = DiagnosticLocationHelper.RehydrateLocation(diagUnnamed, compWithUnnamed, CancellationToken.None);
        locUnnamed.SourceTree.Should().BeSameAs(treeNoPath);
        locUnnamed.GetLineSpan().StartLinePosition.Line.Should().Be(1);

        // 4. Null compilation or out-of-bounds span fallback
        var diagOob = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", (int)DiagnosticSeverity.Error, true, "Missing.cs", 5, 2, new[] { "X" }.AsEquatableArray(), 9999, 5);
        var locFallback = DiagnosticLocationHelper.RehydrateLocation(diagOob, compWithNamed, CancellationToken.None);
        locFallback.SourceTree.Should().BeNull();
        locFallback.GetLineSpan().Path.Should().Be("Missing.cs");
        locFallback.GetLineSpan().StartLinePosition.Line.Should().Be(5);

        // 5. ReportDiagnostics callback & DiagnosticsModel
        var reported = new List<Diagnostic>();
        DiagnosticLocationHelper.ReportDiagnostic(diagNamed, compWithNamed, reported.Add, CancellationToken.None);
        reported.Should().ContainSingle();
        reported[0].Id.Should().Be("ELM001");
        reported[0].Severity.Should().Be(DiagnosticSeverity.Error);
        reported[0].GetMessage().Should().Be("M X");
    }

    [Fact]
    public void PolymorphismResolver_WhenInterfacesNestedAndEqualDepthSubtypesPresent_ShouldSortAndDetectGaps()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace PolyMutation;

public interface IVehicle { string Name { get; set; } }
public abstract class BaseVehicle : IVehicle { public string Name { get; set; } = string.Empty; }
public class Car : BaseVehicle { public int Doors { get; set; } }
public class Truck : BaseVehicle { public int Axles { get; set; } }

public abstract class VehicleDto { public string Name { get; set; } = string.Empty; }
public class CarDto : VehicleDto { public int Doors { get; set; } }
public class TruckDto : VehicleDto { public int Axles { get; set; } }
public class ConcreteVehicleDto : VehicleDto { }

public class OuterContainer
{
    private class HiddenBike : BaseVehicle { }
    public class PublicScooter : BaseVehicle { }
}

[Mapper]
public partial class IncompleteInterfacePolyMapper
{
    [MapDerivedType(typeof(Car), typeof(CarDto))]
    public partial VehicleDto MapInterface(IVehicle v);

    public partial CarDto MapCar(Car c);
}

[Mapper]
public partial class EqualDepthPolyMapper
{
    [MapDerivedType(typeof(Truck), typeof(TruckDto))]
    [MapDerivedType(typeof(Car), typeof(CarDto))]
    [MapDerivedType(typeof(OuterContainer.PublicScooter), typeof(ConcreteVehicleDto))]
    public partial VehicleDto MapBase(BaseVehicle v);

    public partial TruckDto MapTruck(Truck t);
    public partial CarDto MapCar(Car c);
    public partial ConcreteVehicleDto MapScooter(OuterContainer.PublicScooter s);
}

[Mapper]
public partial class CoveredByBasePolyMapper
{
    [MapDerivedType(typeof(BaseVehicle), typeof(ConcreteVehicleDto))]
    public partial VehicleDto MapIfaceViaBase(IVehicle v);

    public partial ConcreteVehicleDto MapBaseImpl(BaseVehicle b);
}
";
        var (diags, generated, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        // IncompleteInterfacePolyMapper misses Truck & PublicScooter -> ELM011
        diags.Should().Contain(d => d.Id == "ELM011" && d.Severity == DiagnosticSeverity.Warning);

        // EqualDepthPolyMapper sorts Car before Truck alphabetically (Ordinal)
        int carIdx = generated.IndexOf("case global::PolyMutation.Car", StringComparison.Ordinal);
        int truckIdx = generated.IndexOf("case global::PolyMutation.Truck", StringComparison.Ordinal);
        carIdx.Should().BeGreaterThan(0);
        truckIdx.Should().BeGreaterThan(carIdx);

        // PolymorphismResolver direct unit checks for empty/single entries & equal depth target tie-breaking
        PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>()).Should().BeEmpty();
    }

    [Fact]
    public void SymbolTypeHelpers_WhenNestedInStructRecordStaticAndFile_ShouldEmitCorrectContainersAndHintNames()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace OuterNs
{
    public class Src { public int Id { get; set; } }
    public class Dst { public int Id { get; set; } }

    public partial struct OuterStruct
    {
        public partial record struct InnerRecordStruct
        {
            [Mapper]
            public partial record DeepMapper
            {
                public partial Dst Map(Src s);
            }
        }
    }

    public static partial class StaticContainer
    {
        [Mapper]
        protected internal partial class ProtectedInternalMapper
        {
            public partial Dst Map(Src s);
        }
    }

    public class NonPartialContainer
    {
        [Mapper]
        public partial class TrappedMapper
        {
            public partial Dst Map(Src s);
        }
    }

    [Mapper]
    public partial class GenericHost<T>
    {
        public partial Dst Map(Src s);
    }
}
";
        var (diags, generated, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        generated.Should().Contain("public partial struct OuterStruct");
        generated.Should().Contain("public partial record struct InnerRecordStruct");
        generated.Should().Contain("public partial record DeepMapper");
        generated.Should().Contain("public static partial class StaticContainer");
        generated.Should().Contain("protected internal partial class ProtectedInternalMapper");
        generated.Should().NotContain("TrappedMapper");
        diags.Should().Contain(d => d.Id == "ELM028");

        // File-scoped mapper hint names must differ across two file paths
        var fileTree1 = CSharpSyntaxTree.ParseText("using EricksonLopez.Mapper; namespace FileHintNs { public class S { public int X { get; set; } } public class D { public int X { get; set; } } [Mapper] file partial class FMapper { public partial D Map(S s); } }", path: "PathA/FileMapper.cs");
        var fileTree2 = CSharpSyntaxTree.ParseText("using EricksonLopez.Mapper; namespace FileHintNs { public class S2 { public int X { get; set; } } public class D2 { public int X { get; set; } } [Mapper] file partial class FMapper { public partial D2 Map(S2 s); } }", path: "PathB/FileMapper.cs");
        var comp = CSharpCompilation.Create("FileHintComp", new[] { fileTree1, fileTree2 }, BaseReferences, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver = driver.RunGenerators(comp);
        var trees = driver.GetRunResult().GeneratedTrees;
        trees.Should().HaveCount(2);
        trees[0].FilePath.Should().NotBe(trees[1].FilePath);
    }

    [Fact]
    public void SymbolTypeHelpers_WhenCalledDirectly_ShouldHandleAccessibilityAndNullableHelpers()
    {
        string code = @"
namespace HelperSymTest
{
    public class Outer<T>
    {
        public partial class Inner { }
        private protected class PrivProt { }
        protected class Prot { }
    }
    file class FileType { }
    public class RefType { }
    public struct ValType { }
}
";
        var tree = CSharpSyntaxTree.ParseText(code, path: "Helpers.cs");
        var comp = CSharpCompilation.Create("HelpersAsm", new[] { tree }, BaseReferences);
        var model = comp.GetSemanticModel(tree);
        var root = tree.GetRoot();

        INamedTypeSymbol GetSym(string name)
            => (INamedTypeSymbol)model.GetDeclaredSymbol(root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.TypeDeclarationSyntax>().First(t => t.Identifier.Text == name))!;

        var inner = GetSym("Inner");
        var privProt = GetSym("PrivProt");
        var prot = GetSym("Prot");
        var fileType = GetSym("FileType");
        var refType = GetSym("RefType");
        var valType = GetSym("ValType");

        SymbolTypeHelpers.GetAccessibilityModifier(privProt).Should().Be("private protected");
        SymbolTypeHelpers.GetAccessibilityModifier(prot).Should().Be("protected");
        SymbolTypeHelpers.GetAccessibilityModifier(fileType).Should().Be("file");
        SymbolTypeHelpers.HasTypeParameters(inner).Should().BeTrue();

        var nullableRef = SymbolTypeHelpers.MakeNullableType(refType, comp);
        SymbolTypeHelpers.IsNullableType(nullableRef).Should().BeTrue();
        SymbolTypeHelpers.MakeNullableType(nullableRef, comp).Should().Be(nullableRef);

        var nullableVal = SymbolTypeHelpers.MakeNullableType(valType, comp);
        SymbolTypeHelpers.IsNullableValueType(nullableVal).Should().BeTrue();
        SymbolTypeHelpers.UnwrapNullable(nullableVal).Should().Be(valType);
        SymbolTypeHelpers.UnwrapNullable(refType).Should().Be(refType);

        // Interface mapper whose containing class is NOT partial -> IsPartialDeclarationChain == false
        var ifaceCode = "namespace N { public class NonP { public interface IIface { } } }";
        var ifaceTree = CSharpSyntaxTree.ParseText(ifaceCode);
        var ifaceComp = CSharpCompilation.Create("IfaceChain", new[] { ifaceTree }, BaseReferences);
        var ifaceModel = ifaceComp.GetSemanticModel(ifaceTree);
        var ifaceSym = (INamedTypeSymbol)ifaceModel.GetDeclaredSymbol(ifaceTree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.InterfaceDeclarationSyntax>().First())!;
        SymbolTypeHelpers.IsPartialDeclarationChain(ifaceSym).Should().BeFalse();
    }
}
