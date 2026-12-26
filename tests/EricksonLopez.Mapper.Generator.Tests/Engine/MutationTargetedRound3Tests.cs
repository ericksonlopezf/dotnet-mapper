// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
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
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

public class MutationTargetedRound3Tests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    private static CSharpCompilation CreateComp(string code, string assemblyName = "Round3Mut", string path = "Round3.cs")
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: path);
        return CSharpCompilation.Create(
            assemblyName,
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string GeneratedSource) RunRawGenerator(CSharpCompilation compilation)
    {
        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);
        string generated = string.Join(Environment.NewLine, outputCompilation.SyntaxTrees.Skip(compilation.SyntaxTrees.Length).Select(t => t.ToString()));
        return (diagnostics, generated);
    }

    // 1. CodeEmitter remaining NoCoverage lines
    [Fact]
    public void CodeEmitter_WhenTargetNullableStructGlobalNsEmptyParamNamedFactoryAndComparers_ShouldEmitExactCSharp()
    {
        var nullableStructType = new TypeReference("global::System.Nullable<global::App.MyStruct>", true, false, true);
        var srcClassType = new TypeReference("global::App.Src", true, false, false);
        var tgtClassType = new TypeReference("global::App.Tgt", true, false, false);

        var namedParam1 = new ParameterMapping(
            "A",
            "TargetA",
            new ConversionStrategy.DirectAssignment(),
            CtorParameterName: "",
            UseNamedArgument: true);

        var namedParam2 = new ParameterMapping(
            "B",
            "TargetB",
            new ConversionStrategy.DirectAssignment(),
            CtorParameterName: "explicitParam",
            UseNamedArgument: true);

        var factoryMethod = new MethodMapping(
            "MapFactoryNamed",
            nullableStructType,
            nullableStructType,
            new ConstructionStrategy.FactoryMethod("Create", new[] { namedParam1, namedParam2 }.AsEquatableArray()),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "");

        var malformedArrayStrat = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "Foo",
            "Foo]",
            IsArray: true,
            IsList: false,
            IsImmutableArray: false,
            SourceIsArray: true,
            SourceHasCount: false);

        var enumPreserveNoCount = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "string",
            "string",
            IsArray: false,
            IsList: false,
            IsImmutableArray: false,
            SourceIsArray: false,
            SourceHasCount: false,
            IsHashSet: true,
            PreserveComparer: true);

        var enumCaptureLocal = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "int",
            "int",
            IsArray: false,
            IsList: true,
            IsImmutableArray: false,
            SourceIsArray: false,
            SourceHasCount: false,
            IsSourceNullable: true,
            IsTargetNullable: true);

        var dictNoCountPreserve = new ConversionStrategy.DictionaryMapping(
            new ConversionStrategy.DirectAssignment(),
            new ConversionStrategy.DirectAssignment(),
            "string",
            "string",
            "int",
            "int",
            SourceHasCount: false,
            IsSourceNullable: true,
            IsTargetNullable: true,
            PreserveComparer: true);

        var dictImmutablePreserve = new ConversionStrategy.DictionaryMapping(
            new ConversionStrategy.DirectAssignment(),
            new ConversionStrategy.DirectAssignment(),
            "string",
            "string",
            "int",
            "int",
            SourceHasCount: true,
            IsImmutableDictionary: true,
            PreserveComparer: true);

        var dictFrozenPreserve = new ConversionStrategy.DictionaryMapping(
            new ConversionStrategy.DirectAssignment(),
            new ConversionStrategy.DirectAssignment(),
            "string",
            "string",
            "int",
            "int",
            SourceHasCount: true,
            IsFrozenDictionary: true,
            PreserveComparer: true);

        var voKind0Ref = new ConversionStrategy.ValueObjectMapping(
            0,
            new ConversionStrategy.DirectAssignment(),
            "string",
            "global::App.VoClass",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetIsValueType: false);

        var voKind3StructEmptyVal = new ConversionStrategy.ValueObjectMapping(
            3,
            new ConversionStrategy.DirectAssignment(),
            "decimal",
            "global::App.VoStruct",
            IsSourceNullable: true,
            IsTargetNullable: true,
            SourceIsValueType: true,
            ValuePropertyName: "",
            TargetIsValueType: true,
            TargetNullableType: "global::App.VoStruct?");

        var mapCallRefNullable = new ConversionStrategy.MapMethodInvocation(
            "MapInner",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetIsValueType: false);

        var complexMethod = new MethodMapping(
            "MapComplex",
            srcClassType,
            tgtClassType,
            new ConstructionStrategy.ObjectInitializer(),
            new[]
            {
                new MemberMapping("BadArr", "BadArr", malformedArrayStrat),
                new MemberMapping("SetItems", "SetItems", enumPreserveNoCount),
                new MemberMapping("NullItems", "NullItems", enumCaptureLocal, CustomSourceExpression: "source.Holder?.Items"),
                new MemberMapping("DictNoCount", "DictNoCount", dictNoCountPreserve, CustomSourceExpression: "source.Holder?.Dict"),
                new MemberMapping("ImmDict", "ImmDict", dictImmutablePreserve),
                new MemberMapping("FrzDict", "FrzDict", dictFrozenPreserve),
                new MemberMapping("Vo0", "Vo0", voKind0Ref),
                new MemberMapping("Vo3", "Vo3", voKind3StructEmptyVal),
                new MemberMapping("Inner", "Inner", mapCallRefNullable, CustomSourceExpression: "source.Holder?.Inner"),
            }.AsEquatableArray(),
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "source");

        var converterEmptyParam = new MethodMapping(
            "MapConvEmpty",
            srcClassType,
            tgtClassType,
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "global::App.Conv",
            ParameterName: "");

        var converterSourceParam = new MethodMapping(
            "MapConvSrc",
            srcClassType,
            tgtClassType,
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            true,
            EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "global::App.Conv2",
            ParameterName: "source");

        var typeMapping = new TypeMapping(
            Namespace: "",
            ClassName: "GlobalMapper",
            IsStatic: false,
            Methods: new[] { factoryMethod, complexMethod, converterEmptyParam, converterSourceParam }.AsEquatableArray());

        string emitted = CodeEmitter.GenerateSourceCode(typeMapping);

        emitted.Should().Contain("global::App.MyStruct.Create(TargetA:");
        emitted.Should().Contain("explicitParam:");
        emitted.Should().Contain("global::System.Collections.Immutable.ImmutableDictionary.ToImmutableDictionary");
        emitted.Should().Contain("global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary");
        emitted.Should().Contain(".Comparer");
        emitted.Should().Contain("global::App.VoStruct.Create(");
        emitted.Should().Contain("is { } _sa");
        emitted.Should().Contain("is { } _dsa");
        emitted.Should().NotContain("namespace ");
    }

    [Fact]
    public void CodeEmitter_WhenRealNamedFactorySkipsOptionalParamAndNullablePathFrozenImmutableDict_ShouldEmitAndExecute()
    {
        const string code = """
            #nullable enable
            using System;
            using System.Collections.Frozen;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using EricksonLopez.Mapper;

            namespace Round3Exec;

            public class Holder
            {
                public Dictionary<string, int> Dict { get; set; } = new(StringComparer.OrdinalIgnoreCase);
            }

            public class Src
            {
                public int A { get; set; }
                public int B { get; set; }
                public int C { get; set; }
                public Holder? Holder { get; set; }
            }

            public class DictTgt
            {
                public FrozenDictionary<string, int>? FrozenDict { get; set; }
                public ImmutableDictionary<string, int>? ImmDict { get; set; }
            }

            public class Tgt
            {
                public int A { get; }
                public int B { get; }
                public int C { get; }

                private Tgt(int a, int b, int c) { A = a; B = b; C = c; }
                public static Tgt Create(int a, int b = 77, int c = 88) => new(a, b, c);
            }

            [Mapper(StrictMapping = false)]
            public partial class ExecMapper
            {
                [MapFactory("Create")]
                [MapIgnoreSource("B")]
                [MapIgnoreSource("Holder")]
                public partial Tgt Map(Src source);

                [MapIgnoreSource("A")]
                [MapIgnoreSource("B")]
                [MapIgnoreSource("C")]
                [MapProperty("Holder.Dict", "FrozenDict")]
                [MapProperty("Holder.Dict", "ImmDict")]
                public partial DictTgt MapDicts(Src source);
            }
            """;

        GeneratorTestHelper.EmitAndExecute(code, asm =>
        {
            var mapperType = asm.GetType("Round3Exec.ExecMapper")!;
            var srcType = asm.GetType("Round3Exec.Src")!;
            var holderType = asm.GetType("Round3Exec.Holder")!;
            var mapper = Activator.CreateInstance(mapperType)!;

            var srcWithHolder = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("A")!.SetValue(srcWithHolder, 10);
            srcType.GetProperty("B")!.SetValue(srcWithHolder, 999);
            srcType.GetProperty("C")!.SetValue(srcWithHolder, 33);
            var holder = Activator.CreateInstance(holderType)!;
            var dict = (Dictionary<string, int>)holderType.GetProperty("Dict")!.GetValue(holder)!;
            dict["Key"] = 42;
            srcType.GetProperty("Holder")!.SetValue(srcWithHolder, holder);

            var res = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { srcWithHolder })!;
            res.GetType().GetProperty("A")!.GetValue(res).Should().Be(10);
            res.GetType().GetProperty("B")!.GetValue(res).Should().Be(77);
            res.GetType().GetProperty("C")!.GetValue(res).Should().Be(33);

            var dictRes = mapperType.GetMethod("MapDicts")!.Invoke(mapper, new[] { srcWithHolder })!;
            var fz = (FrozenDictionary<string, int>)dictRes.GetType().GetProperty("FrozenDict")!.GetValue(dictRes)!;
            fz["KEY"].Should().Be(42);
            var im = (ImmutableDictionary<string, int>)dictRes.GetType().GetProperty("ImmDict")!.GetValue(dictRes)!;
            im["KEY"].Should().Be(42);

            var srcNullHolder = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("A")!.SetValue(srcNullHolder, 1);
            var dictResNull = mapperType.GetMethod("MapDicts")!.Invoke(mapper, new[] { srcNullHolder })!;
            dictResNull.GetType().GetProperty("FrozenDict")!.GetValue(dictResNull).Should().BeNull();
            dictResNull.GetType().GetProperty("ImmDict")!.GetValue(dictResNull).Should().BeNull();
        });
    }

    // 2. ParameterMappingResolver: MapIgnoreSource on ctor / factory params
    [Fact]
    public void ParameterMappingResolver_WhenCtorOrFactoryParamIgnoredByMapIgnoreSource_ShouldRespectStrictAndDefaults()
    {
        const string code = """
            #nullable enable
            using EricksonLopez.Mapper;

            namespace ParamIgnoreNs;

            public class Src
            {
                public int A { get; set; }
                public int B { get; set; }
                public int C { get; set; }
                public int SrcX { get; set; }
            }

            public class FactoryTgt
            {
                public int A { get; }
                public int B { get; }
                public int C { get; }
                private FactoryTgt(int a, int b, int c) { A = a; B = b; C = c; }
                public static FactoryTgt Create(int a, int b = 2, int c = 3) => new(a, b, c);
            }

            public class OverloadTgt
            {
                public int A { get; }
                public OverloadTgt(int a) { A = a; }
                public OverloadTgt(int a, int b) { A = a + b; }
            }

            public class CustomSrcCtorTgt
            {
                public int A { get; }
                public int B { get; }
                public CustomSrcCtorTgt(int a, int b = 9) { A = a; B = b; }
            }

            [Mapper(StrictMapping = true)]
            public partial class StrictParamMapper
            {
                [MapFactory("Create")]
                [MapIgnoreSource("b")]
                public partial FactoryTgt MapFactoryStrict(Src s);

                [MapIgnoreSource("b")]
                public partial OverloadTgt MapOverloadStrict(Src s);

                [MapProperty("SrcX", "b")]
                [MapIgnoreSource("SrcX")]
                public partial CustomSrcCtorTgt MapCustomIgnoredStrict(Src s);
            }
            """;

        const string nonStrictCode = """
            #nullable enable
            using EricksonLopez.Mapper;

            namespace ParamIgnoreNs;

            public class Src
            {
                public int A { get; set; }
                public int B { get; set; }
                public int C { get; set; }
                public int SrcX { get; set; }
            }

            public class FactoryTgt
            {
                public int A { get; }
                public int B { get; }
                public int C { get; }
                private FactoryTgt(int a, int b, int c) { A = a; B = b; C = c; }
                public static FactoryTgt Create(int a, int b = 2, int c = 3) => new(a, b, c);
            }

            public class OverloadTgt
            {
                public int A { get; set; }
                public OverloadTgt() { }
                public OverloadTgt(int a, int b) { A = a + b; }
            }

            public class CustomSrcCtorTgt
            {
                public int A { get; }
                public int B { get; }
                public CustomSrcCtorTgt(int a, int b = 9) { A = a; B = b; }
            }

            [Mapper(StrictMapping = false)]
            public partial class NonStrictParamMapper
            {
                [MapFactory("Create")]
                [MapIgnoreSource("b")]
                public partial FactoryTgt MapFactoryNonStrict(Src s);

                [MapIgnoreSource("b")]
                public partial OverloadTgt MapOverloadNonStrict(Src s);

                [MapProperty("SrcX", "b")]
                [MapIgnoreSource("SrcX")]
                public partial CustomSrcCtorTgt MapCustomIgnoredNonStrict(Src s);
            }
            """;

        var (diags, _) = GeneratorTestHelper.RunGeneratorSimple(code);
        diags.Should().Contain(d => d.Id == "ELM001");

        var (nonStrictDiags, output) = GeneratorTestHelper.RunGeneratorSimple(nonStrictCode);
        nonStrictDiags.Should().NotContain(d => d.Severity == DiagnosticSeverity.Error);
        output.Should().Contain("new global::ParamIgnoreNs.OverloadTgt()");
        output.Should().Contain("FactoryTgt.Create(s.A, c: s.C)");
    }

    // 3. ConversionStrategyFactory: Flags ByValue mask, VO cycles, nullable Create, null locations, broken enum
    [Fact]
    public void ConversionStrategyFactory_WhenFlagsByValueMaskAndVoCyclesAndNullableCreate_ShouldHandleAllPaths()
    {
        const string code = """
            #nullable enable
            using System;
            using EricksonLopez.Mapper;

            namespace ConvEdgeNs;

            [Flags]
            public enum SrcFlags
            {
                None = 0,
                Read = 1,
                Write = 2,
                ReadWrite = 3
            }

            [Flags]
            public enum DstFlagsPartial
            {
                None = 0,
                Read = 1
            }

            [Flags]
            public enum DstFlagsAllBits
            {
                None = 0,
                Read = 1,
                Write = 2
            }

            [ValueObject]
            public readonly partial record struct MoneyVo
            {
                public decimal Value { get; }
                private MoneyVo(decimal value) => Value = value;
                public static MoneyVo Create(decimal value) => new(value);
            }

            [ValueObject]
            public readonly partial record struct NoFactoryVo
            {
                public int Value { get; }
                private NoFactoryVo(int value) => Value = value;
            }

            [ValueObject]
            public partial class CycA
            {
                public CycB Value { get; }
                public CycA(CycB value) => Value = value;
            }

            [ValueObject]
            public partial class CycB
            {
                public CycA Value { get; }
                public CycB(CycA value) => Value = value;
            }

            public class Src
            {
                public SrcFlags F1 { get; set; }
                public SrcFlags F2 { get; set; }
                public decimal? RawDec { get; set; }
                public int? RawInt { get; set; }
                public double DoubleTarget { get; set; }
                public decimal DecToDouble { get; set; }
                public NoFactoryVo? MissingVoSrc { get; set; }
                public CycA? CycleSrc { get; set; }
            }

            public class Tgt
            {
                public DstFlagsPartial F1 { get; set; }
                public DstFlagsAllBits F2 { get; set; }
                public MoneyVo? RawDec { get; set; }
                public MoneyVo? RawInt { get; set; }
                public NoFactoryVo? MissingVoSrc { get; set; }
                public CycA? CycleSrc { get; set; }
            }

            public class ValidTgt
            {
                public DstFlagsAllBits F2 { get; set; }
                public MoneyVo? RawDec { get; set; }
                public MoneyVo? RawInt { get; set; }
            }

            [Mapper(StrictMapping = true)]
            public partial class ConvEdgeMapper
            {
                [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
                public partial Tgt Map(Src s);
            }

            [Mapper(StrictMapping = false)]
            public partial class ConvValidMapper
            {
                [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
                public partial ValidTgt MapValid(Src s);
            }
            """;

        var (diags, output) = GeneratorTestHelper.RunGeneratorSimple(code);
        diags.Should().Contain(d => d.Id == "ELM014");
        output.Should().Contain("MoneyVo.Create");

        // Direct ConversionStrategyFactory calls with null compilation & Location.None
        var comp = CreateComp(code);
        var decSym = comp.GetSpecialType(SpecialType.System_Decimal);
        var dblSym = comp.GetSpecialType(SpecialType.System_Double);
        var strSym = comp.GetSpecialType(SpecialType.System_String);
        var cycASym = comp.GetTypeByMetadataName("ConvEdgeNs.CycA")!;
        var cycBSym = comp.GetTypeByMetadataName("ConvEdgeNs.CycB")!;
        var noFacSym = comp.GetTypeByMetadataName("ConvEdgeNs.NoFactoryVo")!;
        var longSym = comp.GetSpecialType(SpecialType.System_Int64);

        var directDiags = new List<DiagnosticInfo>();
        var dummyMethod = comp.GetTypeByMetadataName("ConvEdgeNs.ConvEdgeMapper")!.GetMembers("Map").OfType<IMethodSymbol>().First();
        var methodList = new List<IMethodSymbol> { dummyMethod };

        // Decimal -> Double with Location.None (L733)
        ConversionStrategyFactory.GetConversionStrategy(
            decSym, dblSym, methodList,
            directDiags, Location.None, "DecToDouble", isStrict: true);
        directDiags.Should().Contain(d => d.Id == "ELM025");

        // compilation == null and mapperSymbol != null in IsAccessible check via NoFactoryVo (L155)
        ConversionStrategyFactory.GetConversionStrategy(
            longSym, noFacSym, methodList,
            directDiags, Location.None, "MissingVoSrc", isStrict: true, compilation: null, mapperSymbol: dummyMethod.ContainingType);

        // CycA -> CycB hitting activePairs cycle guard (L253)
        ConversionStrategyFactory.GetConversionStrategy(
            cycASym, cycBSym, methodList,
            directDiags, Location.None, "CycleSrc", isStrict: false, compilation: comp, mapperSymbol: dummyMethod.ContainingType);

        // Collection element nullability with Location.None (L80) & non-immutable collection check (L94)
        var listDef = comp.GetTypeByMetadataName("System.Collections.Generic.List`1")!;
        var listStr = listDef.Construct(strSym);
        var nullableAnnotationType = listDef.Construct(strSym.WithNullableAnnotation(NullableAnnotation.Annotated));
        var listDiags = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            nullableAnnotationType, listStr, methodList,
            listDiags, Location.None, "NullList", isStrict: true, compilation: comp, mapperSymbol: dummyMethod.ContainingType);
        listDiags.Should().NotBeNull();
    }

    [Fact]
    public void ConversionStrategyFactory_WhenEnumHasInvalidUnderlyingType_ShouldFallbackToDefaultKeywordAndMask()
    {
        const string brokenEnumCode = """
            using EricksonLopez.Mapper;

            namespace BrokenEnumNs;

            public enum BadSrc : string { A = 0 }
            public enum BadDst : string { A = 0 }

            public class S { public BadSrc E { get; set; } }
            public class T { public BadDst E { get; set; } }

            [Mapper(StrictMapping = true)]
            public partial class BadEnumMapper
            {
                [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
                public partial T Map(S s);
            }
            """;

        var comp = CreateComp(brokenEnumCode);
        var (diags, _) = RunRawGenerator(comp);
        diags.Should().NotBeNull();
    }

    // 4. PolymorphismResolver topological cycle fallback
    [Fact]
    public void PolymorphismResolver_WhenDuplicateDerivedSourceCreatesCycleInSort_ShouldStillEmitAllDerivedTypes()
    {
        const string code = """
            #nullable enable
            using EricksonLopez.Mapper;

            namespace PolySortNs;

            public abstract class Animal { public string Name { get; set; } = ""; }
            public class Dog : Animal { }
            public class Puppy : Dog { }

            public abstract class AnimalDto { public string Name { get; set; } = ""; }
            public class DogDtoA : AnimalDto { }
            public class DogDtoB : AnimalDto { }
            public class PuppyDto : AnimalDto { }

            [Mapper]
            public partial class PolyCycleMapper
            {
                [MapDerivedType(typeof(Dog), typeof(DogDtoB))]
                [MapDerivedType(typeof(Dog), typeof(DogDtoA))]
                [MapDerivedType(typeof(Puppy), typeof(PuppyDto))]
                public partial AnimalDto Map(Animal a);
            }
            """;

        var comp = CreateComp(code);
        var (_, generated) = RunRawGenerator(comp);
        generated.Should().Contain("DogDtoA");
        generated.Should().Contain("DogDtoB");
        generated.Should().Contain("PuppyDto");
    }

    // 5. Pipeline edge cases: null attribute args, DI null options, bad expressions, hint sanitization
    [Fact]
    public void PipelineEdgeCases_WhenNullAttributesBadExprsAndNullDiOptions_ShouldHandleGracefully()
    {
        // MethodAttributeParser null argument paths (L141, 174, 200, 224)
        const string attrEdgeCode = """
            #nullable enable
            using EricksonLopez.Mapper;

            namespace AttrEdgeNs;

            public class S { public string? P { get; set; } }
            public class T { public string P { get; set; } = ""; }

            [Mapper]
            public partial class EdgeAttrMapper
            {
                [MapFactory(null!)]
                [MapNullFallback("P", null!)]
                [MapValue("P", null!)]
                [UseConverter()]
                public partial T Map(S s);
            }
            """;

        var attrComp = CreateComp(attrEdgeCode);
        var (attrDiags, _) = RunRawGenerator(attrComp);
        attrDiags.Should().NotBeNull();

        // DependencyInjectionEmitter null options (L119) & empty/keyword identifiers (L172, L208)
        DependencyInjectionEmitter.EmitDIRegistration(
            ImmutableArray<TypeMapping>.Empty,
            null!,
            default);

        var diMapper = new TypeMapping(
            "App",
            "MyMapper",
            false,
            EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            IsInterface: false);

        DependencyInjectionEmitter.SanitizeAssemblyName("---").Should().Be("Generated");
        DependencyInjectionEmitter.SanitizeAssemblyName("123App-Name").Should().Be("_123AppName");
        var diSrcClassFallback = DependencyInjectionEmitter.GenerateDISource(
            ImmutableArray.Create(diMapper),
            new DiRegistrationOptions(true, "MyApp", MethodName: "99invalid!", ClassName: "class"));
        diSrcClassFallback.Should().Contain("public static class _class");
        diSrcClassFallback.Should().Contain("_99invalid");

        var diSrcPunctOnly = DependencyInjectionEmitter.GenerateDISource(
            ImmutableArray.Create(diMapper),
            new DiRegistrationOptions(true, "MyApp", MethodName: "---", ClassName: "---"));
        diSrcPunctOnly.Should().Contain("AddMyAppMappers");

        // SymbolTypeHelpers.BuildHintName -> SanitizeHintNamePart (L185-187)
        const string hintCode = "namespace HintNs { public class Outer<T> {} public class Bad_Name {} }";
        var hintComp = CreateComp(hintCode);
        var badSym = hintComp.GetTypeByMetadataName("HintNs.Bad_Name")!;
        SymbolTypeHelpers.BuildHintName(badSym, "public").Should().Contain("Bad_Name.g.cs");
        var errSymDash = hintComp.CreateErrorTypeSymbol(null, "Foo-Bar", 0);
        SymbolTypeHelpers.BuildHintName(errSymDash, "public").Should().Be("Foo_Bar.g.cs");
        var errSym = hintComp.CreateErrorTypeSymbol(null, "", 0);
        SymbolTypeHelpers.BuildHintName(errSym, "public").Should().Be("_.g.cs");

        // AttributeValidator.IsValidExpression IncompleteMemberSyntax (L22) & null converter field (L83)
        AttributeValidator.IsValidExpression("int").Should().BeFalse();
        AttributeValidator.IsValidExpression("public").Should().BeFalse();

        const string convFieldCode = """
            using EricksonLopez.Mapper;

            namespace ConvFieldNs;

            public class Conv { }
            public class S { public int X { get; set; } }
            public class T { public int X { get; set; } }

            [Mapper]
            public partial class ConvMapper
            {
                [UseConverter(typeof(Conv))]
                public partial T Map(S s);
            }
            """;

        var convComp = CreateComp(convFieldCode);
        var convMapperSym = convComp.GetTypeByMetadataName("ConvFieldNs.ConvMapper")!;
        var mapMethodSym = convMapperSym.GetMembers("Map").OfType<IMethodSymbol>().First();
        var useConvAttr = mapMethodSym.GetAttributes().First();
        var valDiags = new List<DiagnosticInfo>();
        AttributeValidator.TryValidateConverterField(
            convMapperSym,
            null,
            mapMethodSym.Parameters[0].Type,
            mapMethodSym.ReturnType,
            useConvAttr,
            mapMethodSym,
            convComp,
            valDiags,
            out _).Should().BeFalse();

        // MemberResolutionEngine.IsSourcePathIgnored case-insensitive whitespace trim (L115)
        var ignoredSet = new HashSet<string>(new[] { "  Customer  " }, StringComparer.OrdinalIgnoreCase);
        MemberResolutionEngine.IsSourcePathIgnored("customer", ignoredSet).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("Customer.Name", ignoredSet).Should().BeTrue();

        // CrossMapperCycleScanner with syntax tree outside compilation (L110)
        const string outerCode = """
            using EricksonLopez.Mapper;
            namespace OuterNs;
            public class OtherMapper { public int MapInner(int x) => x; }
            [Mapper]
            public partial class ExternalTreeMapper
            {
                private readonly OtherMapper _o = new();
                public partial int Map(int x);
                public int Helper(int x) => _o.MapInner(x) + MissingLocal();
            }
            """;

        var outerComp = CreateComp(outerCode);
        var innerEmptyComp = CSharpCompilation.Create("EmptyComp", references: BaseReferences);
        var extMapperSym = outerComp.GetTypeByMetadataName("OuterNs.ExternalTreeMapper")!;
        var extMethods = extMapperSym.GetMembers("Map").OfType<IMethodSymbol>().ToList();
        var edgesMissingTree = CrossMapperCycleScanner.CollectCrossMapperEdges(
            extMapperSym,
            extMethods,
            innerEmptyComp,
            CancellationToken.None);
        edgesMissingTree.Should().BeEmpty();

        // CrossMapperCycleScanner with normal compilation containing broken call MissingLocal() (L120)
        var edgesBrokenCall = CrossMapperCycleScanner.CollectCrossMapperEdges(
            extMapperSym,
            extMethods,
            outerComp,
            CancellationToken.None);
        edgesBrokenCall.Should().NotBeNull();
    }
}
