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

public class MutationTargetedRound2Tests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    private static CSharpCompilation CreateComp(string code, string assemblyName = "Round2Mut", string path = "Round2.cs")
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: path);
        return CSharpCompilation.Create(
            assemblyName,
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    // 1. CodeEmitter: Nullable<T>, jagged/multi-rank arrays, interface & static paths
    [Fact]
    public void CodeEmitter_WhenNullableFormatsJaggedArraysAndConverterCollisionsPresent_ShouldEmitExactCSharp()
    {
        var nullableFqnType = new TypeReference("global::System.Nullable<global::App.MyStruct>", true, false, true);
        var alreadyQMarkType = new TypeReference("global::App.Dto?", true, false, false);
        var plainNullableType = new TypeReference("global::App.Dto", true, false, false);

        var jagged2DStrategy = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "int[,]",
            "int[,]",
            IsArray: true,
            IsList: false,
            IsImmutableArray: false,
            SourceIsArray: true,
            SourceHasCount: false);

        var nullableJagged2DTarget = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "int[,]?",
            "int[,]?",
            IsArray: true,
            IsList: false,
            IsImmutableArray: false,
            SourceIsArray: true,
            SourceHasCount: false,
            IsTargetNullable: true);

        var propNullStruct = new MemberMapping(
            "Inner",
            "Inner",
            new ConversionStrategy.BuiltinConversion("({0}).Val"),
            CustomSourceExpression: "source.Inner.Val");

        var methodNullableStructToNonNull = new MethodMapping(
            "MapStruct",
            nullableFqnType,
            new TypeReference("global::App.MyDto", false, false, false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { propNullStruct }.AsEquatableArray(),
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "source");

        var methodNullableStructToNull = new MethodMapping(
            "MapNullableStruct",
            nullableFqnType,
            alreadyQMarkType,
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "source");

        var methodJagged = new MethodMapping(
            "MapJagged",
            plainNullableType,
            alreadyQMarkType,
            new ConstructionStrategy.ObjectInitializer(),
            new[]
            {
                new MemberMapping("Grid", "Grid", jagged2DStrategy),
                new MemberMapping("NullGrid", "NullGrid", nullableJagged2DTarget)
            }.AsEquatableArray(),
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "source");

        var methodConvCollision = new MethodMapping(
            "MapConv",
            plainNullableType,
            alreadyQMarkType,
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "global::App.Conv",
            ParameterName: "__converter_1");

        var methodStaticFieldConv = new MethodMapping(
            "MapFieldConv",
            plainNullableType,
            alreadyQMarkType,
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverterField: "_fieldConv",
            ParameterName: "source");

        var instanceMapper = new TypeMapping(
            "App",
            "MyMapper",
            false,
            new[] { methodNullableStructToNonNull, methodNullableStructToNull, methodJagged, methodConvCollision, methodStaticFieldConv }.AsEquatableArray());

        var code = CodeEmitter.GenerateSourceCode(instanceMapper);
        code.Should().Contain("global::App.MyDto MapStruct(global::System.Nullable<global::App.MyStruct> source)");
        code.Should().Contain("if (!source.HasValue) throw new global::System.ArgumentNullException(nameof(source));");
        code.Should().Contain("var __srcVal = source.Value;");
        code.Should().Contain("Inner = (__srcVal.Inner.Val).Val");
        code.Should().Contain("global::App.Dto? MapNullableStruct(global::System.Nullable<global::App.MyStruct> source)");
        code.Should().Contain("if (!source.HasValue) return null;");
        code.Should().Contain("new int[source.Grid.Length][,]");
        code.Should().Contain("int[,]?[]? _col2 = null;");
        code.Should().Contain("_col2 = new int[source.NullGrid.Length][,];");
        code.Should().Contain("private static readonly global::App.Conv __converter_2 = new global::App.Conv();");
        code.Should().Contain("return __converter_2.Convert(__converter_1);");
        code.Should().Contain("return this._fieldConv.Convert(source);");

        // Static mapper with CustomConverterField omits 'this.'
        var staticMapper = new TypeMapping(
            "App",
            "StaticConvMapper",
            true,
            new[] { methodStaticFieldConv }.AsEquatableArray());
        var staticCode = CodeEmitter.GenerateSourceCode(staticMapper);
        staticCode.Should().Contain("return _fieldConv.Convert(source);");
        staticCode.Should().NotContain("this._fieldConv");

        // Interface naming: Ilower -> IlowerImpl (not lowerImpl), I -> IImpl
        var ilower = new TypeMapping("App", "Ilower", false, EquatableArray<MethodMapping>.Empty, IsInterface: true);
        var isingle = new TypeMapping("App", "I", false, EquatableArray<MethodMapping>.Empty, IsInterface: true);
        CodeEmitter.GenerateSourceCode(ilower).Should().Contain("public class IlowerImpl : Ilower");
        CodeEmitter.GenerateSourceCode(isingle).Should().Contain("public class IImpl : I");

        // End-to-end 3D jagged array compilation & execution
        string jaggedSource = @"
namespace JaggedTest;
public class Src { public int[][][] Cube { get; set; } = System.Array.Empty<int[][]>(); }
public class Dst { public long[][][] Cube { get; set; } = System.Array.Empty<long[][]>(); }
[Mapper]
public partial class JaggedMapper
{
    public partial Dst Map(Src s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(jaggedSource, asm =>
        {
            var mapper = Activator.CreateInstance(asm.GetType("JaggedTest.JaggedMapper")!)!;
            var srcType = asm.GetType("JaggedTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Cube")!.SetValue(src, new[] { new[] { new[] { 5, 6 } } });
            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            var cube = (long[][][])dst.GetType().GetProperty("Cube")!.GetValue(dst)!;
            cube.Length.Should().Be(1);
            cube[0][0].Should().Equal(5L, 6L);
        });
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    // 2. DependencyInjectionEmitter: IlowerMapper + sanitization edge cases
    [Fact]
    public void DependencyInjectionEmitter_WhenInterfaceHasLowercaseSecondCharAndCustomNames_ShouldEmitExpectedOutput()
    {
        var ilowerIface = new TypeMapping("App", "IlowerMapper", false, EquatableArray<MethodMapping>.Empty, IsInterface: true);
        var mappings = ImmutableArray.Create(ilowerIface);

        var optsScoped = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "123.App",
            MethodName: "class",
            ClassName: "123Invalid!",
            Lifetime: 1,
            IsPublic: false,
            HasIServiceCollection: true);

        var scopedCode = DependencyInjectionEmitter.GenerateDISource(mappings, optsScoped)!;
        scopedCode.Should().Contain("internal static class _123Invalid");
        scopedCode.Should().Contain("public static IServiceCollection _class(this IServiceCollection services)");
        scopedCode.Should().Contain("services.TryAddScoped<global::App.IlowerMapper, global::App.IlowerMapperImpl>();");

        var optsTransient = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "123.App",
            MethodName: null,
            ClassName: null,
            Lifetime: 2,
            IsPublic: true,
            HasIServiceCollection: true);

        var transientCode = DependencyInjectionEmitter.GenerateDISource(mappings, optsTransient)!;
        transientCode.Should().Contain("public static class _123AppMapperServiceCollectionExtensions");
        transientCode.Should().Contain("public static IServiceCollection Add_123AppMappers(this IServiceCollection services)");
        transientCode.Should().Contain("services.TryAddTransient<global::App.IlowerMapper, global::App.IlowerMapperImpl>();");
    }

    // 3. MemberResolutionEngine: explicit & implicit interface [MapperIgnore] + paths
    [Fact]
    public void MemberResolutionEngine_WhenExplicitAndImplicitInterfaceIgnoreAndPathsTested_ShouldResolveAccurately()
    {
        string code = @"
using EricksonLopez.Mapper;

namespace MemberEngineDirect;

public interface ISecret
{
    [MapperIgnore]
    string Token { get; }

    [MapperIgnore]
    string ExplicitToken { get; }

    string PublicProp { get; }
}

public class BaseDoc
{
    [MapperIgnore]
    public virtual string BaseHidden { get; set; } = string.Empty;
}

public class User : BaseDoc, ISecret
{
    public string Token { get; set; } = string.Empty;
    string ISecret.ExplicitToken => string.Empty;
    public string PublicProp { get; set; } = string.Empty;
    public override string BaseHidden { get; set; } = string.Empty;
}

public class ExplicitAttrHolder : ISecret
{
    public string Token { get; set; } = string.Empty;
    [MapperIgnore]
    string ISecret.ExplicitToken => string.Empty;
    public string PublicProp { get; set; } = string.Empty;
}
";
        var comp = CreateComp(code);
        var user = comp.GetTypeByMetadataName("MemberEngineDirect.User")!;
        var explicitHolder = comp.GetTypeByMetadataName("MemberEngineDirect.ExplicitAttrHolder")!;

        MemberResolutionEngine.HasMapperIgnore(user.GetMembers("Token").Single()).Should().BeTrue();
        MemberResolutionEngine.HasMapperIgnore(user.GetMembers("BaseHidden").Single()).Should().BeTrue();
        MemberResolutionEngine.HasMapperIgnore(user.GetMembers("PublicProp").Single()).Should().BeFalse();

        var explicitProp = user.GetMembers().OfType<IPropertySymbol>().Single(p => p.ExplicitInterfaceImplementations.Length > 0);
        MemberResolutionEngine.HasMapperIgnore(explicitProp).Should().BeTrue();

        var directExplicitProp = explicitHolder.GetMembers().OfType<IPropertySymbol>().Single(p => p.ExplicitInterfaceImplementations.Length > 0);
        MemberResolutionEngine.HasMapperIgnore(directExplicitProp).Should().BeTrue();

        // IsSourcePathIgnored edge cases
        MemberResolutionEngine.IsSourcePathIgnored(null!, new HashSet<string> { "Customer" }).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("", new HashSet<string> { "Customer" }).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Customer", null!).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Customer", new HashSet<string>()).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Customer", new HashSet<string> { "Customer" }).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("Customer.Id", new HashSet<string> { "Customer" }).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("CustomerId", new HashSet<string> { "Customer" }).Should().BeFalse();
    }

    // 4. ConversionStrategyFactory: IDomainPrimitive/IEntityId arities, compilation:null, immutables
    [Fact]
    public void ConversionStrategyFactory_WhenSpecialInterfacesNullCompilationAndImmutablesUsed_ShouldReturnExpectedStrategies()
    {
        string code = @"
using System;
using System.Collections.Immutable;
using EricksonLopez.Mapper;

namespace FactoryEdgeTest
{
    public interface IDomainPrimitive { }
    public interface IDomainPrimitive<T> { }
    public interface IDomainPrimitive<A, B, C> { }
    public interface IEntityId { }
    public interface IEntityId<T> { }
    public interface IEntityId<A, B, C> { }

    public class NonGenericDp : IDomainPrimitive { public int Value { get; } public NonGenericDp(int v) => Value = v; }
    public class OneArgDp : IDomainPrimitive<int> { public int Value { get; } public OneArgDp(int v) => Value = v; }
    public class ThreeArgDp : IDomainPrimitive<int, string, bool> { public int Value { get; } public ThreeArgDp(int v) => Value = v; }

    public class NonGenericEid : IEntityId { public Guid Value { get; } public NonGenericEid(Guid v) => Value = v; }
    public class OneArgEid : IEntityId<Guid> { public Guid Value { get; } public OneArgEid(Guid v) => Value = v; }
    public class ThreeArgEid : IEntityId<int, string, bool> { public int Value { get; } public ThreeArgEid(int v) => Value = v; }

    [ValueObject]
    public class VoPrivCtor
    {
        public int Value { get; }
        private VoPrivCtor(int v) => Value = v;
        public static VoPrivCtor Create(int v) => new VoPrivCtor(v);
    }

    [ValueObject]
    public class VoInternalCtor
    {
        public int Value { get; }
        internal VoInternalCtor(int v) => Value = v;
    }

    public class ImmHolder
    {
        public IImmutableList<int> ImmList { get; set; } = ImmutableList<int>.Empty;
        public IImmutableSet<int> ImmSet { get; set; } = ImmutableHashSet<int>.Empty;
        public IImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
        public ImmutableArray<int> ImmArr { get; set; }
    }
}
";
        var comp = CreateComp(code);
        var intSym = comp.GetSpecialType(SpecialType.System_Int32);
        var guidSym = comp.GetTypeByMetadataName("System.Guid")!;
        var emptyMethods = new List<IMethodSymbol>();

        // 1. IDomainPrimitive must ONLY match 2-arg generic where TypeArgs[0] == self; 0/1/3-arg must NOT match
        foreach (var name in new[] { "NonGenericDp", "OneArgDp", "ThreeArgDp", "ThreeArgEid" })
        {
            var diags = new List<Models.DiagnosticInfo>();
            var sym = comp.GetTypeByMetadataName($"FactoryEdgeTest.{name}")!;
            ConversionStrategyFactory.GetConversionStrategy(intSym, sym, emptyMethods, diags, Location.None, "P", true)
                .Should().BeOfType<ConversionStrategy.Unsupported>($"{name} must not trigger ValueObject wrapping");
        }

        // 2. Non-generic IEntityId & 1-arg IEntityId<Guid> DO match
        foreach (var name in new[] { "NonGenericEid", "OneArgEid" })
        {
            var diags = new List<Models.DiagnosticInfo>();
            var sym = comp.GetTypeByMetadataName($"FactoryEdgeTest.{name}")!;
            ConversionStrategyFactory.GetConversionStrategy(guidSym, sym, emptyMethods, diags, Location.None, "P", true)
                .Should().BeOfType<ConversionStrategy.ValueObjectMapping>($"{name} must match IEntityId");
        }

        // 3. compilation: null fallback in IsAccessible checks DeclaredAccessibility == Public
        var voPrivCtor = comp.GetTypeByMetadataName("FactoryEdgeTest.VoPrivCtor")!;
        var voInternalCtor = comp.GetTypeByMetadataName("FactoryEdgeTest.VoInternalCtor")!;
        var dPriv = new List<Models.DiagnosticInfo>();
        var sPriv = ConversionStrategyFactory.GetConversionStrategy(intSym, voPrivCtor, emptyMethods, dPriv, Location.None, "P", true, compilation: null, mapperSymbol: null);
        sPriv.Should().BeOfType<ConversionStrategy.ValueObjectMapping>().Which.Kind.Should().Be(3);

        var dInt = new List<Models.DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(intSym, voInternalCtor, emptyMethods, dInt, Location.None, "P", true, compilation: null, mapperSymbol: null)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        // 4. Exact same immutable collection interfaces -> DirectAssignment
        var immHolder = comp.GetTypeByMetadataName("FactoryEdgeTest.ImmHolder")!;
        foreach (var propName in new[] { "ImmList", "ImmSet", "ImmDict", "ImmArr" })
        {
            var propType = ((IPropertySymbol)immHolder.GetMembers(propName).Single()).Type;
            ConversionStrategyFactory.GetConversionStrategy(propType, propType, emptyMethods, new List<Models.DiagnosticInfo>(), Location.None, propName, true)
                .Should().BeOfType<ConversionStrategy.DirectAssignment>();
        }
    }

    // 5. EnumAttributeHelper & MethodSignatureCollector overrides & direct conversions
    [Fact]
    public void MethodSignatureCollectorAndEnumHelper_WhenClassOverridesDefaultsAndDirectMethodErrorsOccur_ShouldApplyAndEmit()
    {
        string code = @"
using System;
using EricksonLopez.Mapper;

[assembly: MapperDefaults(EnumMappingStrategy = EnumMappingStrategy.ByValue, EnumIgnoreCase = true, StrictMapping = false)]

namespace CollectorOverrideTest
{
    public enum SrcColor { red = 1, green = 2 }
    public enum DstColor { Red = 10, Green = 20 }

    [Mapper]
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = false)]
    public partial class OverrideDefaultsMapper
    {
        [MapEnumValue(SrcColor.red, ""Red"")]
        [MapEnumValue(""green"", DstColor.Green)]
        public partial DstColor MapWithExplicit(SrcColor s);

        public partial DstColor MapStrictByNameCaseSensitive(SrcColor s);

        public partial long MapNullableDirect(int? x);

        public partial DateOnly MapUnsupportedDirect(int x);

        public partial int AlreadyImplementedBadArity(int a, int b);
        public partial int AlreadyImplementedBadArity(int a, int b) => a + b;
    }
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(code, verifyEmittedCodeCompiles: false);
        // MapStrictByNameCaseSensitive inherits StrictMapping = false from assembly, IgnoreCase = false from class -> emits ELM014 Warning!
        diags.Should().Contain(d => d.Id == "ELM014" && d.Severity == DiagnosticSeverity.Warning);
        diags.Should().Contain(d => d.Id == "ELM004");
        diags.Should().Contain(d => d.Id == "ELM003");

        // Direct EnumAttributeHelper edge case with < 2 constructor arguments
        var comp = CreateComp("public class A { [System.Obsolete] public void M() {} }");
        var attr = comp.GetTypeByMetadataName("A")!.GetMembers("M").Single().GetAttributes().Single();
        var dict = new Dictionary<string, string>();
        EnumAttributeHelper.ParseMapEnumValue(attr, dict);
        dict.Should().BeEmpty();
    }

    // 6. SymbolTypeHelpers, AttributeValidator, DiagnosticLocationHelper remaining lines
    [Fact]
    public void HelpersAndValidators_WhenTestingBoundaryAndAccessibilityCases_ShouldMatchAllBranches()
    {
        string code = @"
namespace My_Ns.Sub
{
    public class Outer
    {
        public int A { get; set; }
        protected int ProtProp { get; set; }
        protected internal int ProtIntProp { get; set; }
        private protected int PrivProtProp { get; set; }
        private int PrivProp { get; set; }
    }
}
";
        var comp = CreateComp(code);
        var outer = comp.GetTypeByMetadataName("My_Ns.Sub.Outer")!;
        SymbolTypeHelpers.GetAccessibilityModifier(outer).Should().Be("public");
        SymbolTypeHelpers.GetAccessibilityModifier(outer.GetMembers("ProtProp").Single()).Should().Be("protected");
        SymbolTypeHelpers.GetAccessibilityModifier(outer.GetMembers("ProtIntProp").Single()).Should().Be("protected internal");
        SymbolTypeHelpers.GetAccessibilityModifier(outer.GetMembers("PrivProtProp").Single()).Should().Be("private protected");
        SymbolTypeHelpers.GetAccessibilityModifier(outer.GetMembers("PrivProp").Single()).Should().Be("private");

        // AttributeValidator.IsValidExpression boundary inputs
        AttributeValidator.IsValidExpression("new[] { 1, 2 }").Should().BeTrue();
        AttributeValidator.IsValidExpression("new Outer { A = 1 }").Should().BeTrue();
        AttributeValidator.IsValidExpression("a = 1").Should().BeFalse();
        AttributeValidator.IsValidExpression("1 + ;").Should().BeFalse();
        AttributeValidator.IsValidExpression("public int").Should().BeFalse();
        AttributeValidator.IsValidExpression("(1 + 2").Should().BeFalse();

        // DiagnosticLocationHelper.RehydrateLocation boundary lines (LinePosition requires >= 0)
        var tree = CSharpSyntaxTree.ParseText("class A {}\nclass B {}", path: "Bounds.cs");
        var boundsComp = CSharpCompilation.Create("Bounds", new[] { tree });
        var text = tree.GetText();

        var exactLastLine = new DiagnosticInfo("ELM001", "T", "M", "C", 3, true, "Bounds.cs", text.Lines.Count - 1, 0, EquatableArray<string>.Empty, 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(exactLastLine, boundsComp, CancellationToken.None).GetLineSpan().StartLinePosition.Line.Should().Be(text.Lines.Count - 1);

        var pastLastLine = new DiagnosticInfo("ELM001", "T", "M", "C", 3, true, "Bounds.cs", text.Lines.Count, 0, EquatableArray<string>.Empty, 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(pastLastLine, boundsComp, CancellationToken.None).SourceSpan.Should().Be(new TextSpan(0, 0));

        // PolymorphismResolver: ServiceDog : Dog covered when Dog is mapped -> ELM011 suppressed
        string polySource = @"
using EricksonLopez.Mapper;
namespace PolyHierarchyCov
{
    public abstract class Animal { public string Name { get; set; } = string.Empty; }
    public class Dog : Animal { public string Breed { get; set; } = string.Empty; }
    public class ServiceDog : Dog { public string Badge { get; set; } = string.Empty; }
    public abstract class AnimalDto { public string Name { get; set; } = string.Empty; }
    public class DogDto : AnimalDto { public string Breed { get; set; } = string.Empty; }

    [Mapper]
    public partial class CoveredHierarchyMapper
    {
        [MapDerivedType(typeof(Dog), typeof(DogDto))]
        public partial AnimalDto Map(Animal a);
        public partial DogDto MapDog(Dog d);
    }
}
";
        var (polyDiags, _, _) = GeneratorTestHelper.RunGenerator(polySource, verifyEmittedCodeCompiles: true);
        polyDiags.Where(d => d.Id == "ELM011").Should().BeEmpty();
    }

    // 7. CrossMapperCycleScanner unmatched destination property in external mapper
    [Fact]
    public void CrossMapperCycleScanner_WhenExternalMapperHasUnmatchedDestinationProperty_ShouldSkipGracefully()
    {
        string code = @"
using EricksonLopez.Mapper;

namespace ExtUnmatchedTest;

public class Leaf { public int V { get; set; } }
public class LeafDto { public int V { get; set; } }
public class ExtSrc { public int Known { get; set; } }
public class ExtDst { public int Known { get; set; } public LeafDto UnmatchedLeaf { get; set; } = new(); }

[Mapper(StrictMapping = false)]
public partial class ExternalMapper
{
    public partial ExtDst MapExt(ExtSrc s);
    public partial LeafDto MapLeaf(Leaf l);
}

[Mapper]
public partial class RootMapper
{
    private readonly ExternalMapper _ext = new();

    public partial LeafDto MapRoot(Leaf l);

    public void Helper(ExtSrc s)
    {
        _ext.MapExt(s);
    }
}
";
        var comp = CreateComp(code);
        var rootMapper = comp.GetTypeByMetadataName("ExtUnmatchedTest.RootMapper")!;
        var rootMethods = rootMapper.GetMembers().OfType<IMethodSymbol>().Where(m => m.IsPartialDefinition).ToList();

        var edges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapper, rootMethods, comp, CancellationToken.None);
        edges.Should().ContainKey("Helper(global::ExtUnmatchedTest.ExtSrc)");
        edges["Helper(global::ExtUnmatchedTest.ExtSrc)"].Should().Contain("global::ExtUnmatchedTest.ExternalMapper::MapExt(global::ExtUnmatchedTest.ExtSrc)");
        // UnmatchedLeaf has no matching source property in ExtSrc -> no edge from MapExt to MapLeaf
        edges.Should().NotContainKey("global::ExtUnmatchedTest.ExternalMapper::MapExt(global::ExtUnmatchedTest.ExtSrc)");
    }
}
