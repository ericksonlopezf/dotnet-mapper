// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

[Trait("Category", "FastAst")]
public sealed class EmitterMutation95GateTests
{
    private const string ServiceCollectionStubSource = @"
namespace Microsoft.Extensions.DependencyInjection
{
    public interface IServiceCollection { }
}
namespace Microsoft.Extensions.DependencyInjection.Extensions
{
    public static class ServiceCollectionDescriptorExtensions
    {
        public static void TryAddSingleton<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class { }
        public static void TryAddSingleton<TService, TImplementation>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where TService : class where TImplementation : class, TService { }
    }
}
";

    private sealed class CallbackReadOnlyDictionary<TValue> : IReadOnlyDictionary<string, TValue>
    {
        private readonly Dictionary<string, TValue> _inner = new(StringComparer.Ordinal);
        private readonly Action<int>? _onTryGetValue;
        private readonly Action<int>? _onGetEnumerator;

        public int TryGetValueCount { get; private set; }
        public int GetEnumeratorCount { get; private set; }

        public CallbackReadOnlyDictionary(Action<int>? onTryGetValue = null, Action<int>? onGetEnumerator = null)
        {
            _onTryGetValue = onTryGetValue;
            _onGetEnumerator = onGetEnumerator;
        }

        public TValue this[string key] => _inner[key];
        public IEnumerable<string> Keys => _inner.Keys;
        public IEnumerable<TValue> Values => _inner.Values;
        public int Count => _inner.Count;
        public bool ContainsKey(string key) => _inner.ContainsKey(key);

        public bool TryGetValue(string key, out TValue value)
        {
            TryGetValueCount++;
            _onTryGetValue?.Invoke(TryGetValueCount);
            return _inner.TryGetValue(key, out value!);
        }

        public IEnumerator<KeyValuePair<string, TValue>> GetEnumerator()
        {
            GetEnumeratorCount++;
            _onGetEnumerator?.Invoke(GetEnumeratorCount);
            return _inner.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void TypePairComparer_WhenComparingAndHashingSymbolPairs_ReturnsExactMultiplyXorHashAndEquality()
    {
        var syntaxTree = CSharpSyntaxTree.ParseText("namespace TestNs { public sealed class Alpha {} public sealed class Beta {} }");
        var compilation = CSharpCompilation.Create(
            "ComparerTestAsm",
            new[] { syntaxTree },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        INamedTypeSymbol alpha = compilation.GetTypeByMetadataName("TestNs.Alpha")!;
        INamedTypeSymbol beta = compilation.GetTypeByMetadataName("TestNs.Beta")!;
        INamedTypeSymbol intType = compilation.GetSpecialType(SpecialType.System_Int32);
        INamedTypeSymbol stringType = compilation.GetSpecialType(SpecialType.System_String);

        var comparer = TypePairComparer.Instance;
        comparer.Equals((alpha, beta), (alpha, beta)).Should().BeTrue();
        comparer.Equals((alpha, beta), (beta, alpha)).Should().BeFalse();
        comparer.Equals((alpha, beta), (alpha, intType)).Should().BeFalse();
        comparer.Equals((intType, beta), (alpha, beta)).Should().BeFalse();

        foreach (var pair in new (ITypeSymbol Source, ITypeSymbol Target)[]
        {
            (alpha, beta),
            (beta, alpha),
            (intType, stringType),
            (alpha, null!),
            (null!, beta)
        })
        {
            int h1 = SymbolEqualityComparer.Default.GetHashCode(pair.Source);
            int h2 = SymbolEqualityComparer.Default.GetHashCode(pair.Target);
            int expected = unchecked((h1 * 397) ^ h2);

            int actual = comparer.GetHashCode(pair);
            actual.Should().Be(expected);
            actual.Should().NotBe(~expected);
        }

        int alphaH1 = SymbolEqualityComparer.Default.GetHashCode(alpha);
        int betaH2 = SymbolEqualityComparer.Default.GetHashCode(beta);
        alphaH1.Should().NotBe(0);
        comparer.GetHashCode((alpha, beta)).Should().NotBe(unchecked((alphaH1 / 397) ^ betaH2));
    }

    [Fact]
    public void DetectCycles_WhenDerivedTypeMappingHasEmptyOrExplicitSourceType_ResolvesMethodDependencyAccurately()
    {
        var baseWithEmptyDerivedSource = TestDataBuilders.CreateMethod("MapBase")
            .WithSourceType("BaseSrc")
            .WithTargetType("BaseDst")
            .AddDerivedType("", "ChildDst", "MapChild")
            .Build();

        var cyclicChild = TestDataBuilders.CreateMethod("MapChild")
            .WithSourceType("ChildSrc")
            .WithTargetType("ChildDst")
            .AddMember("Parent", "Parent", TestDataBuilders.CreateStrategies.Invocation("MapBase"))
            .Build();

        var diagsEmptySource = new List<DiagnosticInfo>();
        CycleDetector.DetectCycles(new List<MethodMapping> { baseWithEmptyDerivedSource, cyclicChild }, diagsEmptySource, Location.None);
        diagsEmptySource.Should().HaveCount(2);
        diagsEmptySource.Select(d => d.Args[0]).Should().BeEquivalentTo("MapBase", "MapChild");

        var baseWithSpecificDerivedSource = TestDataBuilders.CreateMethod("MapPoly")
            .WithSourceType("PolySrc")
            .WithTargetType("PolyDst")
            .AddDerivedType("SafeChildSrc", "SafeChildDst", "MapOverload")
            .Build();

        var safeOverload = TestDataBuilders.CreateMethod("MapOverload")
            .WithSourceType("SafeChildSrc")
            .WithTargetType("SafeChildDst")
            .AddMember("Id", "Id", TestDataBuilders.CreateStrategies.Direct())
            .Build();

        var selfCyclicOverload = TestDataBuilders.CreateMethod("MapOverload")
            .WithSourceType("CyclicChildSrc")
            .WithTargetType("CyclicChildDst")
            .AddMember("Self", "Self", TestDataBuilders.CreateStrategies.Invocation("MapOverload", methodKey: "MapOverload(CyclicChildSrc)"))
            .Build();

        var diagsSpecificSource = new List<DiagnosticInfo>();
        CycleDetector.DetectCycles(
            new List<MethodMapping> { baseWithSpecificDerivedSource, safeOverload, selfCyclicOverload },
            diagsSpecificSource,
            Location.None);

        diagsSpecificSource.Should().ContainSingle();
        diagsSpecificSource[0].Args[0].Should().Be("MapOverload");
    }

    [Fact]
    public void DetectCycles_WhenCanceledDuringFirstLoop_ThrowsAtFirstLoopCancellationGuard()
    {
        var m1 = TestDataBuilders.CreateMethod("M1").WithSourceType("S1").WithTargetType("D1").Build();
        var m2 = TestDataBuilders.CreateMethod("M2").WithSourceType("S2").WithTargetType("D2").Build();

        using var cts = new CancellationTokenSource();
        var externalEdges = new CallbackReadOnlyDictionary<List<string>>(
            onTryGetValue: callIndex =>
            {
                if (callIndex == 1)
                {
                    cts.Cancel();
                }
            });

        var diagnostics = new List<DiagnosticInfo>();
        Action act = () => CycleDetector.DetectCycles(
            new List<MethodMapping> { m1, m2 },
            diagnostics,
            Location.None,
            methodLocations: null,
            externalEdges: externalEdges,
            cancellationToken: cts.Token);

        act.Should().Throw<OperationCanceledException>();
        externalEdges.TryGetValueCount.Should().Be(1);
        externalEdges.GetEnumeratorCount.Should().Be(0);
    }

    [Fact]
    public void DetectCycles_WhenCanceledBeforeSecondLoop_ThrowsAtSecondLoopGuardBeforeGetMethodKey()
    {
        var m1 = TestDataBuilders.CreateMethod("M1").WithSourceType("S1").WithTargetType("D1").Build();
        var methods = new List<MethodMapping> { m1 };

        using var cts = new CancellationTokenSource();
        var externalEdges = new CallbackReadOnlyDictionary<List<string>>(
            onGetEnumerator: _ =>
            {
                methods[0] = null!;
                cts.Cancel();
            });

        var diagnostics = new List<DiagnosticInfo>();
        Action act = () => CycleDetector.DetectCycles(
            methods,
            diagnostics,
            Location.None,
            methodLocations: null,
            externalEdges: externalEdges,
            cancellationToken: cts.Token);

        act.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void HasCycle_WhenVisitedNodeEvaluatedWithCanceledToken_ThrowsOperationCanceledExceptionImmediately()
    {
        MethodInfo hasCycle = typeof(CycleDetector).GetMethod("HasCycle", BindingFlags.NonPublic | BindingFlags.Static)!;
        var graph = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var keysByName = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var visitState = new Dictionary<string, byte>(StringComparer.Ordinal)
        {
            ["Map(Src)"] = 2
        };

        Action act = () => hasCycle.Invoke(null, new object[] { "Map(Src)", graph, keysByName, visitState, new CancellationToken(true) });
        act.Should().Throw<TargetInvocationException>().WithInnerException<OperationCanceledException>();
    }

    [Fact]
    public void Initialize_WhenValidMapperProducesZeroDiagnostics_FiltersOutEmptyDiagnosticsFromPipeline()
    {
        const string source = @"
using EricksonLopez.Mapper;
namespace IncrementalDiagFilterTest
{
    public sealed class Src { public int Id { get; set; } }
    public sealed class Dst { public int Id { get; set; } }

    [Mapper]
    public partial class CleanMapper
    {
        public partial Dst Map(Src source);
    }
}";

        var tree1 = CSharpSyntaxTree.ParseText(source, path: "CleanMapper.cs");
        var comp1 = CSharpCompilation.Create(
            "DiagFilterAsm",
            new[] { tree1 },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            new[] { new MapperGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGenerators(comp1);
        var run1 = driver.GetRunResult().Results[0];
        run1.TrackedOutputSteps["SourceOutput"].Should().HaveCount(3);

        var tree2 = CSharpSyntaxTree.ParseText("namespace IncrementalDiagFilterTest { public sealed class Unrelated {} }", path: "Unrelated.cs");
        var comp2 = comp1.AddSyntaxTrees(tree2);
        driver = driver.RunGenerators(comp2);
        var run2 = driver.GetRunResult().Results[0];
        run2.TrackedOutputSteps["SourceOutput"].Should().HaveCount(3);

        const string invalidSource = @"
using EricksonLopez.Mapper;
namespace IncrementalDiagFilterTest
{
    public sealed class BadSrc { public int Id { get; set; } }
    public sealed class BadDst { public int Id { get; set; } public string Unmapped { get; set; } = """"; }

    [Mapper]
    public partial class DirtyMapper
    {
        public partial BadDst Map(BadSrc source);
    }
}";
        var compWithDiag = comp2.AddSyntaxTrees(CSharpSyntaxTree.ParseText(invalidSource, path: "DirtyMapper.cs"));
        driver = driver.RunGenerators(compWithDiag);
        var run3 = driver.GetRunResult().Results[0];
        run3.TrackedOutputSteps["SourceOutput"].Should().HaveCount(4);
    }

    [Fact]
    public void RunGenerator_WhenIServiceCollectionPresentWithoutGenerateMapperRegistrationAttribute_DoesNotEmitDiSource()
    {
        string source = @"
using EricksonLopez.Mapper;
" + ServiceCollectionStubSource + @"
namespace NoDiAttrTest
{
    public sealed class Src { public string Name { get; set; } = """"; }
    public sealed class Dst { public string Name { get; set; } = """"; }

    [Mapper]
    public partial class PlainMapper
    {
        public partial Dst Map(Src source);
    }
}";

        var tree = CSharpSyntaxTree.ParseText(source, path: "PlainMapper.cs");
        var compilation = CSharpCompilation.Create(
            "PlainApp",
            new[] { tree },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver = driver.RunGenerators(compilation);
        var runResult = driver.GetRunResult();

        runResult.Diagnostics.Should().BeEmpty();
        runResult.GeneratedTrees.Should().ContainSingle();
        runResult.GeneratedTrees[0].FilePath.Should().NotContain("ServiceCollectionExtensions");
    }

    [Fact]
    public void BuildDiState_WhenCompilationAssemblyNameIsNull_DefaultsAssemblyNameToGenerated()
    {
        MethodInfo buildDiState = typeof(MapperGenerator).GetMethod("BuildDiState", BindingFlags.NonPublic | BindingFlags.Static)!;
        var namelessCompilation = CSharpCompilation.Create(
            assemblyName: null,
            syntaxTrees: new[] { CSharpSyntaxTree.ParseText(ServiceCollectionStubSource) },
            references: GeneratorTestHelper.DefaultReferences,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        namelessCompilation.AssemblyName.Should().BeNull();

        object tupleNoAttr = buildDiState.Invoke(null, new object[] { new DiRegistrationExtraction(false), namelessCompilation })!;
        var optionsNoAttr = (DiRegistrationOptions)tupleNoAttr.GetType().GetField("Item1")!.GetValue(tupleNoAttr)!;
        optionsNoAttr.AssemblyName.Should().Be("Generated");
        optionsNoAttr.HasAttribute.Should().BeFalse();

        object tupleWithAttr = buildDiState.Invoke(null, new object[] { new DiRegistrationExtraction(true), namelessCompilation })!;
        var optionsWithAttr = (DiRegistrationOptions)tupleWithAttr.GetType().GetField("Item1")!.GetValue(tupleWithAttr)!;
        optionsWithAttr.AssemblyName.Should().Be("Generated");
        optionsWithAttr.HasAttribute.Should().BeTrue();
        optionsWithAttr.HasIServiceCollection.Should().BeTrue();
    }

    [Fact]
    public void EmitTypeMapping_WhenHintNameOmittedAndNamesAreKeywordsOrGlobalNamespace_EmitsExpectedFileNames()
    {
        var method = TestDataBuilders.CreateMethod("Map")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .Build();

        var globalKeywordMapper = new TypeMapping(
            Namespace: "",
            ClassName: "class",
            IsStatic: false,
            Methods: new[] { method }.AsEquatableArray(),
            HintName: null);

        string? emittedName1 = null;
        MapperGenerator.EmitTypeMapping(globalKeywordMapper, (name, _) => emittedName1 = name, CancellationToken.None);
        emittedName1.Should().Be("class.g.cs");

        var whitespaceNsKeywordMapper = new TypeMapping(
            Namespace: "   ",
            ClassName: "record",
            IsStatic: false,
            Methods: new[] { method }.AsEquatableArray(),
            HintName: "");

        string? emittedName2 = null;
        MapperGenerator.EmitTypeMapping(whitespaceNsKeywordMapper, (name, _) => emittedName2 = name, CancellationToken.None);
        emittedName2.Should().Be("record.g.cs");

        var keywordNsAndClassMapper = new TypeMapping(
            Namespace: "namespace.event",
            ClassName: "interface",
            IsStatic: false,
            Methods: new[] { method }.AsEquatableArray(),
            HintName: "   ");

        string? emittedName3 = null;
        MapperGenerator.EmitTypeMapping(keywordNsAndClassMapper, (name, _) => emittedName3 = name, CancellationToken.None);
        emittedName3.Should().Be("namespace.event.interface.g.cs");
    }

    [Fact]
    public void GenerateDISource_WhenContainingTypesSharePrefixAndNonIUppercaseInterfaceRegistered_OrdersByDotAndAppendsImplementationSuffix()
    {
        var nestedAb = new TypeMapping(
            Namespace: "App.Ns",
            ClassName: "AlphaMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            ContainingTypeDeclarations: new[] { "public partial class A", "public partial class B" }.AsEquatableArray());

        var nestedA0 = new TypeMapping(
            Namespace: "App.Ns",
            ClassName: "AlphaMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            ContainingTypeDeclarations: new[] { "public partial class A0" }.AsEquatableArray());

        var nonIUppercaseInterface = new TypeMapping(
            Namespace: "App.Ns",
            ClassName: "DBMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            IsInterface: true);

        var singleCharInterface = new TypeMapping(
            Namespace: "App.Ns",
            ClassName: "I",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            IsInterface: true);

        string source = DependencyInjectionEmitter.GenerateDISource(
            ImmutableArray.Create(nestedA0, nestedAb, nonIUppercaseInterface, singleCharInterface),
            new DiRegistrationOptions(HasAttribute: true, AssemblyName: "App", HasIServiceCollection: true))!;

        int idxAb = source.IndexOf("global::App.Ns.A.B.AlphaMapper", StringComparison.Ordinal);
        int idxA0 = source.IndexOf("global::App.Ns.A0.AlphaMapper", StringComparison.Ordinal);
        idxAb.Should().BeGreaterThan(0);
        idxA0.Should().BeGreaterThan(idxAb);

        source.Should().Contain("services.TryAddSingleton<global::App.Ns.DBMapper, global::App.Ns.DBMapperImpl>();");
        source.Should().Contain("services.TryAddSingleton<global::App.Ns.I, global::App.Ns.IImpl>();");
    }

    [Fact]
    public void GenerateDISource_WhenCustomNamesContainUnicodeLetterNumber_PreservesValidIdentifierFastPath()
    {
        var options = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "App",
            MethodName: "Add\u2160Mappers",
            ClassName: "Custom\u2164Extensions",
            HasIServiceCollection: true);

        string source = DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, options)!;
        source.Should().Contain("public static class Custom\u2164Extensions");
        source.Should().Contain("public static IServiceCollection Add\u2160Mappers(this IServiceCollection services)");
    }

    [Fact]
    public void ExtractContainingTypeName_WhenDeclarationIsTabOrNewlineWhitespace_ReturnsNull()
    {
        MethodInfo method = typeof(DependencyInjectionEmitter).GetMethod(
            "ExtractContainingTypeName",
            BindingFlags.NonPublic | BindingFlags.Static)!;

        method.Invoke(null, new object[] { "\t" }).Should().BeNull();
        method.Invoke(null, new object[] { "\r\n" }).Should().BeNull();
        method.Invoke(null, new object[] { "   " }).Should().BeNull();
        method.Invoke(null, new object[] { "" }).Should().BeNull();
        method.Invoke(null, new object[] { "public partial class OuterContainer" }).Should().Be("OuterContainer");
    }

    [Fact]
    public void EscapeIdentifier_WhenConsecutiveDotsProduceEmptyPart_ReplacesEmptyPartWithVerbatimUnderscore()
    {
        CodeEmitter.EscapeIdentifier("Alpha..Beta").Should().Be("Alpha.@_.Beta");
        CodeEmitter.EscapeIdentifier(".Lead").Should().Be("@_.Lead");
        CodeEmitter.EscapeIdentifier("Trail.").Should().Be("Trail.@_");
    }

    [Fact]
    public void GenerateSourceCode_WhenTargetTypeUsesQuestionMarkOrSystemNullablePrefixVariants_UnwrapsOnlyValidNullableTypes()
    {
        var methodQuestion = TestDataBuilders.CreateMethod("MapQuestion")
            .WithSourceType("Src")
            .WithTargetType("global::MyNs.DestStruct?", isNullable: true, isValueType: true)
            .Build();

        var methodSystemNullable = TestDataBuilders.CreateMethod("MapSysNull")
            .WithSourceType("Src")
            .WithTargetType("global::System.Nullable<global::MyNs.DestStruct>", isNullable: true, isValueType: true)
            .Build();

        var methodPrefixWithoutClosingAngle = TestDataBuilders.CreateMethod("MapPrefixNested")
            .WithSourceType("Src")
            .WithTargetType("global::System.Nullable<int>.CustomNested", isNullable: false, isValueType: false)
            .Build();

        var mapper = TestDataBuilders.CreateType("UnwrapMapper")
            .WithNamespace("TestNs")
            .AddMethod(methodQuestion)
            .AddMethod(methodSystemNullable)
            .AddMethod(methodPrefixWithoutClosingAngle)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(mapper);
        code.Should().Contain("var target = new global::MyNs.DestStruct()");
        code.Should().Contain("var target = new global::System.Nullable<int>.CustomNested()");
    }

    [Fact]
    public void BuildArrayCreationExpression_WhenGivenJaggedNullableMultiDimensionalAndBoundaryInputs_FormatsRanksAccurately()
    {
        MethodInfo buildArray = typeof(CodeEmitter).GetMethod(
            "BuildArrayCreationExpression",
            BindingFlags.NonPublic | BindingFlags.Static)!;

        buildArray.Invoke(null, new object[] { "int[]?", "len" }).Should().Be("new int[len][]");
        buildArray.Invoke(null, new object[] { "int[,][]", "len" }).Should().Be("new int[len][,][]");
        buildArray.Invoke(null, new object[] { "string[]   ", "len" }).Should().Be("new string[len][]");
        buildArray.Invoke(null, new object[] { "[]", "len" }).Should().Be("new [len][]");
        buildArray.Invoke(null, new object[] { "", "len" }).Should().Be("new [len]");
        buildArray.Invoke(null, new object[] { "a,]", "len" }).Should().Be("new a,][len]");

        var jaggedNullableArray = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            SourceElementType: "int[]?",
            TargetElementType: "int[]?",
            IsArray: true,
            IsList: false,
            IsImmutableArray: false,
            SourceIsArray: true,
            SourceHasCount: false);

        var method = TestDataBuilders.CreateMethod("MapJagged")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("Matrix", "Matrix", jaggedNullableArray)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("ArrayMapper").AddMethod(method).Build());
        code.Should().Contain("_col1 = new int[source.Matrix.Length][];");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenGlobalNamespaceAndInterfaceNamingBoundariesUsed_EmitsUnindentedHeaderAndExactImplNames()
    {
        var method = TestDataBuilders.CreateMethod("Map")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("Id", "Id", new ConversionStrategy.DirectAssignment())
            .Build();

        var globalClass = new TypeMapping(
            Namespace: "",
            ClassName: "GlobalMapper",
            IsStatic: false,
            Methods: new[] { method }.AsEquatableArray());

        string globalCode = CodeEmitter.GenerateSourceCode(globalClass);
        string normalizedGlobal = globalCode.Replace("\r\n", "\n", StringComparison.Ordinal);
        normalizedGlobal.Should().Contain("\npublic partial class GlobalMapper\n{\n");
        normalizedGlobal.Should().NotContain("    public partial class GlobalMapper");

        var ifaceStandard = new TypeMapping("Ns", "IOrderMapper", false, new[] { method }.AsEquatableArray(), IsInterface: true);
        var ifaceNonIUpper = new TypeMapping("Ns", "DBOrderMapper", false, new[] { method }.AsEquatableArray(), IsInterface: true);
        var ifaceSingleI = new TypeMapping("Ns", "I", false, new[] { method }.AsEquatableArray(), IsInterface: true);

        CodeEmitter.GenerateSourceCode(ifaceStandard).Should().Contain("public class OrderMapperImpl : IOrderMapper");
        CodeEmitter.GenerateSourceCode(ifaceNonIUpper).Should().Contain("public class DBOrderMapperImpl : DBOrderMapper");
        CodeEmitter.GenerateSourceCode(ifaceSingleI).Should().Contain("public class IImpl : I");
    }

    [Fact]
    public void GenerateSourceCode_WhenConverterFieldCollidesWithParameterNamesAndWhitespaceParameterUsed_AdvancesCounterAndDefaultsToSource()
    {
        var m1 = new MethodMapping(
            "MapFirst",
            new TypeReference("Src1", false),
            new TypeReference("Dst1", false),
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "ConvAlpha",
            ParameterName: "__converter_1");

        var m2 = new MethodMapping(
            "MapSecond",
            new TypeReference("Src2", false),
            new TypeReference("Dst2", false),
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "ConvBeta",
            ParameterName: "   ");

        var mapper = new TypeMapping(
            "TestNs",
            "CollisionMapper",
            IsStatic: false,
            Methods: new[] { m1, m2 }.AsEquatableArray());

        string code = CodeEmitter.GenerateSourceCode(mapper);
        code.Should().Contain("private static readonly ConvAlpha __converter_2 = new ConvAlpha();");
        code.Should().Contain("private static readonly ConvBeta __converter_3 = new ConvBeta();");
        code.Should().Contain("public partial Dst1 MapFirst(Src1 __converter_1)");
        code.Should().Contain("return __converter_2.Convert(__converter_1);");
        code.Should().Contain("public partial Dst2 MapSecond(Src2 source)");
        code.Should().Contain("if (source == null) throw new global::System.ArgumentNullException(nameof(source));");
        code.Should().Contain("return __converter_3.Convert(source);");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenReferenceNullabilityPairsAndStaticConverterFieldUsed_EmitsExactGuardsAndStaticFieldAccess()
    {
        var bothNullable = TestDataBuilders.CreateMethod("MapBothNullable")
            .WithSourceType("Src", isNullable: true)
            .WithTargetType("Dst", isNullable: true)
            .AddMember("Id", "Id", new ConversionStrategy.DirectAssignment())
            .Build();

        var onlySourceNullable = TestDataBuilders.CreateMethod("MapSourceNullableOnly")
            .WithSourceType("Src", isNullable: true)
            .WithTargetType("Dst", isNullable: false)
            .AddMember("Id", "Id", new ConversionStrategy.DirectAssignment())
            .Build();

        var onlyTargetNullable = TestDataBuilders.CreateMethod("MapTargetNullableOnly")
            .WithSourceType("Src", isNullable: false)
            .WithTargetType("Dst", isNullable: true)
            .AddMember("Id", "Id", new ConversionStrategy.DirectAssignment())
            .Build();

        var staticFieldMethod = TestDataBuilders.CreateMethod("MapViaStaticField")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .WithCustomConverterField("_staticConverter")
            .Build();

        var mapper = TestDataBuilders.CreateType("NullabilityMapper")
            .WithNamespace("TestNs")
            .WithStatic(true)
            .AddMethod(bothNullable)
            .AddMethod(onlySourceNullable)
            .AddMethod(onlyTargetNullable)
            .AddMethod(staticFieldMethod)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(mapper);
        code.Should().Contain("if (source is null) return null;");
        code.Should().Contain("public static partial Dst MapSourceNullableOnly(Src? source)");
        code.Should().Contain("public static partial Dst? MapTargetNullableOnly(Src source)");
        code.Split("if (source is null) return null;", StringSplitOptions.None).Length.Should().Be(2);
        code.Split("if (source == null) throw new global::System.ArgumentNullException(nameof(source));", StringSplitOptions.None).Length.Should().Be(4);
        code.Should().Contain("return _staticConverter.Convert(source);");
        code.Should().NotContain("this._staticConverter");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenParameterNamesCollideWithInternalLocals_DisambiguatesTargetDerivedSourceAndSrcVal()
    {
        var member = new MemberMapping("Id", "Id", new ConversionStrategy.DirectAssignment());

        var methodTarget = new MethodMapping(
            "MapTarget",
            new TypeReference("Src", false),
            new TypeReference("Dst", false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { member }.AsEquatableArray(),
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "target");

        var methodDerivedPlain = new MethodMapping(
            "MapDerivedPlain",
            new TypeReference("BaseSrc", false),
            new TypeReference("BaseDst", false),
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            IsStrict: true,
            DerivedTypes: new[] { new DerivedTypeMapping("ChildSrc", "ChildDst", "MapChild") }.AsEquatableArray(),
            ParameterName: "derivedSource");

        var methodDerivedNormal = new MethodMapping(
            "MapDerivedNormal",
            new TypeReference("BaseSrc", false),
            new TypeReference("BaseDst", false),
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            IsStrict: true,
            DerivedTypes: new[] { new DerivedTypeMapping("ChildSrc", "ChildDst", "MapChild") }.AsEquatableArray(),
            ParameterName: "input");

        var methodSrcValPlain = new MethodMapping(
            "MapSrcValPlain",
            new TypeReference("SrcStruct", IsNullable: true, IsValueType: true),
            new TypeReference("Dst", false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { member }.AsEquatableArray(),
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "__srcVal");

        var mapper = new TypeMapping(
            "TestNs",
            "LocalCollisionMapper",
            IsStatic: false,
            Methods: new[]
            {
                methodTarget,
                methodDerivedPlain,
                methodDerivedNormal,
                methodSrcValPlain
            }.AsEquatableArray());

        string code = CodeEmitter.GenerateSourceCode(mapper);
        code.Should().Contain("var __target = new Dst()");
        code.Should().Contain("return __target;");
        code.Should().Contain("switch (derivedSource)");
        code.Should().Contain("case ChildSrc __derivedSource: return MapChild(__derivedSource);");
        code.Should().Contain("case ChildSrc derivedSource: return MapChild(derivedSource);");
        code.Should().Contain("var ___srcVal = __srcVal.Value;");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenNullableValueSourceHasEmptyInitializerCtorOrCustomExpressions_EmitsSrcValAndRewritesAccessorsSelectively()
    {
        var emptyInitializer = TestDataBuilders.CreateMethod("MapEmpty")
            .WithSourceType("SrcStruct", isNullable: true, isValueType: true)
            .WithTargetType("Dst")
            .Build();

        var ctorOnly = TestDataBuilders.CreateMethod("MapCtorOnly")
            .WithSourceType("SrcStruct", isNullable: true, isValueType: true)
            .WithTargetType("Dst")
            .WithParameterizedConstructor(new ParameterMapping("Id", "Id", new ConversionStrategy.DirectAssignment()))
            .Build();

        var derivedOnly = TestDataBuilders.CreateMethod("MapDerivedOnly")
            .WithSourceType("SrcStruct", isNullable: true, isValueType: true)
            .WithTargetType("Dst")
            .AddDerivedType("ChildStruct", "ChildDst", "MapChild")
            .Build();

        var customExpressionsOnNullableStruct = TestDataBuilders.CreateMethod("MapCustomStruct")
            .WithSourceType("SrcStruct", isNullable: true, isValueType: true)
            .WithTargetType("Dst")
            .AddMember(new MemberMapping("A", "A", new ConversionStrategy.DirectAssignment(), CustomSourceExpression: "source.Nested.Code"))
            .AddMember(new MemberMapping("B", "B", new ConversionStrategy.DirectAssignment(), CustomSourceExpression: "sourceOther.Code"))
            .AddMember(new MemberMapping("C", "C", new ConversionStrategy.DirectAssignment(), CustomSourceExpression: "42"))
            .Build();

        var customExpressionsOnRefSource = TestDataBuilders.CreateMethod("MapCustomRef")
            .WithSourceType("SrcClass", isNullable: false, isValueType: false)
            .WithTargetType("Dst")
            .AddMember(new MemberMapping("A", "A", new ConversionStrategy.DirectAssignment(), CustomSourceExpression: "42"))
            .Build();

        string emptyCode = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("M1").AddMethod(emptyInitializer).Build());
        emptyCode.Should().NotContain("__srcVal");

        string ctorCode = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("M2").AddMethod(ctorOnly).Build());
        ctorCode.Should().Contain("var __srcVal = source.Value;");
        ctorCode.Should().Contain("var target = new Dst(__srcVal.Id)");

        string derivedCode = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("M3").AddMethod(derivedOnly).Build());
        derivedCode.Should().Contain("var __srcVal = source.Value;");
        derivedCode.Should().Contain("switch (__srcVal)");

        string customStructCode = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("M4").AddMethod(customExpressionsOnNullableStruct).Build());
        customStructCode.Should().Contain("A = __srcVal.Nested.Code,");
        customStructCode.Should().Contain("B = sourceOther.Code,");
        customStructCode.Should().Contain("C = 42,");
        AssertValidSyntax(customStructCode);

        string customRefCode = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("M5").AddMethod(customExpressionsOnRefSource).Build());
        customRefCode.Should().Contain("A = 42,");
        AssertValidSyntax(customRefCode);
    }

    [Fact]
    public void GenerateSourceCode_WhenCtorAndFactoryUseCustomValueExpressionsAndNamedArgumentVariants_EmitsExactArguments()
    {
        var pCustom = new ParameterMapping("IgnoredSrc", "ConstArg", new ConversionStrategy.DirectAssignment(), CustomValueExpression: "99");
        var pExplicitNamed = new ParameterMapping("First", "FirstName", new ConversionStrategy.DirectAssignment(), CtorParameterName: "firstName", UseNamedArgument: true);
        var pNullCtorName = new ParameterMapping("Second", "Age", new ConversionStrategy.DirectAssignment(), CtorParameterName: null!, UseNamedArgument: true);
        var pEmptyCtorName = new ParameterMapping("Third", "Score", new ConversionStrategy.DirectAssignment(), CtorParameterName: "", UseNamedArgument: true);
        var pWhitespaceCtorName = new ParameterMapping("Fourth", "Rank", new ConversionStrategy.DirectAssignment(), CtorParameterName: "   ", UseNamedArgument: true);

        var ctorMethod = TestDataBuilders.CreateMethod("MapCtor")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .WithParameterizedConstructor(pCustom, pExplicitNamed, pNullCtorName, pEmptyCtorName, pWhitespaceCtorName)
            .Build();

        var factoryMethod = TestDataBuilders.CreateMethod("MapFactory")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .WithFactoryMethod("Create", pCustom, pExplicitNamed, pNullCtorName, pEmptyCtorName, pWhitespaceCtorName)
            .Build();

        var mapper = TestDataBuilders.CreateType("NamedArgMapper")
            .WithNamespace("TestNs")
            .AddMethod(ctorMethod)
            .AddMethod(factoryMethod)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(mapper);
        code.Should().NotContain("IgnoredSrc");
        code.Should().Contain("var target = new Dst((99), firstName: source.First, Age: source.Second, Score: source.Third, Rank: source.Fourth)");
        code.Should().Contain("var target = Dst.Create((99), firstName: source.First, Age: source.Second, Score: source.Third, Rank: source.Fourth)");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenFallbacksCombineWithNullableAndNonNullableStrategies_SuppressesInnerNullableLift()
    {
        var nullableBuiltin = new ConversionStrategy.BuiltinConversion("{0}.ToString()", IsSourceNullable: true, IsTargetNullable: true);
        var listStrategy = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "int",
            "int",
            IsArray: false,
            IsList: true,
            IsImmutableArray: false,
            SourceIsArray: false,
            SourceHasCount: true);

        var method = TestDataBuilders.CreateMethod("MapFallbacks")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("A", "A", nullableBuiltin, fallback: "\"fallbackA\"", isSourceNullable: true)
            .AddMember("B", "B", listStrategy, fallback: "defaultListB", isSourceNullable: true)
            .AddMember("C", "C", listStrategy, fallback: "defaultListC", isSourceNullable: false)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("FallbackMapper").AddMethod(method).Build());
        code.Should().Contain("A = (source.A) is { } _v1 ? (_v1.ToString()) : (\"fallbackA\"),");
        code.Should().Contain("if ((source.B ?? (defaultListB)) != null)");
        code.Should().Contain("if ((source.C ?? (defaultListC)) != null)");
        code.Should().NotContain("_sa");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenBuiltinConversionUsesNullableLiftWithPlaceholdersAndTypeCombinations_EmitsExactExpressions()
    {
        var tryParseVal1 = new ConversionStrategy.BuiltinConversion(
            "(int.TryParse({0}, out var __p{1}) ? __p{1} : 0)",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetNullableType: "int?",
            TargetIsValueType: true);

        var tryParseVal2 = new ConversionStrategy.BuiltinConversion(
            "(long.TryParse({0}, out var __p{1}) ? __p{1} : 0L)",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetNullableType: "long?",
            TargetIsValueType: true);

        var refTargetWithNullableType = new ConversionStrategy.BuiltinConversion(
            "{0}.Trim()",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetNullableType: "string?",
            TargetIsValueType: false);

        var valTargetEmptyNullableType = new ConversionStrategy.BuiltinConversion(
            "int.Parse({0})",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetNullableType: "",
            TargetIsValueType: true);

        var valTargetNullNullableType = new ConversionStrategy.BuiltinConversion(
            "int.Parse({0})",
            IsSourceNullable: true,
            IsTargetNullable: true,
            TargetNullableType: null,
            TargetIsValueType: true);

        var method = TestDataBuilders.CreateMethod("MapBuiltins")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("P1", "P1", tryParseVal1)
            .AddMember("P2", "P2", tryParseVal2)
            .AddMember("P3", "P3", refTargetWithNullableType)
            .AddMember("P4", "P4", valTargetEmptyNullableType)
            .AddMember("P5", "P5", valTargetNullNullableType)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("BuiltinLiftMapper").AddMethod(method).Build());
        code.Should().Contain("P1 = (source.P1) is { } _v1 ? (int?)((int.TryParse(_v1, out var __p2) ? __p2 : 0)) : null,");
        code.Should().Contain("P2 = (source.P2) is { } _v3 ? (long?)((long.TryParse(_v3, out var __p4) ? __p4 : 0L)) : null,");
        code.Should().Contain("P3 = (source.P3) is { } _v5 ? (_v5.Trim()) : null,");
        code.Should().Contain("P4 = (source.P4) is { } _v6 ? (int.Parse(_v6)) : null,");
        code.Should().Contain("P5 = (source.P5) is { } _v7 ? (int.Parse(_v7)) : null,");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenMapMethodInvocationUsesNullableStructOrRefCombinations_EmitsExactPatternMatchAndCasts()
    {
        var structToRef = new ConversionStrategy.MapMethodInvocation(
            "MapFromStruct",
            IsSourceNullable: true,
            IsTargetNullable: true,
            SourceIsValueType: true,
            TargetIsValueType: false,
            TargetNullableType: "DstItem?");

        var refToStructWithType = new ConversionStrategy.MapMethodInvocation(
            "MapToStruct",
            IsSourceNullable: true,
            IsTargetNullable: true,
            SourceIsValueType: false,
            TargetIsValueType: true,
            TargetNullableType: "DstStruct?");

        var structToStructEmptyType = new ConversionStrategy.MapMethodInvocation(
            "MapToStruct",
            IsSourceNullable: true,
            IsTargetNullable: true,
            SourceIsValueType: true,
            TargetIsValueType: true,
            TargetNullableType: "");

        var structToStructNullType = new ConversionStrategy.MapMethodInvocation(
            "MapToStruct",
            IsSourceNullable: true,
            IsTargetNullable: true,
            SourceIsValueType: true,
            TargetIsValueType: true,
            TargetNullableType: null);

        var method = TestDataBuilders.CreateMethod("MapNestedVariants")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("M1", "M1", structToRef)
            .AddMember("M2", "M2", refToStructWithType)
            .AddMember("M3", "M3", structToStructEmptyType)
            .AddMember("M4", "M4", structToStructNullType)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("InvocationLiftMapper").AddMethod(method).Build());
        code.Should().Contain("M1 = (source.M1) is { } _v1 ? (this.MapFromStruct(_v1)) : null,");
        code.Should().Contain("M2 = (source.M2) is { } _v2 ? (DstStruct?)(this.MapToStruct(_v2)) : null,");
        code.Should().Contain("M3 = (source.M3) is { } _v3 ? (this.MapToStruct(_v3)) : null,");
        code.Should().Contain("M4 = (source.M4) is { } _v4 ? (this.MapToStruct(_v4)) : null,");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenValueObjectMappingAllFourKindsUseNullableLiftAndFactoryNames_EmitsExactExpressions()
    {
        var direct = new ConversionStrategy.DirectAssignment();

        var k0Val = new ConversionStrategy.ValueObjectMapping(0, direct, "int", "UserId", true, true, TargetIsValueType: true, TargetNullableType: "UserId?");
        var k0RefWithType = new ConversionStrategy.ValueObjectMapping(0, direct, "int", "UserIdRef", true, true, TargetIsValueType: false, TargetNullableType: "UserIdRef?");
        var k0ValEmpty = new ConversionStrategy.ValueObjectMapping(0, direct, "int", "UserId", true, true, TargetIsValueType: true, TargetNullableType: "");
        var k0ValNull = new ConversionStrategy.ValueObjectMapping(0, direct, "int", "UserId", true, true, TargetIsValueType: true, TargetNullableType: null);

        var k1Val = new ConversionStrategy.ValueObjectMapping(1, direct, "UserId", "int", true, true, ValuePropertyName: "Id", TargetIsValueType: true, TargetNullableType: "int?");
        var k1RefWithType = new ConversionStrategy.ValueObjectMapping(1, direct, "UserId", "string", true, true, ValuePropertyName: "Value", TargetIsValueType: false, TargetNullableType: "string?");
        var k1ValEmpty = new ConversionStrategy.ValueObjectMapping(1, direct, "UserId", "int", true, true, ValuePropertyName: "Value", TargetIsValueType: true, TargetNullableType: "");
        var k1ValNull = new ConversionStrategy.ValueObjectMapping(1, direct, "UserId", "int", true, true, ValuePropertyName: "Value", TargetIsValueType: true, TargetNullableType: null);

        var k3ValCustomFactory = new ConversionStrategy.ValueObjectMapping(3, direct, "string", "EmailVo", true, true, ValuePropertyName: "From", TargetIsValueType: true, TargetNullableType: "EmailVo?");
        var k3RefValueDefault = new ConversionStrategy.ValueObjectMapping(3, direct, "string", "EmailRef", true, true, ValuePropertyName: "Value", TargetIsValueType: false, TargetNullableType: "EmailRef?");
        var k3ValEmptyPropAndType = new ConversionStrategy.ValueObjectMapping(3, direct, "string", "EmailVo", true, true, ValuePropertyName: "", TargetIsValueType: true, TargetNullableType: "");
        var k3ValNullPropAndType = new ConversionStrategy.ValueObjectMapping(3, direct, "string", "EmailVo", true, true, ValuePropertyName: null!, TargetIsValueType: true, TargetNullableType: null);

        var k2Val = new ConversionStrategy.ValueObjectMapping(2, direct, "int", "SlugId", true, true, TargetIsValueType: true, TargetNullableType: "SlugId?");
        var k2RefWithType = new ConversionStrategy.ValueObjectMapping(2, direct, "int", "SlugRef", true, true, TargetIsValueType: false, TargetNullableType: "SlugRef?");
        var k2ValEmpty = new ConversionStrategy.ValueObjectMapping(2, direct, "int", "SlugId", true, true, TargetIsValueType: true, TargetNullableType: "");
        var k2ValNull = new ConversionStrategy.ValueObjectMapping(2, direct, "int", "SlugId", true, true, TargetIsValueType: true, TargetNullableType: null);

        var method = TestDataBuilders.CreateMethod("MapValueObjects")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("C1", "C1", k0Val)
            .AddMember("C2", "C2", k0RefWithType)
            .AddMember("C3", "C3", k0ValEmpty)
            .AddMember("C4", "C4", k0ValNull)
            .AddMember("U1", "U1", k1Val)
            .AddMember("U2", "U2", k1RefWithType)
            .AddMember("U3", "U3", k1ValEmpty)
            .AddMember("U4", "U4", k1ValNull)
            .AddMember("F1", "F1", k3ValCustomFactory)
            .AddMember("F2", "F2", k3RefValueDefault)
            .AddMember("F3", "F3", k3ValEmptyPropAndType)
            .AddMember("F4", "F4", k3ValNullPropAndType)
            .AddMember("X1", "X1", k2Val)
            .AddMember("X2", "X2", k2RefWithType)
            .AddMember("X3", "X3", k2ValEmpty)
            .AddMember("X4", "X4", k2ValNull)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("VoLiftMapper").AddMethod(method).Build());

        code.Should().Contain("C1 = (source.C1) is { } _v1 ? (UserId?)(new UserId(_v1)) : null,");
        code.Should().Contain("C2 = (source.C2) is { } _v2 ? new UserIdRef(_v2) : null,");
        code.Should().Contain("C3 = (source.C3) is { } _v3 ? new UserId(_v3) : null,");
        code.Should().Contain("C4 = (source.C4) is { } _v4 ? new UserId(_v4) : null,");

        code.Should().Contain("U1 = (source.U1) is { } _v5 ? (int?)(_v5.Id) : null,");
        code.Should().Contain("U2 = (source.U2) is { } _v6 ? (_v6.Value) : null,");
        code.Should().Contain("U3 = (source.U3) is { } _v7 ? (_v7.Value) : null,");
        code.Should().Contain("U4 = (source.U4) is { } _v8 ? (_v8.Value) : null,");

        code.Should().Contain("F1 = (source.F1) is { } _v9 ? (EmailVo?)(EmailVo.From(_v9)) : null,");
        code.Should().Contain("F2 = (source.F2) is { } _v10 ? EmailRef.Create(_v10) : null,");
        code.Should().Contain("F3 = (source.F3) is { } _v11 ? EmailVo.Create(_v11) : null,");
        code.Should().Contain("F4 = (source.F4) is { } _v12 ? EmailVo.Create(_v12) : null,");

        code.Should().Contain("X1 = (source.X1) is { } _v13 ? (SlugId?)((SlugId)(_v13)) : null,");
        code.Should().Contain("X2 = (source.X2) is { } _v14 ? (SlugRef)(_v14) : null,");
        code.Should().Contain("X3 = (source.X3) is { } _v15 ? (SlugId)(_v15) : null,");
        code.Should().Contain("X4 = (source.X4) is { } _v16 ? (SlugId)(_v16) : null,");

        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenEnumerableMappingsUseImmutableHashSetReadOnlyCollectionComparerAndCaptureLocal_EmitsExactCode()
    {
        var direct = new ConversionStrategy.DirectAssignment();

        var hashSetComparerNoCount = new ConversionStrategy.EnumerableMapping(
            direct, "string", "string", false, false, false, false, SourceHasCount: false, IsHashSet: true, PreserveComparer: true);

        var hashSetComparerWithCount = new ConversionStrategy.EnumerableMapping(
            direct, "string", "string", false, false, false, false, SourceHasCount: true, IsHashSet: true, PreserveComparer: true);

        var frozenComparer = new ConversionStrategy.EnumerableMapping(
            direct, "string", "string", false, false, false, false, SourceHasCount: true, IsFrozenSet: true, PreserveComparer: true);

        var immHashNoComparer = new ConversionStrategy.EnumerableMapping(
            direct, "string", "string", false, false, false, false, SourceHasCount: false, IsImmutableHashSet: true, PreserveComparer: false);

        var immHashWithComparer = new ConversionStrategy.EnumerableMapping(
            direct, "string", "string", false, false, false, false, SourceHasCount: true, IsImmutableHashSet: true, PreserveComparer: true);

        var readOnlyNoCount = new ConversionStrategy.EnumerableMapping(
            direct, "int", "int", false, false, false, false, SourceHasCount: false, IsReadOnlyCollection: true);

        var readOnlyWithCount = new ConversionStrategy.EnumerableMapping(
            direct, "int", "int", false, false, false, false, SourceHasCount: true, IsReadOnlyCollection: true);

        var nullableImmArraySource = new ConversionStrategy.EnumerableMapping(
            direct, "int", "int", false, true, false, false, SourceHasCount: false, SourceIsValueType: true, SourceIsImmutableArray: true, IsSourceNullable: true);

        var nullConditionalSource = new ConversionStrategy.EnumerableMapping(
            direct, "int", "int", false, true, false, false, SourceHasCount: true);

        var method = TestDataBuilders.CreateMethod("MapCollections")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("S1", "S1", hashSetComparerNoCount)
            .AddMember("S2", "S2", hashSetComparerWithCount)
            .AddMember("F1", "F1", frozenComparer)
            .AddMember("IH1", "IH1", immHashNoComparer)
            .AddMember("IH2", "IH2", immHashWithComparer)
            .AddMember("RO1", "RO1", readOnlyNoCount)
            .AddMember("RO2", "RO2", readOnlyWithCount)
            .AddMember("IA1", "IA1", nullableImmArraySource)
            .AddMember(new MemberMapping("NC1", "NC1", nullConditionalSource, CustomSourceExpression: "source.Child?.Items"))
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("CollectionBranchMapper").AddMethod(method).Build());

        code.Should().Contain("_col1 = new global::System.Collections.Generic.HashSet<string>(source.S1.Comparer);");
        code.Should().Contain("_col2 = new global::System.Collections.Generic.HashSet<string>(source.S2.Count, source.S2.Comparer);");
        code.Should().Contain("_col3 = global::System.Collections.Frozen.FrozenSet.ToFrozenSet(_frozenBuilder4, source.F1.Comparer);");

        code.Should().Contain("global::System.Collections.Immutable.ImmutableHashSet<string> _col4;");
        code.Should().Contain("var _hashBuilder5 = new global::System.Collections.Generic.HashSet<string>();");
        code.Should().Contain("foreach (var _src5 in source.IH1)");
        code.Should().Contain("_hashBuilder5.Add(_src5);");
        code.Should().Contain("_col4 = global::System.Collections.Immutable.ImmutableHashSet.ToImmutableHashSet(_hashBuilder5);");
        code.Should().Contain("_col4 = global::System.Collections.Immutable.ImmutableHashSet<string>.Empty;");

        code.Should().Contain("var _hashBuilder6 = new global::System.Collections.Generic.HashSet<string>(source.IH2.Count, source.IH2.Comparer);");
        code.Should().Contain("_col5 = global::System.Collections.Immutable.ImmutableHashSet.ToImmutableHashSet(_hashBuilder6, source.IH2.Comparer);");

        code.Should().Contain("global::System.Collections.ObjectModel.ReadOnlyCollection<int> _col6;");
        code.Should().Contain("var _listBuilder7 = (global::System.Linq.Enumerable.TryGetNonEnumeratedCount(source.RO1, out int _c7) ? new global::System.Collections.Generic.List<int>(_c7) : new global::System.Collections.Generic.List<int>());");
        code.Should().Contain("foreach (var _src7 in source.RO1)");
        code.Should().Contain("_listBuilder7.Add(_src7);");
        code.Should().Contain("_col6 = new global::System.Collections.ObjectModel.ReadOnlyCollection<int>(_listBuilder7);");
        code.Should().Contain("_col6 = new global::System.Collections.ObjectModel.ReadOnlyCollection<int>(global::System.Array.Empty<int>());");

        code.Should().Contain("var _listBuilder8 = new global::System.Collections.Generic.List<int>(source.RO2.Count);");
        code.Should().Contain("_col7 = new global::System.Collections.ObjectModel.ReadOnlyCollection<int>(_listBuilder8);");

        code.Should().Contain("if ((source.IA1) is { } _sa9 && !_sa9.IsDefault)");
        code.Should().Contain("if ((source.Child?.Items) is { } _sa10)");
        code.Should().NotContain("_sa10.IsDefault");

        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenNestedCollectionsEmitInsideArrayFrozenImmutableHashReadOnlyAndDictionaryKey_IndentsNestedStatementsAccurately()
    {
        var innerList = new ConversionStrategy.EnumerableMapping(
            new ConversionStrategy.DirectAssignment(),
            "int",
            "int",
            IsArray: false,
            IsList: true,
            IsImmutableArray: false,
            SourceIsArray: true,
            SourceHasCount: false,
            SourceIsValueType: true);

        var outerArray = new ConversionStrategy.EnumerableMapping(
            innerList, "int[]", "global::System.Collections.Generic.List<int>", IsArray: true, IsList: false, IsImmutableArray: false, SourceIsArray: true, SourceHasCount: false);

        var outerFrozen = new ConversionStrategy.EnumerableMapping(
            innerList, "int[]", "global::System.Collections.Generic.List<int>", IsArray: false, IsList: false, IsImmutableArray: false, SourceIsArray: true, SourceHasCount: false, IsFrozenSet: true);

        var outerImmHash = new ConversionStrategy.EnumerableMapping(
            innerList, "int[]", "global::System.Collections.Generic.List<int>", IsArray: false, IsList: false, IsImmutableArray: false, SourceIsArray: true, SourceHasCount: false, IsImmutableHashSet: true);

        var outerReadOnly = new ConversionStrategy.EnumerableMapping(
            innerList, "int[]", "global::System.Collections.Generic.List<int>", IsArray: false, IsList: false, IsImmutableArray: false, SourceIsArray: true, SourceHasCount: false, IsReadOnlyCollection: true);

        var outerDictWithNestedKey = new ConversionStrategy.DictionaryMapping(
            innerList,
            new ConversionStrategy.DirectAssignment(),
            "int[]",
            "global::System.Collections.Generic.List<int>",
            "string",
            "string",
            SourceHasCount: true);

        var method = TestDataBuilders.CreateMethod("MapNestedCollections")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("A", "A", outerArray)
            .AddMember("F", "F", outerFrozen)
            .AddMember("H", "H", outerImmHash)
            .AddMember("R", "R", outerReadOnly)
            .AddMember("D", "D", outerDictWithNestedKey)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("NestedIndentMapper").WithNamespace("TestNs").AddMethod(method).Build());
        string normalized = code.Replace("\r\n", "\n", StringComparison.Ordinal);

        normalized.Should().Contain("\n                    global::System.Collections.Generic.List<int> _col2;\n");
        normalized.Should().Contain("\n                    global::System.Collections.Generic.List<int> _col4;\n");
        normalized.Should().Contain("\n                    global::System.Collections.Generic.List<int> _col6;\n");
        normalized.Should().Contain("\n                    global::System.Collections.Generic.List<int> _col8;\n");
        normalized.Should().Contain("\n                    global::System.Collections.Generic.List<int> _col10;\n");
        AssertValidSyntax(code);
    }

    [Fact]
    public void GenerateSourceCode_WhenDictionaryMappingsUseUncountedComparerValueTypeSourceImmutableAndFrozen_EmitsExactCodeAndIndentation()
    {
        var direct = new ConversionStrategy.DirectAssignment();

        var uncountedWithComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: false, PreserveComparer: true);

        var uncountedWithoutComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: false, PreserveComparer: false);

        var valueTypeSourceDict = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: true, SourceIsValueType: true);

        var immDictNoComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: true, IsImmutableDictionary: true, PreserveComparer: false);

        var immDictWithComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: true, IsImmutableDictionary: true, PreserveComparer: true);

        var frozenDictNoComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: true, IsFrozenDictionary: true, PreserveComparer: false);

        var frozenDictWithComparer = new ConversionStrategy.DictionaryMapping(
            direct, direct, "string", "string", "int", "int", SourceHasCount: true, IsFrozenDictionary: true, PreserveComparer: true);

        var method = TestDataBuilders.CreateMethod("MapDictionaries")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .AddMember("D1", "D1", uncountedWithComparer)
            .AddMember("D2", "D2", uncountedWithoutComparer)
            .AddMember("D3", "D3", valueTypeSourceDict)
            .AddMember("D4", "D4", immDictNoComparer)
            .AddMember("D5", "D5", immDictWithComparer)
            .AddMember("D6", "D6", frozenDictNoComparer)
            .AddMember("D7", "D7", frozenDictWithComparer)
            .Build();

        string code = CodeEmitter.GenerateSourceCode(TestDataBuilders.CreateType("DictBranchMapper").WithNamespace("TestNs").AddMethod(method).Build());
        string normalized = code.Replace("\r\n", "\n", StringComparison.Ordinal);

        code.Should().Contain("(global::System.Linq.Enumerable.TryGetNonEnumeratedCount(source.D1, out int _dc2) ? new global::System.Collections.Generic.Dictionary<string, int>(_dc2, source.D1.Comparer) : new global::System.Collections.Generic.Dictionary<string, int>(source.D1.Comparer))");
        code.Should().Contain("(global::System.Linq.Enumerable.TryGetNonEnumeratedCount(source.D2, out int _dc3) ? new global::System.Collections.Generic.Dictionary<string, int>(_dc3) : new global::System.Collections.Generic.Dictionary<string, int>())");

        normalized.Should().Contain("\n            global::System.Collections.Generic.Dictionary<string, int> _dict3;\n            _dict3 = new global::System.Collections.Generic.Dictionary<string, int>(source.D3.Count);\n");

        code.Should().Contain("_dict4 = global::System.Collections.Immutable.ImmutableDictionary.ToImmutableDictionary(_dictBuilder5);");
        code.Should().Contain("_dict5 = global::System.Collections.Immutable.ImmutableDictionary.ToImmutableDictionary(_dictBuilder6, source.D5.Comparer);");
        code.Should().Contain("_dict6 = global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(_dictBuilder7);");
        code.Should().Contain("_dict7 = global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(_dictBuilder8, source.D7.Comparer);");

        AssertValidSyntax(code);
    }

    [Fact]
    public void EmitAndExecute_WhenEndToEndCollectionsNullableStructsAndInterfacesMapped_ExecutesWithExactRuntimeSemantics()
    {
        const string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using EricksonLopez.Mapper;

namespace RuntimeGateNs
{
    [ValueObject]
    public readonly record struct OrderCode(string Value);

    public readonly struct SourceStruct
    {
        public SourceStruct(int id, string? tag)
        {
            Id = id;
            Tag = tag;
        }
        public int Id { get; }
        public string? Tag { get; }
    }

    public sealed class DestFromStruct
    {
        public int Id { get; set; }
        public string? Tag { get; set; }
    }

    public sealed class CollectionSource
    {
        public HashSet<string> CaseInsensitiveTags { get; set; } = new HashSet<string>();
        public IEnumerable<int> StreamedNumbers { get; set; } = Array.Empty<int>();
        public Dictionary<string, int> CaseInsensitiveScores { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> CaseInsensitiveImmutableScores { get; set; } = new Dictionary<string, int>();
        public int[][] Jagged { get; set; } = Array.Empty<int[]>();
        public string RawCode { get; set; } = """";
        public string? NullableCode { get; set; }
        public OrderCode? UnwrappedCode { get; set; }
        public int? OptionalCount { get; set; }
    }

    public sealed class CollectionDest
    {
        public ImmutableHashSet<string> CaseInsensitiveTags { get; set; } = ImmutableHashSet<string>.Empty;
        public ReadOnlyCollection<long> StreamedNumbers { get; set; } = new ReadOnlyCollection<long>(Array.Empty<long>());
        public FrozenDictionary<string, long> CaseInsensitiveScores { get; set; } = FrozenDictionary<string, long>.Empty;
        public ImmutableDictionary<string, long> CaseInsensitiveImmutableScores { get; set; } = ImmutableDictionary<string, long>.Empty;
        public long[][] Jagged { get; set; } = Array.Empty<long[]>();
        public OrderCode RawCode { get; set; }
        public OrderCode? NullableCode { get; set; }
        public string? UnwrappedCode { get; set; }
        public long? OptionalCount { get; set; }
    }

    [Mapper]
    public partial interface DBRuntimeMapper
    {
        DestFromStruct? MapNullableStruct(SourceStruct? derivedSource);
        CollectionDest? MapNullableCollections(CollectionSource? target);
    }

    public static class RuntimeVerifier
    {
        private static IEnumerable<int> YieldNumbers()
        {
            yield return 10;
            yield return 20;
            yield return 30;
        }

        public static void Verify()
        {
            DBRuntimeMapper mapper = new DBRuntimeMapperImpl();

            if (mapper.MapNullableStruct(null) != null)
                throw new InvalidOperationException(""Expected null for null struct source."");

            var structMapped = mapper.MapNullableStruct(new SourceStruct(7, ""ok""))!;
            if (structMapped.Id != 7 || structMapped.Tag != ""ok"")
                throw new InvalidOperationException(""Unexpected struct mapping result."");

            if (mapper.MapNullableCollections(null) != null)
                throw new InvalidOperationException(""Expected null for null reference source."");

            var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ""Alpha"", ""BETA"" };
            var scores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [""KeyOne""] = 42 };
            var colSrc = new CollectionSource
            {
                CaseInsensitiveTags = tags,
                StreamedNumbers = YieldNumbers(),
                CaseInsensitiveScores = scores,
                CaseInsensitiveImmutableScores = scores,
                Jagged = new[] { new[] { 1, 2 }, new[] { 3 } },
                RawCode = ""ORD-100"",
                NullableCode = ""ORD-200"",
                UnwrappedCode = new OrderCode(""ORD-300""),
                OptionalCount = 15
            };

            var colDst = mapper.MapNullableCollections(colSrc)!;
            if (!colDst.CaseInsensitiveTags.Contains(""alpha""))
                throw new InvalidOperationException(""ImmutableHashSet lost case-insensitive comparer."");
            if (colDst.StreamedNumbers.Count != 3 || colDst.StreamedNumbers[2] != 30L)
                throw new InvalidOperationException(""ReadOnlyCollection failed streamed yield mapping."");
            if (!colDst.CaseInsensitiveScores.ContainsKey(""keyone"") || colDst.CaseInsensitiveScores[""KEYONE""] != 42L)
                throw new InvalidOperationException(""FrozenDictionary lost case-insensitive comparer."");
            if (!colDst.CaseInsensitiveImmutableScores.ContainsKey(""keyone"") || colDst.CaseInsensitiveImmutableScores[""KEYONE""] != 42L)
                throw new InvalidOperationException(""ImmutableDictionary lost case-insensitive comparer."");
            if (colDst.Jagged.Length != 2 || colDst.Jagged[0][1] != 2L || colDst.Jagged[1][0] != 3L)
                throw new InvalidOperationException(""Jagged array mapping failed."");
            if (colDst.RawCode.Value != ""ORD-100"" || colDst.NullableCode?.Value != ""ORD-200"" || colDst.UnwrappedCode != ""ORD-300"" || colDst.OptionalCount != 15L)
                throw new InvalidOperationException(""ValueObject or nullable numeric mapping failed."");

            var nullInnerDst = mapper.MapNullableCollections(new CollectionSource { RawCode = ""ORD-0"" })!;
            if (nullInnerDst.NullableCode != null || nullInnerDst.UnwrappedCode != null || nullInnerDst.OptionalCount != null)
                throw new InvalidOperationException(""Null inner properties should map to null."");
        }
    }
}
";

        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            Type verifier = assembly.GetType("RuntimeGateNs.RuntimeVerifier")!;
            verifier.GetMethod("Verify")!.Invoke(null, null);
        });
    }

    private static void AssertValidSyntax(string code)
    {
        var tree = CSharpSyntaxTree.ParseText(code);
        var errors = tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        errors.Should().BeEmpty(because: "generated C# code must be syntactically valid");
    }
}
