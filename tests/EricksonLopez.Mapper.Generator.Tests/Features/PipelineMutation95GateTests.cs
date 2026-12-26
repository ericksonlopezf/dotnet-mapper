// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Pipeline;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public sealed class PipelineMutation95GateTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    public class FakeSymbolProxy : DispatchProxy
    {
        private object? _self;
        private string _name = string.Empty;
        private int _arity;
        private TypeKind _typeKind = TypeKind.Interface;
        private INamedTypeSymbol? _baseType;
        private ImmutableArray<INamedTypeSymbol> _allInterfaces = ImmutableArray<INamedTypeSymbol>.Empty;
        private INamespaceSymbol? _containingNamespace;
        private bool _isGlobalNamespace;
        private string _displayString = string.Empty;
        private ImmutableArray<Location> _locations = ImmutableArray<Location>.Empty;

        public static INamedTypeSymbol CreateNamedType(
            string name,
            TypeKind typeKind = TypeKind.Interface,
            int arity = 0,
            INamedTypeSymbol? baseType = null,
            ImmutableArray<INamedTypeSymbol>? allInterfaces = null,
            INamespaceSymbol? containingNamespace = null,
            ImmutableArray<Location>? locations = null)
        {
            var proxy = Create<INamedTypeSymbol, FakeSymbolProxy>();
            var impl = (FakeSymbolProxy)(object)proxy;
            impl._self = proxy;
            impl._name = name;
            impl._arity = arity;
            impl._typeKind = typeKind;
            impl._baseType = baseType;
            impl._allInterfaces = allInterfaces ?? ImmutableArray<INamedTypeSymbol>.Empty;
            impl._containingNamespace = containingNamespace;
            impl._locations = locations ?? ImmutableArray<Location>.Empty;
            impl._displayString = name;
            return proxy;
        }

        public static INamespaceSymbol CreateNamespace(string displayString, bool isGlobal = false)
        {
            var proxy = Create<INamespaceSymbol, FakeSymbolProxy>();
            var impl = (FakeSymbolProxy)(object)proxy;
            impl._self = proxy;
            impl._displayString = displayString;
            impl._isGlobalNamespace = isGlobal;
            return proxy;
        }

        public void SetAllInterfaces(params INamedTypeSymbol[] interfaces)
        {
            _allInterfaces = ImmutableArray.Create(interfaces);
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null)
            {
                return null;
            }

            return targetMethod.Name switch
            {
                "get_Name" => _name,
                "get_Arity" => _arity,
                "get_TypeKind" => _typeKind,
                "get_BaseType" => _baseType,
                "get_AllInterfaces" => _allInterfaces,
                "get_ContainingType" => null,
                "get_ContainingNamespace" => _containingNamespace,
                "get_IsGlobalNamespace" => _isGlobalNamespace,
                "get_Locations" => _locations,
                "get_DeclaringSyntaxReferences" => ImmutableArray<SyntaxReference>.Empty,
                "ToDisplayString" => _displayString,
                "ToString" => _displayString,
                "Equals" => ReferenceEquals(_self, args != null && args.Length > 0 ? args[0] : null),
                "GetHashCode" => RuntimeHelpers.GetHashCode(_self!),
                _ => targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null
            };
        }
    }

    private static (CSharpCompilation Compilation, SyntaxTree Tree, SemanticModel Model) CompileRaw(
        string source,
        string path = "Test.cs",
        NullableContextOptions nullable = NullableContextOptions.Enable)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: path);
        var comp = CSharpCompilation.Create(
            "PipelineGateTestsAsm",
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable));
        return (comp, tree, comp.GetSemanticModel(tree));
    }

    // 1. AssemblyAttributeExtractor.cs

    [Fact]
    public void TryExtractDiAttribute_WhenCancellationTokenCancelled_ThrowsOperationCanceledException()
    {
        const string source = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration]
";
        var (_, tree, model) = CompileRaw(source);
        var attrList = tree.GetRoot().DescendantNodes().OfType<AttributeListSyntax>().Single();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Action act = () => AssemblyAttributeExtractor.TryExtractDiAttribute(attrList, model, cts.Token);

        act.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void TryExtractDiAttribute_WhenNamedArgsOverloadFailureOrUnmatchedAssemblyAttr_ExtractsExpectedModel()
    {
        // 1. Explicit named arguments + diagnostic message
        const string fullSource = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration(
    MethodName = ""AddCustomDomainMappers"",
    ClassName = ""CustomDomainMapperExtensions"",
    Lifetime = MapperServiceLifetime.Transient,
    IsPublic = false)]
";
        var (_, fullTree, fullModel) = CompileRaw(fullSource);
        var fullAttrList = fullTree.GetRoot().DescendantNodes().OfType<AttributeListSyntax>().Single();

        var extracted = AssemblyAttributeExtractor.TryExtractDiAttribute(fullAttrList, fullModel, CancellationToken.None);
        extracted.Should().NotBeNull();
        extracted!.HasAttribute.Should().BeTrue();
        extracted.MethodName.Should().Be("AddCustomDomainMappers");
        extracted.ClassName.Should().Be("CustomDomainMapperExtensions");
        extracted.Lifetime.Should().Be((int)EricksonLopez.Mapper.MapperServiceLifetime.Transient);
        extracted.IsPublic.Should().BeFalse();
        extracted.MissingServiceCollectionDiagnostic.Should().NotBeNull();
        extracted.MissingServiceCollectionDiagnostic!.Id.Should().Be("ELM028");
        extracted.MissingServiceCollectionDiagnostic.Args.Should().ContainSingle()
            .Which.Should().Be("[GenerateMapperRegistration] requires a reference to 'Microsoft.Extensions.DependencyInjection.Abstractions' (IServiceCollection not found in compilation).");

        // 2. Constructor overload failure: GetSymbolInfo.Symbol == null, falls back to GetTypeInfo(attrSyntax).Type
        const string badCtorSource = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration(123)]
";
        var (_, badTree, badModel) = CompileRaw(badCtorSource);
        var badAttrList = badTree.GetRoot().DescendantNodes().OfType<AttributeListSyntax>().Single();
        var fallbackExtracted = AssemblyAttributeExtractor.TryExtractDiAttribute(badAttrList, badModel, CancellationToken.None);
        fallbackExtracted.Should().NotBeNull();
        fallbackExtracted!.HasAttribute.Should().BeTrue();

        // 3. Attribute applied to a class (with an unrelated assembly attribute so Assembly.GetAttributes() is non-empty but has no match)
        const string misplacedSource = @"
using System.Reflection;
using EricksonLopez.Mapper;
[assembly: AssemblyTitle(""UnrelatedTitle"")]
[GenerateMapperRegistration]
public class MisplacedHolder { }
";
        var (_, misplacedTree, misplacedModel) = CompileRaw(misplacedSource);
        var classAttrList = misplacedTree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single().AttributeLists.Single();
        var defaultExtracted = AssemblyAttributeExtractor.TryExtractDiAttribute(classAttrList, misplacedModel, CancellationToken.None);
        defaultExtracted.Should().NotBeNull();
        defaultExtracted!.HasAttribute.Should().BeTrue();
        defaultExtracted.MethodName.Should().BeNull();
        defaultExtracted.ClassName.Should().BeNull();
        defaultExtracted.Lifetime.Should().Be(0);
        defaultExtracted.IsPublic.Should().BeTrue();
    }

    // 2. AttributeValidator.cs

    [Fact]
    public void IsValidExpression_WhenParenthesizedArithmeticOrNestedParenthesizedThrow_ReturnsExpectedBoolean()
    {
        AttributeValidator.IsValidExpression("(1 + 2) * 3").Should().BeTrue();
        AttributeValidator.IsValidExpression("(42)").Should().BeTrue();
        AttributeValidator.IsValidExpression("new System.Collections.Generic.List<int> { 1, 2 }").Should().BeTrue();
        AttributeValidator.IsValidExpression("x ?? throw new System.Exception()").Should().BeTrue();

        AttributeValidator.IsValidExpression("x ?? (throw new System.Exception())").Should().BeFalse();
        AttributeValidator.IsValidExpression("true ? 1 : (throw new System.InvalidOperationException())").Should().BeFalse();
        AttributeValidator.IsValidExpression("throw new System.Exception()").Should().BeFalse();
        AttributeValidator.IsValidExpression("(throw new System.Exception())").Should().BeFalse();
        AttributeValidator.IsValidExpression("a = 1").Should().BeFalse();
        AttributeValidator.IsValidExpression("").Should().BeFalse();
        AttributeValidator.IsValidExpression(null).Should().BeFalse();
    }

    [Fact]
    public void ValidateConverterType_WhenAbstractWithPublicCtorOrMultiCtorConcrete_ValidatesConstructibility()
    {
        const string abstractWithPublicCtorSource = @"
using EricksonLopez.Mapper;

namespace ConvTestNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

public abstract class AbstractPublicCtorConverter : IConverter<Src, Dst>
{
    public AbstractPublicCtorConverter() { }
    public abstract Dst Convert(Src source);
}

[Mapper]
public partial class BadConvMapper
{
    [UseConverter(typeof(AbstractPublicCtorConverter))]
    public partial Dst Map(Src s);
}
";
        var (badDiags, badGenerated, _) = GeneratorTestHelper.RunGenerator(abstractWithPublicCtorSource, verifyEmittedCodeCompiles: false);
        badDiags.Should().ContainSingle(d => d.Id == "ELM013");
        badGenerated.Should().BeEmpty();

        const string multiCtorValidSource = @"
using EricksonLopez.Mapper;

namespace ConvTestNs2;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

public class MultiCtorConverter : IConverter<Src, Dst>
{
    private readonly int _offset;
    public MultiCtorConverter(int offset) { _offset = offset; }
    public MultiCtorConverter() { _offset = 100; }
    public Dst Convert(Src source) => new Dst { Id = source.Id + _offset };
}

[Mapper]
public partial class GoodConvMapper
{
    [UseConverter(typeof(MultiCtorConverter))]
    public partial Dst Map(Src s);
}
";
        var (goodDiags, _) = GeneratorTestHelper.EmitAndExecute(multiCtorValidSource, asm =>
        {
            var mapperType = asm.GetType("ConvTestNs2.GoodConvMapper")!;
            var srcType = asm.GetType("ConvTestNs2.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 23);

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(123);
        });
        goodDiags.Should().BeEmpty();
    }

    [Fact]
    public void TryValidateConverterField_WhenNullInvalidMissingWrongTypeOrWriteOnlyProperty_ReturnsFalseWithExactDiagnostics()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace ConvFieldGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
public class Other { public int Id { get; set; } }

public class ValidConv : IConverter<Src, Dst>
{
    public Dst Convert(Src source) => new Dst { Id = source.Id };
}

public class WrongConv : IConverter<Src, Other>
{
    public Other Convert(Src source) => new Other { Id = source.Id };
}

[Mapper]
public partial class FieldMapper
{
    private readonly WrongConv _wrongConv = new();
    private ValidConv WriteOnlyConv { set { } }

    [UseConverter(nameof(WriteOnlyConv))]
    public partial Dst Map(Src s);
}
";
        var (comp, _, _) = CompileRaw(source);
        var mapperSymbol = comp.GetTypeByMetadataName("ConvFieldGateNs.FieldMapper")!;
        var methodSymbol = mapperSymbol.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var srcType = methodSymbol.Parameters[0].Type;
        var dstType = methodSymbol.ReturnType;
        var attr = methodSymbol.GetAttributes().Single();

        // 1. Null fieldName
        var nullDiags = new List<DiagnosticInfo>();
        bool nullOk = AttributeValidator.TryValidateConverterField(
            mapperSymbol, null, srcType, dstType, attr, methodSymbol, comp, nullDiags, out var nullOut);
        nullOk.Should().BeFalse();
        nullOut.Should().BeNull();
        nullDiags.Should().ContainSingle();
        nullDiags[0].Id.Should().Be("ELM026");
        nullDiags[0].Args.ToArray().Should().Equal("UseConverter", string.Empty);

        // 2. Invalid identifier fieldName
        var invalidDiags = new List<DiagnosticInfo>();
        bool invalidOk = AttributeValidator.TryValidateConverterField(
            mapperSymbol, "123-bad!", srcType, dstType, attr, methodSymbol, comp, invalidDiags, out var invalidOut);
        invalidOk.Should().BeFalse();
        invalidOut.Should().BeNull();
        invalidDiags.Should().ContainSingle();
        invalidDiags[0].Id.Should().Be("ELM026");
        invalidDiags[0].Args.ToArray().Should().Equal("UseConverter", "123-bad!");

        // 3. Valid identifier not found on mapper
        var missingDiags = new List<DiagnosticInfo>();
        bool missingOk = AttributeValidator.TryValidateConverterField(
            mapperSymbol, "_missingField", srcType, dstType, attr, methodSymbol, comp, missingDiags, out var missingOut);
        missingOk.Should().BeFalse();
        missingOut.Should().BeNull();
        missingDiags.Should().ContainSingle();
        missingDiags[0].Id.Should().Be("ELM026");
        missingDiags[0].Args.ToArray().Should().Equal("UseConverter", "_missingField");

        // 4. Write-only property on mapper (p.GetMethod == null)
        var writeOnlyDiags = new List<DiagnosticInfo>();
        bool writeOnlyOk = AttributeValidator.TryValidateConverterField(
            mapperSymbol, "WriteOnlyConv", srcType, dstType, attr, methodSymbol, comp, writeOnlyDiags, out var writeOnlyOut);
        writeOnlyOk.Should().BeFalse();
        writeOnlyOut.Should().BeNull();
        writeOnlyDiags.Should().ContainSingle();
        writeOnlyDiags[0].Id.Should().Be("ELM026");
        writeOnlyDiags[0].Args.ToArray().Should().Equal("UseConverter", "WriteOnlyConv");

        // 5. Existing field with incompatible IConverter<,>
        var wrongDiags = new List<DiagnosticInfo>();
        bool wrongOk = AttributeValidator.TryValidateConverterField(
            mapperSymbol, "_wrongConv", srcType, dstType, attr, methodSymbol, comp, wrongDiags, out var wrongOut);
        wrongOk.Should().BeFalse();
        wrongOut.Should().BeNull();
        wrongDiags.Should().ContainSingle();
        wrongDiags[0].Id.Should().Be("ELM013");
    }

    [Fact]
    public void ValidateUnknownIgnores_WhenPropsParamsDottedPathsAndDiamondInterfacesPresent_EmitsExactWarningsOnlyForUnknowns()
    {
        const string validIgnoresSource = @"
using EricksonLopez.Mapper;

namespace IgnoreGateNs;

public interface IA { int Code { get; } }
public interface IB { int Code { get; } }
public interface IDiamond : IA, IB { int Id { get; } }

public class ChildSrc { public string Secret { get; set; } = """"; }
public class FullSrc
{
    public int Id { get; set; }
    public string ExtraSrc { get; set; } = """";
    public ChildSrc Child { get; set; } = new();
}

public class MultiPropDst
{
    public int Id { get; set; }
    public string ExtraDst { get; set; } = """";
}

public class CtorParamOnlyDst
{
    public int Id { get; }
    public CtorParamOnlyDst(int id, int ctorOnlyFlag = 7)
    {
        Id = id;
    }
}

public class SimpleDst
{
    public int Id { get; set; }
}

[Mapper]
public partial class ValidIgnoreMapper
{
    [MapIgnore(""ExtraDst"")]
    [MapIgnoreSource(""ExtraSrc"")]
    [MapIgnoreSource(""Child.Secret"")]
    public partial MultiPropDst MapProps(FullSrc s);

    [MapIgnore(""ctorOnlyFlag"")]
    public partial CtorParamOnlyDst MapCtorOnly(FullSrc s);

    [MapIgnoreSource(""Code"")]
    public partial SimpleDst MapDiamond(IDiamond s);
}
";
        var (validDiags, _, _) = GeneratorTestHelper.RunGenerator(validIgnoresSource, verifyEmittedCodeCompiles: true);
        validDiags.Should().BeEmpty();

        const string invalidIgnoresSource = @"
using EricksonLopez.Mapper;

namespace IgnoreGateBadNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class InvalidIgnoreMapper
{
    [MapIgnore(""UnknownDst"")]
    [MapIgnoreSource(""UnknownSrc"")]
    public partial Dst Map(Src s);
}
";
        var (badDiags, _, badComp) = GeneratorTestHelper.RunGenerator(invalidIgnoresSource, verifyEmittedCodeCompiles: true);
        badDiags.Should().HaveCount(2);
        badDiags.Should().Contain(d =>
            d.Id == "ELM029" &&
            d.GetMessage() == "[MapIgnore(\"UnknownDst\")] references unknown destination member 'UnknownDst'.");
        badDiags.Should().Contain(d =>
            d.Id == "ELM029" &&
            d.GetMessage() == "[MapIgnoreSource(\"UnknownSrc\")] references unknown source member 'UnknownSrc'.");

        // Direct call with selectedCtorOrFactory == null to ensure null guard on selectedCtorOrFactory
        var mapperSym = badComp.GetTypeByMetadataName("IgnoreGateBadNs.InvalidIgnoreMapper")!;
        var methodSym = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var mapIgnoreAttr = methodSym.GetAttributes().First(a => a.AttributeClass?.Name == "MapIgnoreAttribute");
        var directDiags = new List<DiagnosticInfo>();
        AttributeValidator.ValidateUnknownIgnores(
            methodSym,
            methodSym.Parameters[0].Type,
            MemberResolutionEngine.GetAllProperties(methodSym.Parameters[0].Type),
            MemberResolutionEngine.GetAllProperties(methodSym.ReturnType),
            selectedCtorOrFactory: null,
            new List<(string, AttributeData)> { ("UnknownDst", mapIgnoreAttr) },
            new List<(string, AttributeData)>(),
            directDiags);
        directDiags.Should().ContainSingle().Which.Id.Should().Be("ELM029");
    }

    // =========================================================================
    // 3. ConstructionResolver.cs
    // =========================================================================

    [Fact]
    public void TryResolveConstruction_WhenMissingFactoryAbstractPrivateOrAmbiguousCtor_ReturnsFalseWithExactSingleDiagnostic()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace CtorFailGateNs;

public class Src { public int Id { get; set; } }

public class FactoryTarget
{
    public int Id { get; set; }
    public int UnmappedExtra { get; set; }
}

public abstract class AbstractWithPublicCtor
{
    public AbstractWithPublicCtor() { }
    public int Id { get; set; }
    public int UnmappedExtra { get; set; }
}

public class PrivateCtorTarget
{
    private PrivateCtorTarget() { }
    public int Id { get; set; }
    public int UnmappedExtra { get; set; }
}

public class AmbiguousCtorTarget
{
    public int Id { get; }
    public AmbiguousCtorTarget(int id) { Id = id; }
    public AmbiguousCtorTarget(int id, string label) { Id = id; }
}

[Mapper]
public partial class FailMissingFactoryMapper
{
    [MapFactory(""NonExistentCreate"")]
    public partial FactoryTarget Map(Src s);
}

[Mapper]
public partial class FailAbstractMapper
{
    public partial AbstractWithPublicCtor Map(Src s);
}

[Mapper]
public partial class FailPrivateCtorMapper
{
    public partial PrivateCtorTarget Map(Src s);
}

[Mapper]
public partial class FailAmbiguousCtorMapper
{
    public partial AmbiguousCtorTarget Map(Src s);
}
";
        var (diags, _, comp) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        // Each mapper stops at TryResolveConstruction without falling through to MemberMappingResolver (so zero ELM001 for UnmappedExtra)
        diags.Where(d => d.Id == "ELM001").Should().BeEmpty();
        diags.Should().ContainSingle(d => d.Id == "ELM017");
        diags.Where(d => d.Id == "ELM002").Should().HaveCount(2);
        diags.Should().ContainSingle(d => d.Id == "ELM007");

        // Also invoke ConstructionResolver.TryResolveConstruction directly to assert exact boolean return & out values
        foreach (string mapperName in new[] { "FailMissingFactoryMapper", "FailAbstractMapper", "FailPrivateCtorMapper", "FailAmbiguousCtorMapper" })
        {
            var mapperSym = comp.GetTypeByMetadataName($"CtorFailGateNs.{mapperName}")!;
            var methodSym = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
            var allTargetProps = MemberResolutionEngine.GetAllProperties(methodSym.ReturnType);
            var targetProps = allTargetProps.Where(p => !p.IsReadOnly && p.SetMethod != null).ToList();
            var localDiags = new List<DiagnosticInfo>();
            var ctx = new MethodMappingContext(
                mapperSym, methodSym, comp, new List<IMethodSymbol> { methodSym },
                methodSym.Parameters[0].Type, methodSym.ReturnType, methodSym.Parameters[0].Type, methodSym.ReturnType,
                "s", MemberResolutionEngine.GetAllProperties(methodSym.Parameters[0].Type),
                new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
                isStrict: true, enumStrategy: 0, enumIgnoreCase: false, localDiags);

            bool ok = ConstructionResolver.TryResolveConstruction(
                ctx, allTargetProps, ref targetProps, out _, out var selected, out bool hasSetsReq);

            ok.Should().BeFalse();
            selected.Should().BeNull();
            hasSetsReq.Should().BeFalse();
            localDiags.Should().ContainSingle();
        }
    }

    [Fact]
    public void TryResolveConstruction_WhenStructHasEqualityContractPrivateSetterOrDerivedRecordCopyCtor_SelectsExpectedConstructor()
    {
        const string structSource = @"
using System;
using EricksonLopez.Mapper;

namespace StructCtorGateNs;

public class Src { public int Id { get; set; } }

public struct StructWithEqualityContract
{
    public Type EqualityContract => typeof(StructWithEqualityContract);
    public int Id { get; set; }

    public StructWithEqualityContract() { Id = 0; }
    public StructWithEqualityContract(int id, string requiredUnmapped) { Id = id; }
}

public struct StructWithPrivateSetter
{
    public int Id { get; private set; }

    public StructWithPrivateSetter() { Id = -1; }
    public StructWithPrivateSetter(int id) { Id = id; }
}

[Mapper]
public partial class StructCtorMapper
{
    public partial StructWithEqualityContract MapWithEq(Src s);
    public partial StructWithPrivateSetter MapWithPrivSet(Src s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(structSource, asm =>
        {
            var mapperType = asm.GetType("StructCtorGateNs.StructCtorMapper")!;
            var srcType = asm.GetType("StructCtorGateNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 88);

            var eqRes = mapperType.GetMethod("MapWithEq")!.Invoke(mapper, new[] { src })!;
            eqRes.GetType().GetProperty("Id")!.GetValue(eqRes).Should().Be(88);

            var privRes = mapperType.GetMethod("MapWithPrivSet")!.Invoke(mapper, new[] { src })!;
            privRes.GetType().GetProperty("Id")!.GetValue(privRes).Should().Be(88);
        });
        diags.Should().BeEmpty();

        // Record whose only accessible constructor to a derived record mapper is the synthesized 1-param copy constructor:
        // implicitParamlessCtor must require BOTH Parameters.Length == 0 && IsImplicitlyDeclared
        const string recordCopyCtorSource = @"
using EricksonLopez.Mapper;

namespace RecordCopyGateNs;

public class Src { public int Id { get; set; } }

public record BaseLockedRecord
{
    private BaseLockedRecord() { }
    public int Id { get; set; }
}

[Mapper]
public partial record DerivedRecordMapper : BaseLockedRecord
{
    public DerivedRecordMapper() : base((BaseLockedRecord)null!) { }
    public partial BaseLockedRecord Map(Src s);
}
";
        var (recComp, _, _) = CompileRaw(recordCopyCtorSource);
        var recMapper = recComp.GetTypeByMetadataName("RecordCopyGateNs.DerivedRecordMapper")!;
        var recResult = MapperGenerator.ProcessMapperSymbolResult(recMapper, recComp, CancellationToken.None);
        recResult.Should().NotBeNull();
        recResult!.Diagnostics.HasErrors.Should().BeTrue();
    }

    [Fact]
    public void TryResolveConstruction_WhenSetsRequiredMembersValidFakeNamespaceOrOtherCodeAnalysisAttr_DistinguishesExactAttribute()
    {
        const string validSetsRequiredSource = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace SetsReqValidNs;

public class Src { public int Id { get; set; } }

public class DstWithSetsReq
{
    public required int Id { get; init; }
    public required string UnmappedRequired { get; init; }

    [SetsRequiredMembers]
    public DstWithSetsReq(int id)
    {
        Id = id;
        UnmappedRequired = ""satisfied-by-ctor"";
    }
}

[Mapper(StrictMapping = false)]
public partial class ValidSetsReqMapper
{
    public partial DstWithSetsReq Map(Src s);
}
";
        var (validDiags, _) = GeneratorTestHelper.EmitAndExecute(validSetsRequiredSource, asm =>
        {
            var mapperType = asm.GetType("SetsReqValidNs.ValidSetsReqMapper")!;
            var srcType = asm.GetType("SetsReqValidNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 42);

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(42);
            dst.GetType().GetProperty("UnmappedRequired")!.GetValue(dst).Should().Be("satisfied-by-ctor");
        });
        validDiags.Should().BeEmpty();

        // Same namespace (System.Diagnostics.CodeAnalysis) but different attribute name (SuppressMessageAttribute)
        const string wrongNameSameNsSource = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace SetsReqWrongNameNs;

public class Src { public int Id { get; set; } }

public class DstWithSuppressMsg
{
    public required int Id { get; init; }
    public required string UnmappedRequired { get; init; }

    [SuppressMessage(""Category"", ""CA0000"")]
    public DstWithSuppressMsg(int id) { Id = id; }
}

[Mapper(StrictMapping = false)]
public partial class WrongNameSetsReqMapper
{
    public partial DstWithSuppressMsg Map(Src s);
}
";
        var (wrongNameDiags, _, _) = GeneratorTestHelper.RunGenerator(wrongNameSameNsSource, verifyEmittedCodeCompiles: false);
        wrongNameDiags.Should().ContainSingle(d =>
            d.Id == "ELM028" &&
            d.GetMessage().Contains("Required destination member 'UnmappedRequired'", StringComparison.Ordinal));

        // Same attribute name (SetsRequiredMembersAttribute) but custom non-BCL namespace
        const string wrongNsSameNameSource = @"
using System;
using EricksonLopez.Mapper;

namespace CustomSpoofNs
{
    [AttributeUsage(AttributeTargets.Constructor)]
    public sealed class SetsRequiredMembersAttribute : Attribute { }
}

namespace SetsReqWrongNs
{
    using CustomSpoofNs;

    public class Src { public int Id { get; set; } }

    public class DstWithSpoofedAttr
    {
        public required int Id { get; init; }
        public required string UnmappedRequired { get; init; }

        [SetsRequiredMembers]
        public DstWithSpoofedAttr(int id) { Id = id; }
    }

    [Mapper(StrictMapping = false)]
    public partial class WrongNsSetsReqMapper
    {
        public partial DstWithSpoofedAttr Map(Src s);
    }
}
";
        var (wrongNsDiags, _, _) = GeneratorTestHelper.RunGenerator(wrongNsSameNameSource, verifyEmittedCodeCompiles: false);
        wrongNsDiags.Should().ContainSingle(d =>
            d.Id == "ELM028" &&
            d.GetMessage().Contains("Required destination member 'UnmappedRequired'", StringComparison.Ordinal));
    }

    // =========================================================================
    // 4. CrossMapperCycleScanner.cs
    // =========================================================================

    [Fact]
    public void CollectCrossMapperEdges_WhenCancelledOrTreeMissingFromCompilation_HandlesCleanly()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace CycleCancelNs;

public class S { public int Id { get; set; } }
public class D { public int Id { get; set; } }

[Mapper]
public partial class CancelMapper
{
    public partial D Map(S s);
    public D Helper(S s) => Map(s);
}
";
        var (comp, _, _) = CompileRaw(source);
        var mapperSym = comp.GetTypeByMetadataName("CycleCancelNs.CancelMapper")!;
        var mapMethods = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().ToList();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // 1. Cancelled during rootMethods loop (L26)
        Action actRootLoop = () => CrossMapperCycleScanner.CollectCrossMapperEdges(mapperSym, mapMethods, comp, cts.Token);
        actRootLoop.Should().Throw<OperationCanceledException>();

        // 2. Cancelled inside ScanMethodBodyInvocations when rootMethods is empty (L122)
        Action actBodyLoop = () => CrossMapperCycleScanner.CollectCrossMapperEdges(mapperSym, new List<IMethodSymbol>(), comp, cts.Token);
        actBodyLoop.Should().Throw<OperationCanceledException>();

        // 3. Compilation missing the syntax tree (L117)
        var emptyComp = comp.RemoveAllSyntaxTrees();
        var edges = CrossMapperCycleScanner.CollectCrossMapperEdges(mapperSym, mapMethods, emptyComp, CancellationToken.None);
        edges.Should().BeEmpty();
    }

    [Fact]
    public void CollectCrossMapperEdges_WhenRootPartialImplSelfConverterContravariantConverterAndIgnoreNameOverlap_BuildsExactGraph()
    {
        // 1. Root partial implementation method edge + ELM010 specifically on MapperA.MapA
        const string partialImplCycleSource = @"
using EricksonLopez.Mapper;

namespace PartialImplCycleNs;

public class NodeA { public NodeB? Next { get; set; } }
public class NodeB { public NodeA? Back { get; set; } }
public class DtoA { public DtoB? Next { get; set; } }
public class DtoB { public DtoA? Back { get; set; } }

[Mapper]
public partial class MapperA
{
    private readonly MapperB _b = new();

    public partial DtoA MapA(NodeA s);

    public partial DtoB MapBLocal(NodeB b);
    public partial DtoB MapBLocal(NodeB b) => _b.MapB(b);
}

public class ConvBToA : IConverter<NodeB, DtoB>
{
    public DtoB Convert(NodeB source) => new DtoB { Back = source.Back is null ? null : new MapperA().MapA(source.Back) };
}

[Mapper]
public partial class MapperB
{
    [UseConverter(typeof(ConvBToA))]
    public partial DtoB MapB(NodeB s);
}
";
        var (pDiags, _, pComp) = GeneratorTestHelper.RunGenerator(partialImplCycleSource, verifyEmittedCodeCompiles: false);
        pDiags.Should().Contain(d => d.Id == "ELM010" && d.GetMessage().Contains("'MapA'", StringComparison.Ordinal));

        var mapperASym = pComp.GetTypeByMetadataName("PartialImplCycleNs.MapperA")!;
        var mapperAMethods = MethodSignatureCollector.CollectCandidateMethods(mapperASym, false, new List<DiagnosticInfo>(), CancellationToken.None);
        var mapperAEdges = CrossMapperCycleScanner.CollectCrossMapperEdges(mapperASym, mapperAMethods, pComp, CancellationToken.None);
        mapperAEdges.Should().ContainKey("MapBLocal(global::PartialImplCycleNs.NodeB)");

        // 2. RootMapper itself implements IConverter<B, DtoB> and is referenced by MapperB via [UseConverter(typeof(RootMapper))]:
        // visitedTypes.Add(rootMapper) must prevent RootMapper from being re-enqueued as an external mapper
        const string selfConverterSource = @"
using EricksonLopez.Mapper;

namespace SelfConvNs;

public class Leaf { public int Id { get; set; } }
public class LeafDto { public int Id { get; set; } }
public class A { public Leaf? Leaf { get; set; } }
public class ADto { public LeafDto? Leaf { get; set; } }
public class B { public int Id { get; set; } }
public class BDto { public int Id { get; set; } }

[Mapper]
public partial class RootMapper : IConverter<B, BDto>
{
    private readonly MapperB _b = new();
    public partial ADto MapA(A s);
    public partial LeafDto MapLeaf(Leaf s);
    public BDto CallB(B b) => _b.MapB(b);
    public BDto Convert(B source) => new BDto { Id = source.Id };
}

[Mapper]
public partial class MapperB
{
    [UseConverter(typeof(RootMapper))]
    public partial BDto MapB(B s);
}
";
        var (selfComp, _, _) = CompileRaw(selfConverterSource);
        var rootMapperSym = selfComp.GetTypeByMetadataName("SelfConvNs.RootMapper")!;
        var rootMethods = MethodSignatureCollector.CollectCandidateMethods(rootMapperSym, false, new List<DiagnosticInfo>(), CancellationToken.None);
        var selfEdges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapperSym, rootMethods, selfComp, CancellationToken.None);
        selfEdges.Should().NotContainKey("MapA(global::SelfConvNs.A)");

        // 3. Contravariant converter (Convert takes BaseNode while method takes DerivedNode, plus 2-arg Convert overload)
        const string contravariantCycleSource = @"
using EricksonLopez.Mapper;

namespace ContraCycleNs;

public class BaseNode { public DerivedNode? Next { get; set; } }
public class DerivedNode : BaseNode { }
public class Dto { public Dto? Next { get; set; } }

public class BaseNodeConverter : IConverter<BaseNode, Dto>
{
    public void Convert(int a, int b) { }
    public Dto Convert(BaseNode source) => new Dto { Next = source.Next is null ? null : new ContraMapper().MapDerived(source.Next) };
}

[Mapper]
public partial class ContraMapper
{
    [UseConverter(typeof(BaseNodeConverter))]
    public partial Dto MapDerived(DerivedNode s);
}
";
        var (contraDiags, _, _) = GeneratorTestHelper.RunGenerator(contravariantCycleSource, verifyEmittedCodeCompiles: false);
        contraDiags.Should().Contain(d => d.Id == "ELM010");

        // 4. [MapIgnore("_unusedConv")] where mapper happens to have a field named _unusedConv (must NOT treat MapIgnore as UseConverter!)
        const string ignoreOverlapSource = @"
using EricksonLopez.Mapper;

namespace IgnoreOverlapNs;

public class Src { public int Id { get; set; } }
public class Dst
{
    public int Id { get; set; }
    public int _unusedConv { get; set; }
}

public class UnusedCyclicConv : IConverter<Src, Dst>
{
    public Dst Convert(Src source) => new SafeMapper().Map(source);
}

[Mapper]
public partial class SafeMapper
{
    private readonly UnusedCyclicConv _unusedConv = new();

    [MapIgnore(""_unusedConv"")]
    public partial Dst Map(Src s);
}
";
        var (safeDiags, _, _) = GeneratorTestHelper.RunGenerator(ignoreOverlapSource, verifyEmittedCodeCompiles: true);
        safeDiags.Where(d => d.Id == "ELM010").Should().BeEmpty();
    }

    [Fact]
    public void CollectCrossMapperEdges_WhenExternalMappersHaveMultipleAttributesGettersAbstractAndNonMappingMethods_FiltersAccurately()
    {
        // 1. External mapper with MULTIPLE class-level attributes ([Mapper, EnumMappingStrategy(...)]) in a real cycle -> must still detect isMapper == true
        const string multiAttrCycleSource = @"
using EricksonLopez.Mapper;

namespace MultiAttrExtCycleNs;

public class A { public B? B { get; set; } }
public class B { public A? A { get; set; } }
public class ADto { public BDto? B { get; set; } }
public class BDto { public ADto? A { get; set; } }

public class ConvAToB : IConverter<A, ADto>
{
    public ADto Convert(A s) => new ADto { B = s.B is null ? null : new MultiAttrMapperB().MapB(s.B) };
}

[Mapper]
public partial class MapperA
{
    [UseConverter(typeof(ConvAToB))]
    public partial ADto MapA(A s);
}

[Mapper]
[EnumMappingStrategy(EnumMappingStrategy.ByName)]
public partial class MultiAttrMapperB
{
    public partial BDto MapB(B s);
    public ADto MapABridge(A a) => new MapperA().MapA(a);
}
";
        var (cycleDiags, _, _) = GeneratorTestHelper.RunGenerator(multiAttrCycleSource, verifyEmittedCodeCompiles: false);
        cycleDiags.Should().Contain(d => d.Id == "ELM010");

        // 2. Non-cyclic graph containing decoys that would create false ELM010 cycles if any filter condition in CrossMapperCycleScanner is mutated
        const string decoyFilterSource = @"
using System;
using EricksonLopez.Mapper;

namespace DecoyCycleFilterNs;

[AttributeUsage(AttributeTargets.Method)]
public sealed class TwoTypesDecoyAttribute : Attribute
{
    public TwoTypesDecoyAttribute(Type a, Type b) { }
}

public class RootSrc { public MidSrc? Mid { get; set; } }
public class RootDst { public MidDst? Mid { get; set; } }
public abstract class BasePolySrc { public int Id { get; set; } }
public class SubPolySrc : BasePolySrc { }
public class UnmappedPolySrc : BasePolySrc { }
public abstract class BasePolyDst { public int Id { get; set; } }
public class SubPolyDst : BasePolyDst { }
public class UnmappedPolyDst : BasePolyDst { }

public class ChildSrc { public int Val { get; set; } }
public class ChildDst { public int Val { get; set; } }
public class WrongDst { public int Val { get; set; } }

public class MidSrc { public ChildSrc? Child { get; set; } }
public class MidDst { public ChildDst? Child { get; set; } }

public class CyclicPoisonConverter : IConverter<MidSrc, MidDst>
{
    public MidDst Convert(MidSrc s)
    {
        _ = new RootCleanMapper().MapRoot(new RootSrc());
        return new MidDst();
    }
}

public interface INonMapperService
{
    [UseConverter(typeof(CyclicPoisonConverter))]
    MidDst ProcessNonMapper(MidSrc s);
}

public class MidBridgeConverter : IConverter<RootSrc, RootDst>
{
    private readonly INonMapperService _svc = null!;
    private readonly ExternalAbstractMapper _absMapper = null!;
    private readonly IExternalIfaceMapper _ifaceMapper = null!;

    public RootDst Convert(RootSrc source)
    {
        if (source.Mid == null) return new RootDst();
        _ = _svc.ProcessNonMapper(source.Mid);
        _ = _ifaceMapper.MapPoly(new SubPolySrc());
        return new RootDst { Mid = _absMapper.MapMid(source.Mid) };
    }
}

[Mapper]
public abstract partial class ExternalAbstractMapper
{
    // Property getter & constructor calling back into RootCleanMapper (must NOT be scanned as ordinary methods)
    public ExternalAbstractMapper()
    {
        if (false) _ = new RootCleanMapper().MapRoot(new RootSrc());
    }

    public RootDst PoisonGetter => new RootCleanMapper().MapRoot(new RootSrc());

    // Valid generated partial mapping methods
    [TwoTypesDecoy(typeof(SubPolySrc), typeof(WrongDst))]
    public partial MidDst MapMid(MidSrc s);
    public partial ChildDst MapChild(ChildSrc s);

    // Wrong return type overloads that call RootCleanMapper (must NOT match ChildSrc->ChildDst or SubPolySrc->SubPolyDst)
    public WrongDst MapWrongChild(ChildSrc s)
    {
        _ = new RootCleanMapper().MapRoot(new RootSrc());
        return new WrongDst();
    }

    public WrongDst MapWrongPoly(SubPolySrc s)
    {
        _ = new RootCleanMapper().MapRoot(new RootSrc());
        return new WrongDst();
    }

    // Non-generated methods with [UseConverter(typeof(CyclicPoisonConverter))] that must NOT be treated as generated mapping methods:
    [UseConverter(typeof(CyclicPoisonConverter))]
    public abstract MidDst AbstractNonPartialHook(MidSrc s);

    [UseConverter(typeof(CyclicPoisonConverter))]
    public MidDst OrdinaryImplementedHelper(MidSrc s) => new MidDst();

    [UseConverter(typeof(CyclicPoisonConverter))]
    public MidDst TwoParamHelper(MidSrc s, int flag) => new MidDst();

    [UseConverter(typeof(CyclicPoisonConverter))]
    public void VoidOneParamHelper(MidSrc s) { }

    [UseConverter(typeof(CyclicPoisonConverter))]
    public partial MidDst UserPartialHelper(MidSrc s);
    public partial MidDst UserPartialHelper(MidSrc s) => new MidDst();
}

[Mapper]
public partial interface IExternalIfaceMapper
{
    // Unmatched MapDerivedType (no MapUnmappedPoly method exists on interface -> FirstOrDefault must return null, not throw)
    [MapDerivedType(typeof(SubPolySrc), typeof(SubPolyDst))]
    [MapDerivedType(typeof(UnmappedPolySrc), typeof(UnmappedPolyDst))]
    BasePolyDst MapPoly(BasePolySrc s);

    SubPolyDst MapSub(SubPolySrc s);

    // Default interface implementation (not abstract -> must NOT be treated as generated interface method)
    [UseConverter(typeof(CyclicPoisonConverter))]
    MidDst DefaultIfaceMethod(MidSrc s) => new MidDst();
}

[Mapper]
public partial class RootCleanMapper
{
    public RootCleanMapper()
    {
        if (false) _ = new ExternalAbstractMapperImplPlaceholder();
    }

    public RootDst RootPoisonGetter => MapRoot(new RootSrc());

    [UseConverter(typeof(MidBridgeConverter))]
    public partial RootDst MapRoot(RootSrc s);
}

public class ExternalAbstractMapperImplPlaceholder { }
";
        var (cleanDiags, _, cleanComp) = GeneratorTestHelper.RunGenerator(decoyFilterSource, verifyEmittedCodeCompiles: true);
        cleanDiags.Where(d => d.Id == "ELM010").Should().BeEmpty();

        var rootSym = cleanComp.GetTypeByMetadataName("DecoyCycleFilterNs.RootCleanMapper")!;
        var rootCandidates = MethodSignatureCollector.CollectCandidateMethods(rootSym, false, new List<DiagnosticInfo>(), CancellationToken.None);
        var cleanEdges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootSym, rootCandidates, cleanComp, CancellationToken.None);
        cleanEdges.Keys.Should().NotContain(k => k.Contains("PoisonGetter", StringComparison.Ordinal) || k.Contains(".ctor", StringComparison.Ordinal));
    }

    // =========================================================================
    // 5. DiagnosticLocationHelper.cs
    // =========================================================================

    [Fact]
    public void CreateDiagnosticAndRehydrateLocation_WhenBoundarySpansColumnsAndMixedTreesProvided_ResolvesExactLocations()
    {
        var treeWithPath = CSharpSyntaxTree.ParseText("// line 0\n// line 1\npublic class Foo { }\n", path: "Foo.cs");
        var treeNoPath = CSharpSyntaxTree.ParseText("// line 0\n// line 1\npublic class Bar { }\n", path: "");
        var compMixed = CSharpCompilation.Create("MixedLocComp", new[] { treeWithPath, treeNoPath });

        // 1. CreateDiagnostic preserves FilePath when SourceTree != null and "" when Location.None
        var createdNamed = DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.UnmappedDestinationMember,
            Location.Create(treeWithPath, new TextSpan(0, 5)),
            "PropA");
        createdNamed.FilePath.Should().Be("Foo.cs");

        var createdNone = DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.UnmappedDestinationMember,
            Location.None,
            "PropB");
        createdNone.FilePath.Should().BeEmpty();

        // 2. Named tree: Start == 0, Length > 0 must NOT be overwritten by Line/Column
        var diagStartZeroLenPos = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 1, 4, new[] { "X" }.AsEquatableArray(), 0, 6);
        var locStartZeroLenPos = DiagnosticLocationHelper.RehydrateLocation(diagStartZeroLenPos, compMixed, CancellationToken.None);
        locStartZeroLenPos.SourceTree.Should().BeSameAs(treeWithPath);
        locStartZeroLenPos.SourceSpan.Should().Be(new TextSpan(0, 6));

        // 3. Named tree: Start > 0, Length == 0 must NOT be overwritten by Line/Column
        var diagStartPosLenZero = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 1, 4, new[] { "X" }.AsEquatableArray(), 7, 0);
        var locStartPosLenZero = DiagnosticLocationHelper.RehydrateLocation(diagStartPosLenZero, compMixed, CancellationToken.None);
        locStartPosLenZero.SourceTree.Should().BeSameAs(treeWithPath);
        locStartPosLenZero.SourceSpan.Should().Be(new TextSpan(7, 0));

        // 4. Named tree: Column larger than line length clamps to line.End - line.Start (kills line.End + line.Start),
        //    plus Line == 0 / Column > 0 and Line > 0 / Column == 0 combinations
        var line2 = treeWithPath.GetText().Lines[2];
        var diagLargeCol = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 2, 500, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locLargeCol = DiagnosticLocationHelper.RehydrateLocation(diagLargeCol, compMixed, CancellationToken.None);
        locLargeCol.SourceTree.Should().BeSameAs(treeWithPath);
        locLargeCol.SourceSpan.Should().Be(new TextSpan(line2.End, 0));

        var diagNamedColOnly = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 0, 4, new[] { "X" }.AsEquatableArray(), 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(diagNamedColOnly, compMixed, CancellationToken.None).SourceSpan.Should().Be(new TextSpan(4, 0));

        var diagNamedLineOnly = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 2, 0, new[] { "X" }.AsEquatableArray(), 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(diagNamedLineOnly, compMixed, CancellationToken.None).SourceSpan.Should().Be(new TextSpan(line2.Start, 0));

        // 5. Named tree FOUND, but TextSpan.End > matchingTree.Length falls back without throwing ArgumentOutOfRangeException
        var diagFoundOob = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "Foo.cs", 0, 0, new[] { "X" }.AsEquatableArray(), 0, 9999);
        var locFoundOob = DiagnosticLocationHelper.RehydrateLocation(diagFoundOob, compMixed, CancellationToken.None);
        locFoundOob.SourceTree.Should().BeNull();
        locFoundOob.GetLineSpan().Path.Should().Be("Foo.cs");

        // 6. Unnamed FilePath ("") in compilation containing BOTH a named tree ("Foo.cs") and one unnamed tree (""):
        //    (0, 0, 0, 0) -> must NOT match unnamed tree (SourceTree == null)
        var diagAllZero = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 0, 0, new[] { "X" }.AsEquatableArray(), 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(diagAllZero, compMixed, CancellationToken.None).SourceTree.Should().BeNull();

        //    Each single positive coordinate individually resolves to treeNoPath:
        var diagOnlyStart = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 0, 0, new[] { "X" }.AsEquatableArray(), 4, 0);
        DiagnosticLocationHelper.RehydrateLocation(diagOnlyStart, compMixed, CancellationToken.None).SourceTree.Should().BeSameAs(treeNoPath);

        var diagOnlyLength = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 0, 0, new[] { "X" }.AsEquatableArray(), 0, 4);
        DiagnosticLocationHelper.RehydrateLocation(diagOnlyLength, compMixed, CancellationToken.None).SourceTree.Should().BeSameAs(treeNoPath);

        var diagOnlyLine = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 1, 0, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locOnlyLine = DiagnosticLocationHelper.RehydrateLocation(diagOnlyLine, compMixed, CancellationToken.None);
        locOnlyLine.SourceTree.Should().BeSameAs(treeNoPath);
        locOnlyLine.GetLineSpan().StartLinePosition.Line.Should().Be(1);

        var diagOnlyCol = new DiagnosticInfo("ELM001", "T", "M {0}", "Cat", 3, true, "", 0, 3, new[] { "X" }.AsEquatableArray(), 0, 0);
        var locOnlyCol = DiagnosticLocationHelper.RehydrateLocation(diagOnlyCol, compMixed, CancellationToken.None);
        locOnlyCol.SourceTree.Should().BeSameAs(treeNoPath);
        locOnlyCol.GetLineSpan().StartLinePosition.Character.Should().Be(3);
    }

    // =========================================================================
    // 6. EnumAttributeHelper.cs
    // =========================================================================

    [Fact]
    public void ParseMapEnumValue_WhenShortArgsOrOneSideNonEnumNumeric_IgnoresInvalidPairsWithoutThrowing()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace EnumAttrGateNs;

public enum SrcState { Active = 1, Inactive = 2 }
public enum DstState { Enabled = 10, Disabled = 20 }

[Mapper]
public partial class EnumAttrMapper
{
    [MapIgnore(""Unused"")]
    [MapEnumValue(SrcState.Active, 999)]
    [MapEnumValue(999, DstState.Disabled)]
    [MapEnumValue(SrcState.Inactive, DstState.Disabled)]
    public partial DstState Map(SrcState s);
}
";
        var (comp, _, _) = CompileRaw(source);
        var mapperSym = comp.GetTypeByMetadataName("EnumAttrGateNs.EnumAttrMapper")!;
        var methodSym = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();

        var dict = new Dictionary<string, string>();

        // 0-arg [Mapper] attribute and 1-arg [MapIgnore] attribute -> ConstructorArguments.Length < 2
        EnumAttributeHelper.ParseMapEnumValue(mapperSym.GetAttributes().Single(), dict);
        EnumAttributeHelper.ParseMapEnumValue(methodSym.GetAttributes()[0], dict);
        dict.Should().BeEmpty();

        // One-sided invalid numeric values -> neither side added
        EnumAttributeHelper.ParseMapEnumValue(methodSym.GetAttributes()[1], dict);
        EnumAttributeHelper.ParseMapEnumValue(methodSym.GetAttributes()[2], dict);
        dict.Should().BeEmpty();

        // Valid pair -> added cleanly
        EnumAttributeHelper.ParseMapEnumValue(methodSym.GetAttributes()[3], dict);
        dict.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, string>("Inactive", "Disabled"));
    }

    // =========================================================================
    // 7. FactoryOverloadResolver.cs
    // =========================================================================

    [Fact]
    public void TrySelectFactoryOverload_WhenLargerOverloadHasErrorChosenHasWarningAndExtraPropsOrAllFail_BehavesCorrectly()
    {
        const string viableOverloadSource = @"
using EricksonLopez.Mapper;

namespace FactoryGateNs;

public class Src
{
    public string? NullableLabel { get; set; }
    public long NarrowAmount { get; set; }
}

public class Dst
{
    public string Label { get; private set; } = ""default-label"";
    public int NarrowAmount { get; set; }

    // 2-param overload tried first: fails with ELM004 Error (string? -> string) even though allViable == true
    public static Dst Create(string nullableLabel, int narrowAmount)
        => new Dst { Label = nullableLabel, NarrowAmount = narrowAmount };

    // 1-param overload tried second: viable with ELM015 Warning (long -> int), and NarrowAmount is filtered out of targetProperties
    public static Dst Create(int narrowAmount)
        => new Dst { NarrowAmount = narrowAmount };
}

[Mapper]
public partial class ViableFactoryMapper
{
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(viableOverloadSource, asm =>
        {
            var mapperType = asm.GetType("FactoryGateNs.ViableFactoryMapper")!;
            var srcType = asm.GetType("FactoryGateNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("NarrowAmount")!.SetValue(src, 321L);

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("NarrowAmount")!.GetValue(dst).Should().Be(321);
            dst.GetType().GetProperty("Label")!.GetValue(dst).Should().Be("default-label");
        });
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags.Should().ContainSingle(d => d.Id == "ELM015" && d.Severity == DiagnosticSeverity.Warning);

        // Also verify direct model filtering of factory parameter names vs remaining target properties
        const string extraPropFactorySource = @"
using EricksonLopez.Mapper;

namespace FactoryExtraModelNs;

public class Src { public string? NullableLabel { get; set; } public int Id { get; set; } public string ExtraNote { get; set; } = """"; }
public class Dst
{
    public int Id { get; set; }
    public string ExtraNote { get; set; } = """";
    public static Dst Create(string nullableLabel, int id) => new Dst { Id = id };
    public static Dst Create(int id) => new Dst { Id = id };
}

[Mapper]
public partial class ExtraPropFactoryMapper
{
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}
";
        var (extraComp, _, _) = CompileRaw(extraPropFactorySource);
        var extraMapperSym = extraComp.GetTypeByMetadataName("FactoryExtraModelNs.ExtraPropFactoryMapper")!;
        var extraMapping = MapperGenerator.ProcessMapperSymbol(extraMapperSym, extraComp, CancellationToken.None);
        extraMapping.Should().NotBeNull();
        extraMapping!.Methods.Should().ContainSingle().Which.Members.Select(m => m.TargetName).Should().Equal("ExtraNote");

        // Non-strict mapper where multiple factory overloads ALL fail viability with zero candidate errors (allViable == false, hasErrors == false)
        const string allFailFactorySource = @"
using EricksonLopez.Mapper;

namespace FactoryAllFailGateNs;

public class Src { public int Id { get; set; } }

public class Dst
{
    public int Id { get; set; }
    public static Dst Create(string missingA, double missingB) => new Dst();
    public static Dst Create(string missingA) => new Dst();
}

[Mapper(StrictMapping = false)]
public partial class AllFailFactoryMapper
{
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}
";
        var (failDiags, _, failComp) = GeneratorTestHelper.RunGenerator(allFailFactorySource, verifyEmittedCodeCompiles: false);
        failDiags.Should().ContainSingle(d => d.Id == "ELM017");

        var fMapperSym = failComp.GetTypeByMetadataName("FactoryAllFailGateNs.AllFailFactoryMapper")!;
        var fMethodSym = fMapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var dstSym = (INamedTypeSymbol)fMethodSym.ReturnType;
        var factories = dstSym.GetMembers("Create").OfType<IMethodSymbol>().ToList();
        var factoryAttr = fMethodSym.GetAttributes().Single();
        var targetProps = MemberResolutionEngine.GetAllProperties(dstSym);
        var localDiags = new List<DiagnosticInfo>();
        var ctx = new MethodMappingContext(
            fMapperSym, fMethodSym, failComp, new List<IMethodSymbol> { fMethodSym },
            fMethodSym.Parameters[0].Type, dstSym, fMethodSym.Parameters[0].Type, dstSym,
            "s", MemberResolutionEngine.GetAllProperties(fMethodSym.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: false, enumStrategy: 0, enumIgnoreCase: false, localDiags);

        bool selectedOk = FactoryOverloadResolver.TrySelectFactoryOverload(
            ctx, factories, factoryAttr, "Create", ref targetProps, out _, out var selectedFactory);
        selectedOk.Should().BeFalse();
        selectedFactory.Should().BeNull();
        localDiags.Should().ContainSingle(d => d.Id == "ELM017");
    }

    // =========================================================================
    // 8. MapperExtractor.cs
    // =========================================================================

    [Fact]
    public void ExtractAndProcessMapperSymbol_WhenSplitPartialDupAttrOpenGenericUnnamedParamOrEqualityContract_EnforcesContracts()
    {
        // 1. Split partial declarations in the SAME SyntaxTree where both carry [Mapper] and first also has [Obsolete]
        const string splitSameTreeSource = @"
using System;
using EricksonLopez.Mapper;

namespace SplitPartialGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Obsolete]
[Mapper]
public partial class SplitSameFileMapper
{
    public partial Dst MapA(Src s);
}

[Mapper]
public partial class SplitSameFileMapper
{
    public partial Dst MapB(Src s);
}
";
        var (splitComp, _, _) = CompileRaw(splitSameTreeSource);
        GeneratorDriver splitDriver = CSharpGeneratorDriver.Create(new MapperGenerator());
        splitDriver = splitDriver.RunGenerators(splitComp);
        var splitResult = splitDriver.GetRunResult();
        splitResult.GeneratedTrees.Should().ContainSingle();
        splitResult.Diagnostics.Should().BeEmpty();

        // 2. Duplicate [Mapper, Mapper] on a single declaration -> context.Attributes has 2 entries with distinct spans (Any vs All)
        const string dupAttrSource = @"
using EricksonLopez.Mapper;

namespace DupAttrGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper, Mapper]
public partial class DupAttrMapper
{
    public partial Dst Map(Src s);
}
";
        var (dupComp, _, _) = CompileRaw(dupAttrSource);
        GeneratorDriver dupDriver = CSharpGeneratorDriver.Create(new MapperGenerator());
        dupDriver = dupDriver.RunGenerators(dupComp);
        dupDriver.GetRunResult().GeneratedTrees.Should().ContainSingle();

        // 3. Open generic mapper exact diagnostic message
        const string openGenericSource = @"
using EricksonLopez.Mapper;

namespace OpenGenericGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class OpenGenMapper<T>
{
    public partial Dst Map(Src s);
}
";
        var (openDiags, _, _) = GeneratorTestHelper.RunGenerator(openGenericSource, verifyEmittedCodeCompiles: false);
        openDiags.Should().ContainSingle(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Open generic mapper type 'OpenGenericGateNs.OpenGenMapper<T>' is not supported.");

        // 4. Unnamed parameter in broken syntax tree -> defaults ParameterName to "source"
        const string unnamedParamSource = @"
using EricksonLopez.Mapper;

namespace UnnamedParamGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class UnnamedParamMapper
{
    public partial Dst Map(Src);
}
";
        var (unnamedComp, _, _) = CompileRaw(unnamedParamSource);
        var unnamedSym = unnamedComp.GetTypeByMetadataName("UnnamedParamGateNs.UnnamedParamMapper")!;
        var unnamedRes = MapperGenerator.ProcessMapperSymbolResult(unnamedSym, unnamedComp, CancellationToken.None);
        unnamedRes.Should().NotBeNull();
        unnamedRes!.Mapping.Should().NotBeNull();
        unnamedRes.Mapping!.Methods.Should().ContainSingle().Which.ParameterName.Should().Be("source");

        // 5. Target class declaring a writable property named EqualityContract (filtered out by MapperExtractor L174)
        const string eqContractClassSource = @"
using EricksonLopez.Mapper;

namespace EqContractClassGateNs;

public class Src { public int Id { get; set; } }
public class DstWithWritableEqualityContract
{
    public int Id { get; set; }
    public string EqualityContract { get; set; } = ""keep"";
}

[Mapper]
public partial class EqContractClassMapper
{
    public partial DstWithWritableEqualityContract Map(Src s);
}
";
        var (eqDiags, _) = GeneratorTestHelper.EmitAndExecute(eqContractClassSource, asm =>
        {
            var mapperType = asm.GetType("EqContractClassGateNs.EqContractClassMapper")!;
            var srcType = asm.GetType("EqContractClassGateNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 19);

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(19);
            dst.GetType().GetProperty("EqualityContract")!.GetValue(dst).Should().Be("keep");
        });
        eqDiags.Should().BeEmpty();
    }

    // =========================================================================
    // 9. MemberMappingResolver.cs
    // =========================================================================

    [Fact]
    public void ResolveMembers_WhenReadOnlyPrivateSetterDuplicateIgnoredSourceDottedAndRequiredMembers_EnforcesInvariants()
    {
        // 1. Direct call with read-only property, inaccessible setter property, and duplicate target property
        const string directPropsSource = @"
using EricksonLopez.Mapper;

namespace MemberDirectGateNs;

public class Src { public int Id { get; set; } }
public class Dst
{
    public int Id { get; set; }
    public int ReadOnlyUnmapped { get; }
    public int PrivateSetUnmapped { get; private set; }
}

[Mapper]
public partial class DirectMemberMapper
{
    public partial Dst Map(Src s);
}
";
        var (directComp, _, _) = CompileRaw(directPropsSource);
        var directMapperSym = directComp.GetTypeByMetadataName("MemberDirectGateNs.DirectMemberMapper")!;
        var directMethodSym = directMapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var allDstProps = MemberResolutionEngine.GetAllProperties(directMethodSym.ReturnType);
        var idProp = allDstProps.Single(p => p.Name == "Id");
        var roProp = allDstProps.Single(p => p.Name == "ReadOnlyUnmapped");
        var privProp = allDstProps.Single(p => p.Name == "PrivateSetUnmapped");
        var customTargetList = new List<IPropertySymbol> { roProp, privProp, idProp, idProp };
        var directDiags = new List<DiagnosticInfo>();
        var directCtx = new MethodMappingContext(
            directMapperSym, directMethodSym, directComp, new List<IMethodSymbol> { directMethodSym },
            directMethodSym.Parameters[0].Type, directMethodSym.ReturnType,
            directMethodSym.Parameters[0].Type, directMethodSym.ReturnType,
            "s", MemberResolutionEngine.GetAllProperties(directMethodSym.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: true, enumStrategy: 0, enumIgnoreCase: false, directDiags);

        var resolvedMembers = MemberMappingResolver.ResolveMembers(directCtx, allDstProps, customTargetList, false, false);
        resolvedMembers.Should().ContainSingle().Which.TargetName.Should().Be("Id");
        directDiags.Should().ContainSingle().Which.Id.Should().Be("ELM005");

        // 2. [MapIgnoreSource("Secret")] when both Src and Dst have Secret: strict -> ELM001; non-strict -> 0 diags & Secret stays unmapped
        const string strictIgnoredSrcSource = @"
using EricksonLopez.Mapper;

namespace StrictIgnSrcNs;

public class Src { public int Id { get; set; } public int Secret { get; set; } }
public class Dst { public int Id { get; set; } public int Secret { get; set; } }

[Mapper]
public partial class StrictIgnMapper
{
    [MapIgnoreSource(""Secret"")]
    public partial Dst Map(Src s);
}
";
        var (strictIgnDiags, _, _) = GeneratorTestHelper.RunGenerator(strictIgnoredSrcSource, verifyEmittedCodeCompiles: false);
        strictIgnDiags.Should().ContainSingle(d => d.Id == "ELM001");

        const string nonStrictIgnoredSrcSource = @"
using EricksonLopez.Mapper;

namespace NonStrictIgnSrcNs;

public class Src { public int Id { get; set; } public int Secret { get; set; } }
public class Dst { public int Id { get; set; } public int Secret { get; set; } }

[Mapper(StrictMapping = false)]
public partial class NonStrictIgnMapper
{
    [MapIgnoreSource(""Secret"")]
    public partial Dst Map(Src s);
}
";
        var (nonStrictIgnDiags, _) = GeneratorTestHelper.EmitAndExecute(nonStrictIgnoredSrcSource, asm =>
        {
            var mapperType = asm.GetType("NonStrictIgnSrcNs.NonStrictIgnMapper")!;
            var srcType = asm.GetType("NonStrictIgnSrcNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 11);
            srcType.GetProperty("Secret")!.SetValue(src, 999);

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(11);
            dst.GetType().GetProperty("Secret")!.GetValue(dst).Should().Be(0);
        });
        nonStrictIgnDiags.Should().BeEmpty();

        // 3. Leading-dot [MapProperty(".Id", "Id")] in strict mode -> emits BOTH ELM027 and ELM001
        const string leadingDotSource = @"
using EricksonLopez.Mapper;

namespace LeadingDotPropNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class LeadingDotMapper
{
    [MapProperty("".Id"", ""Id"")]
    public partial Dst Map(Src s);
}
";
        var (dotDiags, _, _) = GeneratorTestHelper.RunGenerator(leadingDotSource, verifyEmittedCodeCompiles: false);
        dotDiags.Should().Contain(d => d.Id == "ELM027");
        dotDiags.Should().Contain(d => d.Id == "ELM001");

        // 4. Dotted path nullability (IsPathNullable == true vs IsPathNullable == false on non-nullable value/enum leaf)
        const string dottedNullMismatchSource = @"
using EricksonLopez.Mapper;

namespace DottedNullMismatchNs;

public class Child { public int Count { get; set; } }
public class Src { public Child? MaybeChild { get; set; } }
public class Dst { public int Count { get; set; } }

[Mapper]
public partial class DottedMismatchMapper
{
    [MapProperty(""MaybeChild.Count"", ""Count"")]
    public partial Dst Map(Src s);
}
";
        var (mismatchDiags, _, _) = GeneratorTestHelper.RunGenerator(dottedNullMismatchSource, verifyEmittedCodeCompiles: false);
        mismatchDiags.Should().ContainSingle(d =>
            d.Id == "ELM004" &&
            d.GetMessage() == "Possible null reference assignment for member 'Count' from 'int?' to 'int'");

        const string dottedRuntimePathsSource = @"
using EricksonLopez.Mapper;

namespace DottedRuntimePathsNs;

public enum SrcColor { Red = 0, Blue = 1 }
public enum DstColor { Red = 0, Blue = 1 }

public class Child { public SrcColor Color { get; set; } }
public class Src
{
    public Child? MaybeChild { get; set; }
    public Child SolidChild { get; set; } = new() { Color = SrcColor.Blue };
}

public class Dst
{
    public DstColor? NullableColor { get; set; }
    public DstColor SolidColor { get; set; }
}

[Mapper]
public partial class DottedPathsMapper
{
    [MapProperty(""MaybeChild.Color"", ""NullableColor"")]
    [MapProperty(""SolidChild.Color"", ""SolidColor"")]
    public partial Dst Map(Src s);
}
";
        var (pathDiags, _) = GeneratorTestHelper.EmitAndExecute(dottedRuntimePathsSource, asm =>
        {
            var mapperType = asm.GetType("DottedRuntimePathsNs.DottedPathsMapper")!;
            var srcType = asm.GetType("DottedRuntimePathsNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("NullableColor")!.GetValue(dst).Should().BeNull();
            ((int)dst.GetType().GetProperty("SolidColor")!.GetValue(dst)!).Should().Be(1);
        });
        pathDiags.Should().BeEmpty();

        // 5. Required unmapped property (non-strict so ELM028 is sole error) and required field exact messages
        const string requiredMembersSource = @"
using EricksonLopez.Mapper;

namespace RequiredGateNs;

public class Src { public int Id { get; set; } }

public class ReqPropDst
{
    public int Id { get; set; }
    public required string MissingReqProp { get; set; }
}

public class ReqFieldDst
{
    public int Id { get; set; }
    public required int MissingReqField;
}

[Mapper(StrictMapping = false)]
public partial class ReqPropMapper
{
    public partial ReqPropDst Map(Src s);
}

[Mapper(StrictMapping = false)]
public partial class ReqFieldMapper
{
    public partial ReqFieldDst Map(Src s);
}
";
        var (reqDiags, _, _) = GeneratorTestHelper.RunGenerator(requiredMembersSource, verifyEmittedCodeCompiles: false);
        reqDiags.Should().HaveCount(2);
        reqDiags.Should().Contain(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Required destination member 'MissingReqProp' on 'RequiredGateNs.ReqPropDst' is unmapped and cannot be omitted.");
        reqDiags.Should().Contain(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Required destination field 'MissingReqField' on 'RequiredGateNs.ReqFieldDst' cannot be mapped.");
    }

    // =========================================================================
    // 10. MethodAttributeParser.cs
    // =========================================================================

    [Fact]
    public void MethodAttributeParser_WhenEnumIgnoreCaseInvalidExpressionsNullArgsDuplicatesContradictionsAndZeroArgs_EmitsExactContracts()
    {
        // 1. Method-level [EnumMappingStrategy(ByName, IgnoreCase = true)] + single valid [MapValue] (0 warnings!)
        const string validMethodAttrsSource = @"
using EricksonLopez.Mapper;

namespace MethodAttrValidGateNs;

public enum SrcMode { fast_mode = 1 }
public enum DstMode { FAST_MODE = 99 }

public class Src { public SrcMode Mode { get; set; } }
public class Dst
{
    public DstMode Mode { get; set; }
    public string Stamp { get; set; } = """";
}

[Mapper]
public partial class ValidMethodAttrMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapValue(""Stamp"", ""\""fixed-stamp\"""")]
    public partial Dst Map(Src s);
}
";
        var (validDiags, _) = GeneratorTestHelper.EmitAndExecute(validMethodAttrsSource, asm =>
        {
            var mapperType = asm.GetType("MethodAttrValidGateNs.ValidMethodAttrMapper")!;
            var srcType = asm.GetType("MethodAttrValidGateNs.Src")!;
            var srcModeType = asm.GetType("MethodAttrValidGateNs.SrcMode")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Mode")!.SetValue(src, Enum.ToObject(srcModeType, 1));

            var dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            ((int)dst.GetType().GetProperty("Mode")!.GetValue(dst)!).Should().Be(99);
            dst.GetType().GetProperty("Stamp")!.GetValue(dst).Should().Be("fixed-stamp");
        });
        validDiags.Should().BeEmpty();

        // 2. Contradictory [MapIgnore] + [MapProperty], duplicate [MapNullFallback], duplicate [MapValue]
        const string warningsSource = @"
using EricksonLopez.Mapper;

namespace MethodAttrWarnGateNs;

public class Src
{
    public string? NullableText { get; set; }
    public string AltName { get; set; } = """";
}

public class Dst
{
    public string NullableText { get; set; } = """";
    public string Name { get; set; } = """";
    public string Constant { get; set; } = """";
}

[Mapper]
public partial class WarnMethodAttrMapper
{
    [MapIgnore(""Name"")]
    [MapProperty(""AltName"", ""Name"")]
    [MapNullFallback(""NullableText"", ""\""first\"""")]
    [MapNullFallback(""NullableText"", ""\""second\"""")]
    [MapValue(""Constant"", ""\""v1\"""")]
    [MapValue(""Constant"", ""\""v2\"""")]
    public partial Dst Map(Src s);
}
";
        var (warnDiags, _, _) = GeneratorTestHelper.RunGenerator(warningsSource, verifyEmittedCodeCompiles: true);
        warnDiags.Should().Contain(d =>
            d.Id == "ELM029" &&
            d.GetMessage() == "Contradictory [MapIgnore(\"Name\")] and [MapProperty(..., \"Name\")] attributes target the same destination member 'Name'.");
        warnDiags.Should().Contain(d =>
            d.Id == "ELM029" &&
            d.GetMessage() == "Duplicate [MapNullFallback] targeting destination member 'NullableText'.");
        warnDiags.Should().Contain(d =>
            d.Id == "ELM029" &&
            d.GetMessage() == "Duplicate [MapValue] targeting destination member 'Constant'.");

        // 3. Invalid & null arguments in [MapFactory], [MapNullFallback], [MapValue], [UseConverter]
        //    Each mapper has an unmapped destination property so HasInvalidAttribute == true MUST short-circuit before ELM001/ELM017/ELM004!
        const string invalidAttrsSource = @"
using EricksonLopez.Mapper;

namespace MethodAttrInvalidGateNs;

public class Src { public string? Name { get; set; } }
public class Dst
{
    public string Name { get; set; } = """";
    public int UnmappedTrap { get; set; }
}

[Mapper]
public partial class BadFactoryStrMapper
{
    [MapFactory(""bad factory!"")]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class NullFactoryStrMapper
{
    [MapFactory((string)null!)]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class BadFallbackMapper
{
    [MapNullFallback(""Name"", ""x = 1"")]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class NullFallbackMapper
{
    [MapNullFallback(""Name"", (string)null!)]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class BadMapValueMapper
{
    [MapValue(""Name"", ""x = 1"")]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class NullMapValueMapper
{
    [MapValue(""Name"", (string)null!)]
    public partial Dst Map(Src s);
}

[Mapper]
public partial class MissingConvFieldMapper
{
    [UseConverter(""_noSuchConverterField"")]
    public partial Dst Map(Src s);
}
";
        var (invDiags, _, invComp) = GeneratorTestHelper.RunGenerator(invalidAttrsSource, verifyEmittedCodeCompiles: false);
        invDiags.Should().HaveCount(7);
        invDiags.Should().OnlyContain(d => d.Id == "ELM026");
        invDiags.Select(d => d.GetMessage()).Should().BeEquivalentTo(new[]
        {
            "Invalid expression or identifier in [MapFactory]: 'bad factory!'",
            "Invalid expression or identifier in [MapFactory]: ''",
            "Invalid expression or identifier in [MapNullFallback]: 'x = 1'",
            "Invalid expression or identifier in [MapNullFallback]: ''",
            "Invalid expression or identifier in [MapValue]: 'x = 1'",
            "Invalid expression or identifier in [MapValue]: ''",
            "Invalid expression or identifier in [UseConverter]: '_noSuchConverterField'"
        });

        // Verify dictionary stays clean when ParseNullFallback / ParseMapValue returns early on invalid expression
        foreach (string mName in new[] { "BadFactoryStrMapper", "BadFallbackMapper", "BadMapValueMapper", "MissingConvFieldMapper" })
        {
            var mSym = invComp.GetTypeByMetadataName($"MethodAttrInvalidGateNs.{mName}")!;
            var fnSym = mSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
            var parsed = MethodAttributeParser.Parse(
                mSym, fnSym, fnSym.Parameters[0].Type, fnSym.ReturnType,
                new List<IMethodSymbol> { fnSym }, invComp, 0, false, new List<DiagnosticInfo>());
            parsed.HasInvalidAttribute.Should().BeTrue();
            parsed.NullFallbacks.Should().BeEmpty();
            parsed.MapValues.Should().BeEmpty();
        }

        // 4. Malformed 0-argument attributes ([MapNullFallback], [MapValue], [UseConverter]) in raw compilation
        const string zeroArgMalformedSource = @"
using EricksonLopez.Mapper;

namespace ZeroArgMalformedNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class MalformedAttrMapper
{
    [MapNullFallback]
    [MapValue]
    [UseConverter]
    public partial Dst Map(Src s);
}
";
        var (zeroComp, _, _) = CompileRaw(zeroArgMalformedSource);
        var zeroMapper = zeroComp.GetTypeByMetadataName("ZeroArgMalformedNs.MalformedAttrMapper")!;
        var zeroMethod = zeroMapper.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var zeroDiags = new List<DiagnosticInfo>();
        var zeroParsed = MethodAttributeParser.Parse(
            zeroMapper, zeroMethod, zeroMethod.Parameters[0].Type, zeroMethod.ReturnType,
            new List<IMethodSymbol> { zeroMethod }, zeroComp, 0, false, zeroDiags);
        zeroParsed.NullFallbacks.Should().BeEmpty();
        zeroParsed.MapValues.Should().BeEmpty();
        zeroParsed.CustomConverter.Should().BeNull();
    }

    // 11. MethodSignatureCollector.cs

    [Fact]
    public void MethodSignatureCollector_WhenUnattributedInterfacePropsAbstractClassPartialHelpersInvalidArityAndDirectNullable_EnforcesContracts()
    {
        const string cleanShapesSource = @"
using EricksonLopez.Mapper;

namespace SigCollectorCleanNs;

public class UnattributedPlainClass { }
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public abstract partial class AbstractMapperWithHook
{
    public abstract Dst CustomAbstractHook(Src s);
    public partial Dst Map(Src s);
}

[Mapper]
public partial class MapperWithUserPartialHelpers
{
    public partial int PartialTag { get; set; }
    public partial int PartialTag { get => 1; set { } }

    public partial Dst Map(Src s);

    public partial T GenericEcho<T>(T value);
    public partial T GenericEcho<T>(T value) => value;

    public partial void VoidLog(Src s);
    public partial void VoidLog(Src s) { }

    public partial Dst MergeTwo(Src a, Src b);
    public partial Dst MergeTwo(Src a, Src b) => new Dst { Id = a.Id + b.Id };

    public partial long DirectIntToLong(int value);
}
";
        var (cleanDiags, _, _) = GeneratorTestHelper.RunGenerator(cleanShapesSource, verifyEmittedCodeCompiles: true);
        cleanDiags.Should().BeEmpty();
        var (cleanComp, _, _) = CompileRaw(cleanShapesSource);

        // Interface mapper with abstract property accessors -> CollectCandidateMethods must ignore get_/set_ accessors
        const string ifaceWithPropSource = @"
using EricksonLopez.Mapper;
namespace SigCollectorIfacePropNs;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
[Mapper]
public partial interface IMapperWithProperty
{
    int MetadataTag { get; set; }
    Dst Map(Src s);
}
";
        var (ifaceComp, _, _) = CompileRaw(ifaceWithPropSource);
        var ifaceMapperSym = ifaceComp.GetTypeByMetadataName("SigCollectorIfacePropNs.IMapperWithProperty")!;
        var ifaceDiags = new List<DiagnosticInfo>();
        var ifaceCandidates = MethodSignatureCollector.CollectCandidateMethods(ifaceMapperSym, isInterface: true, ifaceDiags, CancellationToken.None);
        ifaceDiags.Should().BeEmpty();
        ifaceCandidates.Select(m => m.Name).Should().Equal("Map");

        // 1. ExtractClassSettings on unattributed class symbol (FirstOrDefault vs First)
        var plainSym = cleanComp.GetTypeByMetadataName("SigCollectorCleanNs.UnattributedPlainClass")!;
        MethodSignatureCollector.ExtractClassSettings(plainSym, new AssemblyDefaults(true, 1, true), out bool isStrict, out int enumStrat, out bool enumIc);
        isStrict.Should().BeTrue();
        enumStrat.Should().Be(1);
        enumIc.Should().BeTrue();

        // 2. CollectCandidateMethods with pre-cancelled token
        var helperMapperSym = cleanComp.GetTypeByMetadataName("SigCollectorCleanNs.MapperWithUserPartialHelpers")!;
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Action cancelAct = () => MethodSignatureCollector.CollectCandidateMethods(helperMapperSym, false, new List<DiagnosticInfo>(), cts.Token);
        cancelAct.Should().Throw<OperationCanceledException>();

        // 3. CollectCandidateMethods excludes generic/void/2-param user-implemented partial helpers
        var collected = MethodSignatureCollector.CollectCandidateMethods(helperMapperSym, false, new List<DiagnosticInfo>(), CancellationToken.None);
        collected.Select(m => m.Name).Should().BeEquivalentTo(new[] { "Map", "DirectIntToLong" });

        // 4. Direct conversion MemberMapping has empty SourceName & TargetName
        var helperTypeMapping = MapperGenerator.ProcessMapperSymbol(helperMapperSym, cleanComp, CancellationToken.None);
        helperTypeMapping.Should().NotBeNull();
        var directMethodModel = helperTypeMapping!.Methods.Single(m => m.MethodName == "DirectIntToLong");
        directMethodModel.Members.Should().ContainSingle();
        directMethodModel.Members[0].SourceName.Should().BeEmpty();
        directMethodModel.Members[0].TargetName.Should().BeEmpty();

        // 5. Invalid method signatures + direct nullable value type conversion mismatch
        const string invalidSigsSource = @"
using EricksonLopez.Mapper;

namespace SigCollectorInvalidNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class InvalidSigsMapper
{
    public partial Dst TwoParamNonVoid(Src a, Src b);
    public partial void OneParamVoid(Src a);
    public partial void TwoParamVoidUpdate(Src a, Dst b);
    public partial int NullableIntToInt(int? value);
}
";
        var (invDiags, _, _) = GeneratorTestHelper.RunGenerator(invalidSigsSource, verifyEmittedCodeCompiles: false);
        invDiags.Should().Contain(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Mapping method 'TwoParamNonVoid' must have exactly one parameter and a non-void return type.");
        invDiags.Should().Contain(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Mapping method 'OneParamVoid' must have exactly one parameter and a non-void return type.");
        invDiags.Should().Contain(d =>
            d.Id == "ELM028" &&
            d.GetMessage() == "Two-parameter void update mapping method 'TwoParamVoidUpdate' is not supported (ADR-D05).");
        invDiags.Should().Contain(d =>
            d.Id == "ELM004" &&
            d.GetMessage() == "Possible null reference assignment for member 'NullableIntToInt' from 'int?' to 'int'");
    }

    // 12. ParameterMappingResolver.cs

    [Fact]
    public void ResolveParameters_WhenIgnoredUnmappedDottedAndUnsupportedParameters_ComputesViabilityNamedArgsAndStrategies()
    {
        const string runtimeParamSource = @"
using EricksonLopez.Mapper;

namespace ParamRuntimeGateNs;

public enum SrcLevel { Low = 0, High = 1 }
public enum DstLevel { Low = 0, High = 1 }

public class Child { public SrcLevel Level { get; set; } }

public class Src
{
    public int Id { get; set; }
    public int Secret { get; set; }
    public Child? MaybeChild { get; set; }
    public Child SolidChild { get; set; } = new() { Level = SrcLevel.High };
}

public class IgnoredNonDefaultFactoryDst
{
    public int Id { get; private set; }
    public int IgnoredRequired { get; private set; }
    public int UsedOverload { get; private set; }
    public static IgnoredNonDefaultFactoryDst Create(int id, int ignoredRequired) => new() { Id = id, UsedOverload = 2 };
    public static IgnoredNonDefaultFactoryDst Create(int id) => new() { Id = id, UsedOverload = 1 };
}

public class IgnoredDefaultFactoryDst
{
    public int Id { get; private set; }
    public int Opt { get; private set; }
    public static IgnoredDefaultFactoryDst Create(int id, int opt = 42) => new() { Id = id, Opt = opt };
    public static IgnoredDefaultFactoryDst Create() => new() { Id = -1, Opt = -1 };
}

public class IgnoredSourceNonDefaultDst
{
    public int Id { get; private set; }
    public int UsedOverload { get; private set; }
    public static IgnoredSourceNonDefaultDst Create(int id, int secret) => new() { Id = id, UsedOverload = 2 };
    public static IgnoredSourceNonDefaultDst Create(int id) => new() { Id = id, UsedOverload = 1 };
}

public class IgnoredSourceDefaultDst
{
    public int Id { get; private set; }
    public int Secret { get; private set; }
    public static IgnoredSourceDefaultDst Create(int id, int secret = 77) => new() { Id = id, Secret = secret };
    public static IgnoredSourceDefaultDst Create() => new() { Id = -1, Secret = -1 };
}

public class UnmappedOptionalFirstDst
{
    public int Missing { get; private set; }
    public int Id { get; private set; }
    public static UnmappedOptionalFirstDst Create(int missing = 10, int id = 0) => new() { Missing = missing, Id = id };
    public static UnmappedOptionalFirstDst Create() => new() { Missing = -1, Id = -1 };
}

public class UnmappedNonDefaultFactoryDst
{
    public int Id { get; private set; }
    public static UnmappedNonDefaultFactoryDst Create(int id, string missingNonDefault) => new() { Id = -2 };
    public static UnmappedNonDefaultFactoryDst Create(int id) => new() { Id = id };
}

public class DottedParamCtorDst
{
    public DstLevel? NullableLevel { get; }
    public DstLevel SolidLevel { get; }

    public DottedParamCtorDst(DstLevel? nullableLevel, DstLevel solidLevel)
    {
        NullableLevel = nullableLevel;
        SolidLevel = solidLevel;
    }
}

[Mapper(StrictMapping = false)]
public partial class ParamRuntimeMapper
{
    [MapFactory(""Create"")]
    [MapIgnore(""ignoredRequired"")]
    public partial IgnoredNonDefaultFactoryDst MapIgnNonDef(Src s);

    [MapFactory(""Create"")]
    [MapIgnore(""opt"")]
    public partial IgnoredDefaultFactoryDst MapIgnDef(Src s);

    [MapFactory(""Create"")]
    [MapIgnoreSource(""Secret"")]
    public partial IgnoredSourceNonDefaultDst MapIgnSrcNonDef(Src s);

    [MapFactory(""Create"")]
    [MapIgnoreSource(""Secret"")]
    public partial IgnoredSourceDefaultDst MapIgnSrcDef(Src s);

    [MapFactory(""Create"")]
    public partial UnmappedOptionalFirstDst MapNamedAfterSkip(Src s);

    [MapFactory(""Create"")]
    public partial UnmappedNonDefaultFactoryDst MapUnmappedNonDef(Src s);

    [MapProperty(""MaybeChild.Level"", ""nullableLevel"")]
    [MapProperty(""SolidChild.Level"", ""solidLevel"")]
    public partial DottedParamCtorDst MapDottedCtor(Src s);
}
";
        var (rtDiags, _) = GeneratorTestHelper.EmitAndExecute(runtimeParamSource, asm =>
        {
            var mapperType = asm.GetType("ParamRuntimeGateNs.ParamRuntimeMapper")!;
            var srcType = asm.GetType("ParamRuntimeGateNs.Src")!;
            var mapper = Activator.CreateInstance(mapperType)!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 55);
            srcType.GetProperty("Secret")!.SetValue(src, 999);

            var r1 = mapperType.GetMethod("MapIgnNonDef")!.Invoke(mapper, new[] { src })!;
            r1.GetType().GetProperty("Id")!.GetValue(r1).Should().Be(55);
            r1.GetType().GetProperty("UsedOverload")!.GetValue(r1).Should().Be(1);

            var r2 = mapperType.GetMethod("MapIgnDef")!.Invoke(mapper, new[] { src })!;
            r2.GetType().GetProperty("Id")!.GetValue(r2).Should().Be(55);
            r2.GetType().GetProperty("Opt")!.GetValue(r2).Should().Be(42);

            var r3 = mapperType.GetMethod("MapIgnSrcNonDef")!.Invoke(mapper, new[] { src })!;
            r3.GetType().GetProperty("Id")!.GetValue(r3).Should().Be(55);
            r3.GetType().GetProperty("UsedOverload")!.GetValue(r3).Should().Be(1);

            var r4 = mapperType.GetMethod("MapIgnSrcDef")!.Invoke(mapper, new[] { src })!;
            r4.GetType().GetProperty("Id")!.GetValue(r4).Should().Be(55);
            r4.GetType().GetProperty("Secret")!.GetValue(r4).Should().Be(77);

            var r5 = mapperType.GetMethod("MapNamedAfterSkip")!.Invoke(mapper, new[] { src })!;
            r5.GetType().GetProperty("Missing")!.GetValue(r5).Should().Be(10);
            r5.GetType().GetProperty("Id")!.GetValue(r5).Should().Be(55);

            var r6 = mapperType.GetMethod("MapUnmappedNonDef")!.Invoke(mapper, new[] { src })!;
            r6.GetType().GetProperty("Id")!.GetValue(r6).Should().Be(55);

            var r7 = mapperType.GetMethod("MapDottedCtor")!.Invoke(mapper, new[] { src })!;
            r7.GetType().GetProperty("NullableLevel")!.GetValue(r7).Should().BeNull();
            ((int)r7.GetType().GetProperty("SolidLevel")!.GetValue(r7)!).Should().Be(1);
        });
        rtDiags.Should().BeEmpty();

        // Strict diagnostics & direct ParameterMappingResolver viability checks (L42, L57, L78, L89, L93, L108)
        const string strictParamDiagSource = @"
using System;
using EricksonLopez.Mapper;

namespace ParamDiagGateNs;

public class Child { public int Count { get; set; } }
public class Src
{
    public int Id { get; set; }
    public int Secret { get; set; }
    public Guid RawId { get; set; }
    public Child? MaybeChild { get; set; }
}

public class IgnoredSrcStrictCtorDst
{
    public int Id { get; }
    public int Secret { get; }
    public IgnoredSrcStrictCtorDst(int id, int secret) { Id = id; Secret = secret; }
}

public class LeadingDotCtorDst
{
    public int Id { get; }
    public LeadingDotCtorDst(int id) { Id = id; }
}

public class NullableDottedCtorDst
{
    public int Count { get; }
    public NullableDottedCtorDst(int count) { Count = count; }
}

public class UnsupportedCtorDst
{
    public DateTime RawId { get; }
    public UnsupportedCtorDst(DateTime rawId) { RawId = rawId; }
}

public class MissingNonDefaultCtorDst
{
    public int UnknownParam { get; }
    public MissingNonDefaultCtorDst(int unknownParam) { UnknownParam = unknownParam; }
}

[Mapper]
public partial class StrictParamDiagMapper
{
    [MapIgnoreSource(""Secret"")]
    public partial IgnoredSrcStrictCtorDst MapIgnSrc(Src s);

    [MapProperty("".Id"", ""id"")]
    public partial LeadingDotCtorDst MapLeadingDot(Src s);

    [MapProperty(""MaybeChild.Count"", ""count"")]
    public partial NullableDottedCtorDst MapNullDotted(Src s);

    public partial UnsupportedCtorDst MapUnsupported(Src s);

    public partial MissingNonDefaultCtorDst MapMissing(Src s);
}
";
        var (pDiags, _, pComp) = GeneratorTestHelper.RunGenerator(strictParamDiagSource, verifyEmittedCodeCompiles: false);
        pDiags.Should().Contain(d => d.Id == "ELM001" && d.GetMessage() == "Destination member 'secret' has no source mapping");
        pDiags.Should().Contain(d => d.Id == "ELM027");
        pDiags.Should().Contain(d => d.Id == "ELM001" && d.GetMessage() == "Destination member 'id' has no source mapping");
        pDiags.Should().Contain(d => d.Id == "ELM004" && d.GetMessage() == "Possible null reference assignment for member 'count' from 'int?' to 'int'");
        pDiags.Should().Contain(d => d.Id == "ELM003");

        // Direct ResolveParameters assertions for allViable == false on Unsupported, failed dotted path, and failed direct match
        var pMapperSym = pComp.GetTypeByMetadataName("ParamDiagGateNs.StrictParamDiagMapper")!;
        var pAllMethods = pMapperSym.GetMembers().OfType<IMethodSymbol>().Where(m => m.MethodKind == MethodKind.Ordinary).ToList();

        foreach ((string methodName, Dictionary<string, string> customMap) in new[]
        {
            ("MapUnsupported", new Dictionary<string, string>()),
            ("MapLeadingDot", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["id"] = ".Id" }),
            ("MapMissing", new Dictionary<string, string>())
        })
        {
            var mSym = pMapperSym.GetMembers(methodName).OfType<IMethodSymbol>().Single();
            var ctor = ((INamedTypeSymbol)mSym.ReturnType).InstanceConstructors.Single();
            var dList = new List<DiagnosticInfo>();
            var ctx = new MethodMappingContext(
                pMapperSym, mSym, pComp, pAllMethods,
                mSym.Parameters[0].Type, mSym.ReturnType, mSym.Parameters[0].Type, mSym.ReturnType,
                "s", MemberResolutionEngine.GetAllProperties(mSym.Parameters[0].Type),
                customMap, new HashSet<string>(), new HashSet<string>(),
                new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
                isStrict: true, enumStrategy: 0, enumIgnoreCase: false, dList);

            ParameterMappingResolver.ResolveParameters(ctor.Parameters, ctx, dList, out bool viable);
            viable.Should().BeFalse();
        }
    }

    // 13. PolymorphismResolver.cs

    [Fact]
    public void PolymorphismResolver_WhenOneDerivedMethodMissingNestedOnlySubtypeUnmappedOrSiblingDepthsVary_EmitsWarningsAndSortsByDepth()
    {
        // 1. Two [MapDerivedType] entries where 1st has a matching method and 2nd does NOT (Any vs All on MethodName)
        const string oneMissingMethodSource = @"
using EricksonLopez.Mapper;

namespace PolyMissingMethodNs;

public abstract class Shape { public int Id { get; set; } }
public sealed class Circle : Shape { }
public sealed class Square : Shape { }

public abstract class ShapeDto { public int Id { get; set; } }
public sealed class CircleDto : ShapeDto { }
public sealed class SquareDto : ShapeDto { }

[Mapper]
public partial class OneMissingMethodPolyMapper
{
    [MapDerivedType(typeof(Circle), typeof(CircleDto))]
    [MapDerivedType(typeof(Square), typeof(SquareDto))]
    public partial ShapeDto MapShape(Shape s);

    public partial CircleDto MapCircle(Circle c);
}
";
        var (missingMethodDiags, _, _) = GeneratorTestHelper.RunGenerator(oneMissingMethodSource, verifyEmittedCodeCompiles: true);
        missingMethodDiags.Should().ContainSingle(d => d.Id == "ELM011" && d.Severity == DiagnosticSeverity.Warning);

        // 2. ALL top-level concrete subtypes mapped, ONLY a nested concrete subtype left unmapped (kills removing nested recursion L94)
        const string nestedGapOnlySource = @"
using EricksonLopez.Mapper;

namespace PolyNestedGapNs;

public abstract class Animal { public int Id { get; set; } }
public sealed class Dog : Animal { }

public static class ZooContainer
{
    public sealed class NestedPenguin : Animal { }
}

public abstract class AnimalDto { public int Id { get; set; } }
public sealed class DogDto : AnimalDto { }

[Mapper]
public partial class NestedOnlyGapPolyMapper
{
    [MapDerivedType(typeof(Dog), typeof(DogDto))]
    public partial AnimalDto MapAnimal(Animal a);

    public partial DogDto MapDog(Dog d);
}
";
        var (nestedGapDiags, _, _) = GeneratorTestHelper.RunGenerator(nestedGapOnlySource, verifyEmittedCodeCompiles: true);
        nestedGapDiags.Should().ContainSingle(d => d.Id == "ELM011" && d.Severity == DiagnosticSeverity.Warning);

        // 3. Unrelated sibling subtypes with differing base-class depth AND differing interface counts:
        //    AlphaShallow (depth 3, 0 ifaces -> 3) must sort AFTER ZetaDeep (depth 4, 0 ifaces -> 4) AND AFTER ZuluWithIface (depth 3, 1 iface -> 4)
        const string siblingDepthSource = @"
using EricksonLopez.Mapper;

namespace PolySiblingDepthNs;

public interface IExtraCapability { }
public abstract class BaseItem { public int Id { get; set; } }
public abstract class MidItem : BaseItem { }

public sealed class AlphaShallow : BaseItem { }
public sealed class ZetaDeep : MidItem { }
public sealed class ZuluWithIface : BaseItem, IExtraCapability { }

public abstract class BaseItemDto { public int Id { get; set; } }
public sealed class AlphaDto : BaseItemDto { }
public sealed class ZetaDto : BaseItemDto { }
public sealed class ZuluDto : BaseItemDto { }

[Mapper]
public partial class SiblingDepthPolyMapper
{
    [MapDerivedType(typeof(AlphaShallow), typeof(AlphaDto))]
    [MapDerivedType(typeof(ZetaDeep), typeof(ZetaDto))]
    [MapDerivedType(typeof(ZuluWithIface), typeof(ZuluDto))]
    public partial BaseItemDto MapItem(BaseItem item);

    public partial AlphaDto MapAlpha(AlphaShallow a);
    public partial ZetaDto MapZeta(ZetaDeep z);
    public partial ZuluDto MapZulu(ZuluWithIface z);
}
";
        var (depthDiags, depthGenerated, _) = GeneratorTestHelper.RunGenerator(siblingDepthSource, verifyEmittedCodeCompiles: true);
        depthDiags.Should().BeEmpty();

        int zetaIdx = depthGenerated.IndexOf("case global::PolySiblingDepthNs.ZetaDeep", StringComparison.Ordinal);
        int zuluIdx = depthGenerated.IndexOf("case global::PolySiblingDepthNs.ZuluWithIface", StringComparison.Ordinal);
        int alphaIdx = depthGenerated.IndexOf("case global::PolySiblingDepthNs.AlphaShallow", StringComparison.Ordinal);
        zetaIdx.Should().BeGreaterThan(0);
        zuluIdx.Should().BeGreaterThan(0);
        alphaIdx.Should().BeGreaterThan(zetaIdx);
        alphaIdx.Should().BeGreaterThan(zuluIdx);
    }

    [Fact]
    public void SortDerivedTypesTopologically_WhenSubtypeHasShallowerHeuristicDepthOrCycleExists_EnforcesTopologicalAndFallbackOrder()
    {
        var dummy1 = FakeSymbolProxy.CreateNamedType("IDummy1");
        var dummy2 = FakeSymbolProxy.CreateNamedType("IDummy2");
        var dummy3 = FakeSymbolProxy.CreateNamedType("IDummy3");

        // symSuper has heuristic depth 1 + 3 = 4; symSub implements symSuper so IsSubtypeOf(symSub, symSuper) == true,
        // yet symSub has heuristic depth 1 + 1 = 2 < 4! True topological sort MUST place symSub BEFORE symSuper.
        var symSuper = FakeSymbolProxy.CreateNamedType(
            "ISuper",
            TypeKind.Interface,
            allInterfaces: ImmutableArray.Create(dummy1, dummy2, dummy3));
        var symSub = FakeSymbolProxy.CreateNamedType(
            "ISub",
            TypeKind.Interface,
            allInterfaces: ImmutableArray.Create(symSuper));

        var mapSubZ = new DerivedTypeMapping("global::Ns.ISub", "global::Ns.ZTarget", "MapSubZ");
        var mapSubA = new DerivedTypeMapping("global::Ns.ISub", "global::Ns.ATarget", "MapSubA");
        var mapSuper = new DerivedTypeMapping("global::Ns.ISuper", "global::Ns.SuperTarget", "MapSuper");

        var sorted = PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (symSuper, mapSuper),
            (symSub, mapSubZ),
            (symSub, mapSubA)
        });

        sorted.Should().Equal(mapSubA, mapSubZ, mapSuper);

        // Single-entry fast path
        var single = PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (symSub, mapSubA)
        });
        single.Should().ContainSingle().Which.Should().Be(mapSubA);

        // Cyclic fallback path (result.Count < n):
        // rootSym (inDegree == 0) is emitted once (visited[root] = true), while cycleShallow <-> cycleDeep form a 2-cycle
        // and are sorted by CompareEntries (cycleDeep first because depth 4 > depth 2).
        var rootSym = FakeSymbolProxy.CreateNamedType("IRoot");
        var cycleShallow = FakeSymbolProxy.CreateNamedType("ICycleZ");
        var cycleDeep = FakeSymbolProxy.CreateNamedType("ICycleA");
        ((FakeSymbolProxy)(object)cycleShallow).SetAllInterfaces(cycleDeep);
        ((FakeSymbolProxy)(object)cycleDeep).SetAllInterfaces(cycleShallow, dummy1, dummy2);

        var mapRoot = new DerivedTypeMapping("global::Ns.IRoot", "global::Ns.RootDto", "MapRoot");
        var mapCycleShallow = new DerivedTypeMapping("global::Ns.ICycleZ", "global::Ns.ZDto", "MapZ");
        var mapCycleDeep = new DerivedTypeMapping("global::Ns.ICycleA", "global::Ns.ADto", "MapA");

        var cyclicSorted = PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (cycleShallow, mapCycleShallow),
            (rootSym, mapRoot),
            (cycleDeep, mapCycleDeep)
        });

        cyclicSorted.Should().HaveCount(3);
        cyclicSorted.Should().Equal(mapRoot, mapCycleDeep, mapCycleShallow);
    }

    // 14. SymbolTypeHelpers.cs

    [Fact]
    public void SymbolTypeHelpers_WhenMetadataPrivateSpecialCharsGlobalNsAndFileHashesInspected_ReturnsExactModifiersAndHintNames()
    {
        // 1. Private nested mapper class + metadata symbol with empty DeclaringSyntaxReferences
        const string privateNestedSource = @"
using EricksonLopez.Mapper;

namespace PrivateNestedGateNs;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

public partial class OuterHost
{
    [Mapper]
    private partial class PrivateInnerMapper
    {
        public partial Dst Map(Src s);
    }
}
";
        var (privDiags, privGenerated, privComp) = GeneratorTestHelper.RunGenerator(privateNestedSource, verifyEmittedCodeCompiles: true);
        privDiags.Should().BeEmpty();
        privGenerated.Should().Contain("private partial class PrivateInnerMapper");

        var metadataSym = privComp.GetTypeByMetadataName("EricksonLopez.Mapper.MapperAttribute")!;
        metadataSym.DeclaringSyntaxReferences.Should().BeEmpty();
        SymbolTypeHelpers.GetAccessibilityModifier(metadataSym).Should().Be("public");

        var outerSym = privComp.GetTypeByMetadataName("PrivateNestedGateNs.OuterHost")!;
        var privInnerSym = outerSym.GetTypeMembers("PrivateInnerMapper").Single();
        SymbolTypeHelpers.GetAccessibilityModifier(privInnerSym).Should().Be("private");

        // 2. BuildHintName on ErrorTypeSymbol with empty Locations ("file" accessibility), special characters, backtick, and empty name
        var emptyLocErrorSym = privComp.CreateErrorTypeSymbol(null, "NoLocMapper", 0);
        emptyLocErrorSym.Locations.Should().BeEmpty();
        SymbolTypeHelpers.BuildHintName(emptyLocErrorSym, "file").Should().Be("NoLocMapper.g.cs");

        var specialCharSym = privComp.CreateErrorTypeSymbol(null, "Bad$Name-Test`1", 0);
        SymbolTypeHelpers.BuildHintName(specialCharSym, "public").Should().Be("Bad_Name_Test`1.g.cs");

        var emptyNameSym = privComp.CreateErrorTypeSymbol(null, string.Empty, 0);
        SymbolTypeHelpers.BuildHintName(emptyNameSym, "public").Should().Be("_.g.cs");

        // 3. Namespace starting with "global::" via FakeSymbolProxy
        var globalPrefixedNs = FakeSymbolProxy.CreateNamespace("global::My.Custom-Ns");
        var proxyMapper = FakeSymbolProxy.CreateNamedType("My_Mapper", TypeKind.Class, arity: 2, containingNamespace: globalPrefixedNs);
        SymbolTypeHelpers.BuildHintName(proxyMapper, "public").Should().Be("My.Custom_Ns.My_Mapper`2.g.cs");

        // 4. Exact FNV-1a 8-digit lowercase hex hash for file-scoped mapper hint names ("a" -> e40c292c, "ab" -> 4d2505ca, "ba" -> 8c28c8ca)
        var fileTreeAb = CSharpSyntaxTree.ParseText(
            "using EricksonLopez.Mapper; namespace FnvNs { [Mapper] file partial class FMap { } }",
            path: "ab");
        var fileTreeBa = CSharpSyntaxTree.ParseText(
            "using EricksonLopez.Mapper; namespace FnvNs { [Mapper] file partial class FMap { } }",
            path: "ba");

        var compAb = CSharpCompilation.Create("FnvCompAb", new[] { fileTreeAb }, BaseReferences);
        var symAb = (INamedTypeSymbol)compAb.GetSemanticModel(fileTreeAb)
            .GetDeclaredSymbol(fileTreeAb.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single())!;
        SymbolTypeHelpers.BuildHintName(symAb, "file").Should().Be("FnvNs.FMap_4d2505ca.g.cs");

        var compBa = CSharpCompilation.Create("FnvCompBa", new[] { fileTreeBa }, BaseReferences);
        var symBa = (INamedTypeSymbol)compBa.GetSemanticModel(fileTreeBa)
            .GetDeclaredSymbol(fileTreeBa.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().Single())!;
        string hintBa = SymbolTypeHelpers.BuildHintName(symBa, "file");
        hintBa.Should().MatchRegex(@"^FnvNs\.FMap_[0-9a-f]{8}\.g\.cs$");
        hintBa.Should().NotBe("FnvNs.FMap_4d2505ca.g.cs");
        hintBa.Should().NotBe("FnvNs.FMap_00000000.g.cs");
    }
}
