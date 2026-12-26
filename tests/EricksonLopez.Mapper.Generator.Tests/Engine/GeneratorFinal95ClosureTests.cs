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
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

[Trait("Category", "FastAst")]
public sealed class GeneratorFinal95ClosureTests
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

    public class ClosureSymbolProxy : DispatchProxy
    {
        private object? _self;
        private Func<MethodInfo, object?[]?, Tuple<bool, object?>>? _customHandler;
        private ISymbol? _delegateTarget;

        public string Name { get; set; } = string.Empty;
        public TypeKind TypeKind { get; set; } = TypeKind.Class;
        public SpecialType SpecialType { get; set; } = SpecialType.None;
        public Accessibility DeclaredAccessibility { get; set; } = Accessibility.Public;
        public bool IsGenericType { get; set; }
        public bool IsValueType { get; set; }
        public bool IsReadOnly { get; set; }
        public bool IsStatic { get; set; }
        public bool IsAbstract { get; set; }
        public bool IsIndexer { get; set; }
        public bool IsImplicitlyDeclared { get; set; }
        public bool IsPartialDefinition { get; set; }
        public bool ReturnsVoid { get; set; }
        public MethodKind MethodKind { get; set; } = MethodKind.Ordinary;
        public NullableAnnotation NullableAnnotation { get; set; } = NullableAnnotation.NotAnnotated;
        public INamedTypeSymbol? BaseType { get; set; }
        public INamedTypeSymbol? ContainingType { get; set; }
        public INamespaceSymbol? ContainingNamespace { get; set; }
        public IAssemblySymbol? ContainingAssembly { get; set; }
        public INamedTypeSymbol? EnumUnderlyingType { get; set; }
        public INamedTypeSymbol? OriginalDefinition { get; set; }
        public ITypeSymbol? PropertyOrReturnType { get; set; }
        public IMethodSymbol? GetMethod { get; set; }
        public IMethodSymbol? SetMethod { get; set; }
        public IMethodSymbol? PartialDefinitionPart { get; set; }
        public IMethodSymbol? PartialImplementationPart { get; set; }
        public ImmutableArray<INamedTypeSymbol> AllInterfaces { get; set; } = ImmutableArray<INamedTypeSymbol>.Empty;
        public ImmutableArray<ITypeSymbol> TypeArguments { get; set; } = ImmutableArray<ITypeSymbol>.Empty;
        public ImmutableArray<ITypeParameterSymbol> TypeParameters { get; set; } = ImmutableArray<ITypeParameterSymbol>.Empty;
        public ImmutableArray<ISymbol> Members { get; set; } = ImmutableArray<ISymbol>.Empty;
        public ImmutableArray<IMethodSymbol> Constructors { get; set; } = ImmutableArray<IMethodSymbol>.Empty;
        public ImmutableArray<IParameterSymbol> Parameters { get; set; } = ImmutableArray<IParameterSymbol>.Empty;
        public ImmutableArray<AttributeData> Attributes { get; set; } = ImmutableArray<AttributeData>.Empty;
        public ImmutableArray<Location> Locations { get; set; } = ImmutableArray<Location>.Empty;
        public ImmutableArray<SyntaxReference> DeclaringSyntaxReferences { get; set; } = ImmutableArray<SyntaxReference>.Empty;
        public ImmutableArray<IPropertySymbol> ExplicitInterfaceImplementations { get; set; } = ImmutableArray<IPropertySymbol>.Empty;
        public string DisplayString { get; set; } = "ProxySymbol";

        public static (T Proxy, ClosureSymbolProxy State) CreateSymbol<T>(
            ISymbol? delegateTarget = null,
            Func<MethodInfo, object?[]?, Tuple<bool, object?>>? customHandler = null)
            where T : class, ISymbol
        {
            T proxy = Create<T, ClosureSymbolProxy>();
            var state = (ClosureSymbolProxy)(object)proxy;
            state._self = proxy;
            state._delegateTarget = delegateTarget;
            state._customHandler = customHandler;
            if (proxy is INamedTypeSymbol namedSelf)
            {
                state.OriginalDefinition = namedSelf;
            }
            return (proxy, state);
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod == null)
            {
                return null;
            }

            if (_customHandler != null)
            {
                var handled = _customHandler(targetMethod, args);
                if (handled.Item1)
                {
                    return handled.Item2;
                }
            }

            if (_delegateTarget != null)
            {
                if (targetMethod.Name == "Equals")
                {
                    object? other = args != null && args.Length > 0 ? args[0] : null;
                    return ReferenceEquals(_self, other) || SymbolEqualityComparer.Default.Equals(_delegateTarget, other as ISymbol);
                }

                if (targetMethod.Name == "GetHashCode")
                {
                    return SymbolEqualityComparer.Default.GetHashCode(_delegateTarget);
                }

                return targetMethod.Invoke(_delegateTarget, args);
            }

            return targetMethod.Name switch
            {
                "get_Name" => Name,
                "get_TypeKind" => TypeKind,
                "get_SpecialType" => SpecialType,
                "get_DeclaredAccessibility" => DeclaredAccessibility,
                "get_IsGenericType" => IsGenericType,
                "get_IsValueType" => IsValueType,
                "get_IsReadOnly" => IsReadOnly,
                "get_IsStatic" => IsStatic,
                "get_IsAbstract" => IsAbstract,
                "get_IsIndexer" => IsIndexer,
                "get_IsImplicitlyDeclared" => IsImplicitlyDeclared,
                "get_IsPartialDefinition" => IsPartialDefinition,
                "get_ReturnsVoid" => ReturnsVoid,
                "get_MethodKind" => MethodKind,
                "get_NullableAnnotation" => NullableAnnotation,
                "get_BaseType" => BaseType,
                "get_ContainingType" => ContainingType,
                "get_ContainingNamespace" => ContainingNamespace,
                "get_ContainingAssembly" => ContainingAssembly,
                "get_EnumUnderlyingType" => EnumUnderlyingType,
                "get_OriginalDefinition" => OriginalDefinition ?? (_self as INamedTypeSymbol),
                "get_Type" => PropertyOrReturnType,
                "get_ReturnType" => PropertyOrReturnType,
                "get_GetMethod" => GetMethod,
                "get_SetMethod" => SetMethod,
                "get_PartialDefinitionPart" => PartialDefinitionPart,
                "get_PartialImplementationPart" => PartialImplementationPart,
                "get_OverriddenProperty" => null,
                "get_AllInterfaces" => AllInterfaces,
                "get_Interfaces" => AllInterfaces,
                "get_TypeArguments" => TypeArguments,
                "get_TypeParameters" => TypeParameters,
                "get_Constructors" => Constructors,
                "get_InstanceConstructors" => Constructors,
                "get_Parameters" => Parameters,
                "GetAttributes" => Attributes,
                "get_Locations" => Locations,
                "get_DeclaringSyntaxReferences" => DeclaringSyntaxReferences,
                "get_ExplicitInterfaceImplementations" => ExplicitInterfaceImplementations,
                "GetMembers" => args != null && args.Length == 1 && args[0] is string memberName
                    ? Members.Where(m => string.Equals(m.Name, memberName, StringComparison.Ordinal)).ToImmutableArray()
                    : Members,
                "GetTypeMembers" => ImmutableArray<INamedTypeSymbol>.Empty,
                "WithNullableAnnotation" => _self,
                "ToDisplayString" => DisplayString,
                "ToString" => DisplayString,
                "Equals" => ReferenceEquals(_self, args != null && args.Length > 0 ? args[0] : null),
                "GetHashCode" => RuntimeHelpers.GetHashCode(_self!),
                _ => targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null
            };
        }
    }

    private static CSharpCompilation CreateCompilation(
        string source,
        string filePath = "FinalClosure.cs",
        NullableContextOptions nullableOptions = NullableContextOptions.Enable)
    {
        var tree = CSharpSyntaxTree.ParseText(source, path: filePath);
        return CSharpCompilation.Create(
            "FinalClosureAssembly",
            new[] { tree },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullableOptions));
    }

    private static ITypeSymbol GetPropertyType(INamedTypeSymbol holder, string propertyName)
        => holder.GetMembers(propertyName).OfType<IPropertySymbol>().Single().Type;

    // 1. CodeEmitter & DependencyInjectionEmitter Hard Survivor Closure

    [Fact]
    public void GenerateSourceCode_WhenContextualKeywordAndCollidingParameterNamesUsed_EscapesKeywordsAndDisambiguatesLocals()
    {
        var directMember = new MemberMapping("Id", "Id", new ConversionStrategy.DirectAssignment());

        var methodTarget = new MethodMapping(
            "MapTarget",
            new TypeReference("Src", false),
            new TypeReference("Dst", false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { directMember }.AsEquatableArray(),
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "target");

        var methodDerived = new MethodMapping(
            "MapDerived",
            new TypeReference("BaseSrc", false),
            new TypeReference("BaseDst", false),
            new ConstructionStrategy.ObjectInitializer(),
            EquatableArray<MemberMapping>.Empty,
            IsStrict: true,
            DerivedTypes: new[] { new DerivedTypeMapping("ChildSrc", "ChildDst", "MapChild") }.AsEquatableArray(),
            ParameterName: "derivedSource");

        var methodSrcVal = new MethodMapping(
            "MapSrcVal",
            new TypeReference("SrcStruct", IsNullable: true, IsValueType: true),
            new TypeReference("Dst", false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { directMember }.AsEquatableArray(),
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "__srcVal");

        var methodContextual = new MethodMapping(
            "MapContextual",
            new TypeReference("Src", false),
            new TypeReference("Dst", false),
            new ConstructionStrategy.ObjectInitializer(),
            new[] { directMember }.AsEquatableArray(),
            IsStrict: true,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "file");

        var mapper = new TypeMapping(
            "ClosureNs",
            "VerbatimCollisionMapper",
            IsStatic: false,
            Methods: new[] { methodTarget, methodDerived, methodSrcVal, methodContextual }.AsEquatableArray());

        string code = CodeEmitter.GenerateSourceCode(mapper);

        code.Should().Contain("public partial Dst MapTarget(Src target)");
        code.Should().Contain("var __target = new Dst()");
        code.Should().Contain("return __target;");

        code.Should().Contain("switch (derivedSource)");
        code.Should().Contain("case ChildSrc __derivedSource: return MapChild(__derivedSource);");

        code.Should().Contain("var ___srcVal = __srcVal.Value;");
        code.Should().Contain("public partial Dst MapContextual(Src @file)");
        code.Should().Contain("Id = @file.Id,");

        var parsed = CSharpSyntaxTree.ParseText(code);
        parsed.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void BuildArrayCreationExpression_WhenElementTypeIsGenericContainingInnerArrayBracket_PreservesGenericBaseTypeIntact()
    {
        MethodInfo buildArray = typeof(CodeEmitter).GetMethod(
            "BuildArrayCreationExpression",
            BindingFlags.NonPublic | BindingFlags.Static)!;

        object? expr1 = buildArray.Invoke(null, new object[] { "global::System.Collections.Generic.List<int[]>", "len" });
        expr1.Should().Be("new global::System.Collections.Generic.List<int[]>[len]");

        object? expr2 = buildArray.Invoke(null, new object[] { "global::System.Collections.Generic.List<int[]>[]", "len" });
        expr2.Should().Be("new global::System.Collections.Generic.List<int[]>[len][]");
    }

    [Fact]
    public void GenerateDISource_WhenCustomMethodAndClassNamesContainHyphensOrPunctuation_StripsInvalidCharsWithoutUnderscorePrefix()
    {
        var options = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "Order.Service",
            MethodName: "Add-Order-Mappers!",
            ClassName: "Custom-Order-Extensions!",
            Lifetime: 1,
            IsPublic: false,
            HasIServiceCollection: true);

        var mapper = new TypeMapping(
            Namespace: "Order.Service",
            ClassName: "OrderMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty);

        string? source = DependencyInjectionEmitter.GenerateDISource(ImmutableArray.Create(mapper), options);
        source.Should().NotBeNull();
        source!.Should().Contain("internal static class CustomOrderExtensions");
        source.Should().NotContain("_CustomOrderExtensions");
        source.Should().Contain("public static IServiceCollection AddOrderMappers(this IServiceCollection services)");
        source.Should().NotContain("_AddOrderMappers");
        source.Should().Contain("services.TryAddScoped<global::Order.Service.OrderMapper>();");

        // Verify 2-parameter overload behavior for hasAttribute == false and true
        DependencyInjectionEmitter.GenerateDISource(ImmutableArray.Create(mapper), hasAttribute: false).Should().BeNull();
        string? defaultDi = DependencyInjectionEmitter.GenerateDISource(ImmutableArray.Create(mapper), hasAttribute: true);
        defaultDi.Should().NotBeNull();
        defaultDi!.Should().Contain("public static class GeneratedMapperServiceCollectionExtensions");
        defaultDi.Should().Contain("AddGeneratedMappers");
    }

    // 2. ConversionStrategyFactory Hard Survivor & Underlying Fallback Closure

    [Fact]
    public void GetConversionStrategy_WhenValueObjectInheritsSystemObjectProxyWithDecoyPropertyOrFactory_SkipsSystemObjectMembers()
    {
        var comp = CreateCompilation("public sealed class Holder { }");
        var stringType = comp.GetSpecialType(SpecialType.System_String);
        var intType = comp.GetSpecialType(SpecialType.System_Int32);

        var (entityIdIface, entityIdState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        entityIdState.Name = "IEntityId";
        entityIdState.TypeKind = TypeKind.Interface;
        entityIdState.IsGenericType = false;

        var (getterSym, getterState) = ClosureSymbolProxy.CreateSymbol<IMethodSymbol>();
        getterState.Name = "get_Value";
        getterState.DeclaredAccessibility = Accessibility.Public;
        getterState.MethodKind = MethodKind.PropertyGet;

        // 1. Proxy VO with 1 valid public Value property and public 1-arg ctor, whose System_Object BaseType has a decoy public property:
        //    If L134 `continue;` is removed, GetSingleValueProperty sees 2 properties and returns null -> Unsupported!
        var (voWithCtor, voCtorState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        voCtorState.Name = "ProxyCodeVo";
        voCtorState.DisplayString = "global::ProxyCodeVo";
        voCtorState.TypeKind = TypeKind.Class;
        voCtorState.AllInterfaces = ImmutableArray.Create(entityIdIface);

        var (valProp1, valProp1State) = ClosureSymbolProxy.CreateSymbol<IPropertySymbol>();
        valProp1State.Name = "Value";
        valProp1State.DeclaredAccessibility = Accessibility.Public;
        valProp1State.GetMethod = getterSym;
        valProp1State.PropertyOrReturnType = stringType;

        var (ctorParam, ctorParamState) = ClosureSymbolProxy.CreateSymbol<IParameterSymbol>();
        ctorParamState.Name = "value";
        ctorParamState.PropertyOrReturnType = stringType;

        var (publicCtor, publicCtorState) = ClosureSymbolProxy.CreateSymbol<IMethodSymbol>();
        publicCtorState.Name = ".ctor";
        publicCtorState.MethodKind = MethodKind.Constructor;
        publicCtorState.DeclaredAccessibility = Accessibility.Public;
        publicCtorState.Parameters = ImmutableArray.Create(ctorParam);

        var (decoyObjProp, decoyObjPropState) = ClosureSymbolProxy.CreateSymbol<IPropertySymbol>();
        decoyObjPropState.Name = "DecoyOnSystemObject";
        decoyObjPropState.DeclaredAccessibility = Accessibility.Public;
        decoyObjPropState.GetMethod = getterSym;
        decoyObjPropState.PropertyOrReturnType = intType;

        var (fakeObjWithProp, fakeObjPropState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        fakeObjPropState.Name = "Object";
        fakeObjPropState.SpecialType = SpecialType.System_Object;
        fakeObjPropState.Members = ImmutableArray.Create<ISymbol>(decoyObjProp);

        voCtorState.BaseType = fakeObjWithProp;
        voCtorState.Members = ImmutableArray.Create<ISymbol>(valProp1);
        voCtorState.Constructors = ImmutableArray.Create(publicCtor);

        var diags1 = new List<DiagnosticInfo>();
        var strategy1 = ConversionStrategyFactory.GetConversionStrategy(
            stringType, voWithCtor, new List<IMethodSymbol>(), diags1, Location.None, "Code", isStrict: true);
        strategy1.Should().BeOfType<ConversionStrategy.ValueObjectMapping>()
            .Which.Kind.Should().Be(0);
        diags1.Should().BeEmpty();

        // 2. Proxy VO with 1 valid Value property, NO constructors, NO Create on self, whose System_Object BaseType has a decoy static Create:
        //    If L182 `continue;` is removed, FindAccessibleCreateFactory picks decoy Create on System_Object instead of emitting ELM002!
        var (voNoFactory, voNoFactoryState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        voNoFactoryState.Name = "LockedVo";
        voNoFactoryState.DisplayString = "LockedVo";
        voNoFactoryState.TypeKind = TypeKind.Class;
        voNoFactoryState.AllInterfaces = ImmutableArray.Create(entityIdIface);
        voNoFactoryState.Members = ImmutableArray.Create<ISymbol>(valProp1);
        voNoFactoryState.Constructors = ImmutableArray<IMethodSymbol>.Empty;

        var (decoyCreateOnObj, decoyCreateState) = ClosureSymbolProxy.CreateSymbol<IMethodSymbol>();
        decoyCreateState.Name = "Create";
        decoyCreateState.MethodKind = MethodKind.Ordinary;
        decoyCreateState.IsStatic = true;
        decoyCreateState.DeclaredAccessibility = Accessibility.Public;
        decoyCreateState.Parameters = ImmutableArray.Create(ctorParam);
        decoyCreateState.PropertyOrReturnType = voNoFactory;

        var (fakeObjWithCreate, fakeObjCreateState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        fakeObjCreateState.Name = "Object";
        fakeObjCreateState.SpecialType = SpecialType.System_Object;
        fakeObjCreateState.Members = ImmutableArray.Create<ISymbol>(decoyCreateOnObj);
        voNoFactoryState.BaseType = fakeObjWithCreate;

        var diags2 = new List<DiagnosticInfo>();
        var strategy2 = ConversionStrategyFactory.GetConversionStrategy(
            stringType, voNoFactory, new List<IMethodSymbol>(), diags2, Location.None, "Locked", isStrict: true);
        strategy2.Should().BeOfType<ConversionStrategy.Unsupported>();
        diags2.Should().ContainSingle(d => d.Id == "ELM002");

        // 3. Generic INamedTypeSymbol proxy with ContainingNamespace == null hits IsImmutableCollection null-namespace coalesce
        var (namelessGeneric, namelessGenericState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        namelessGenericState.Name = "ImmutableList";
        namelessGenericState.IsGenericType = true;
        namelessGenericState.ContainingNamespace = null;
        var strategy3 = ConversionStrategyFactory.GetConversionStrategy(
            namelessGeneric, namelessGeneric, new List<IMethodSymbol>(), new List<DiagnosticInfo>(), Location.None, "Gen", isStrict: true);
        strategy3.Should().BeOfType<ConversionStrategy.DirectAssignment>();
    }

    [Fact]
    public void GetEnumUnderlyingKeywordAndFormatMaskLiteral_WhenUnderlyingSpecialTypeIsNone_FallBackToIntAndUncheckedIntCast()
    {
        MethodInfo getKeyword = typeof(ConversionStrategyFactory).GetMethod(
            "GetEnumUnderlyingKeyword",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo formatMask = typeof(ConversionStrategyFactory).GetMethod(
            "FormatMaskLiteral",
            BindingFlags.NonPublic | BindingFlags.Static)!;

        getKeyword.Invoke(null, new object[] { SpecialType.None }).Should().Be("int");
        formatMask.Invoke(null, new object[] { 0x5UL, SpecialType.None }).Should().Be("unchecked((int)0x5UL)");

        // Also exercise through GetConversionStrategy(string -> proxy [Flags] enum with EnumUnderlyingType.SpecialType == SpecialType.None)
        var comp = CreateCompilation("[System.Flags] public enum RealFlags { A = 1 }");
        var stringType = comp.GetSpecialType(SpecialType.System_String);
        var realFlags = comp.GetTypeByMetadataName("RealFlags")!;

        var (unknownUnderlying, unknownUnderlyingState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        unknownUnderlyingState.SpecialType = SpecialType.None;

        var (proxyFlagsEnum, proxyFlagsState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        proxyFlagsState.Name = "ProxyFlags";
        proxyFlagsState.DisplayString = "global::ProxyFlags";
        proxyFlagsState.TypeKind = TypeKind.Enum;
        proxyFlagsState.IsValueType = true;
        proxyFlagsState.EnumUnderlyingType = unknownUnderlying;
        proxyFlagsState.Attributes = realFlags.GetAttributes();
        proxyFlagsState.Members = realFlags.GetMembers();

        var diags = new List<DiagnosticInfo>();
        var strategy = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            stringType, proxyFlagsEnum, new List<IMethodSymbol>(), diags, Location.None, "FlagsProp", isStrict: false);

        strategy.ExpressionTemplate.Should().Contain("((int)_ev{1} & ~unchecked((int)0x1UL)) == 0");
    }

    // 3. AttributeValidator, ConstructionResolver, MemberMappingResolver,
    //    ParameterMappingResolver Hard Survivor Closure

    [Fact]
    public void IsValidExpression_WhenTrailingPreprocessorDirectivesCausePartialExpressionSpan_ReturnsFalse()
    {
        AttributeValidator.IsValidExpression("1\n#if true\n#endif\n").Should().BeFalse();
        AttributeValidator.IsValidExpression("1\n#region R\n#endregion\n").Should().BeFalse();
        AttributeValidator.IsValidExpression("1\n#pragma warning disable 1\n").Should().BeFalse();
        AttributeValidator.IsValidExpression("42").Should().BeTrue();
    }

    [Fact]
    public void TryValidateConverterField_WhenExplicitInterfacePropertyNameContainsDots_RejectsAtIdentifierCheckWithELM026()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace ClosureExplicitConvNs;

public sealed class Src { public int Id { get; set; } }
public sealed class Dst { public int Id { get; set; } }

public sealed class ValidConv : IConverter<Src, Dst>
{
    public Dst Convert(Src source) => new Dst { Id = source.Id };
}

public interface IHasConverter
{
    ValidConv Conv { get; }
}

[Mapper]
public partial class ExplicitPropMapper : IHasConverter
{
    ValidConv IHasConverter.Conv => new ValidConv();

    [UseConverter(""ClosureExplicitConvNs.IHasConverter.Conv"")]
    public partial Dst Map(Src source);
}
";
        var comp = CreateCompilation(source);
        var mapperSymbol = comp.GetTypeByMetadataName("ClosureExplicitConvNs.ExplicitPropMapper")!;
        var methodSymbol = mapperSymbol.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var attr = methodSymbol.GetAttributes().Single();

        // Confirm Roslyn stores the explicit interface property under the dotted metadata name
        mapperSymbol.GetMembers("ClosureExplicitConvNs.IHasConverter.Conv").Should().ContainSingle();

        var diags = new List<DiagnosticInfo>();
        bool ok = AttributeValidator.TryValidateConverterField(
            mapperSymbol,
            "ClosureExplicitConvNs.IHasConverter.Conv",
            methodSymbol.Parameters[0].Type,
            methodSymbol.ReturnType,
            attr,
            methodSymbol,
            comp,
            diags,
            out string? validated);

        ok.Should().BeFalse();
        validated.Should().BeNull();
        diags.Should().ContainSingle();
        diags[0].Id.Should().Be("ELM026");
        diags[0].Args.ToArray().Should().Equal("UseConverter", "ClosureExplicitConvNs.IHasConverter.Conv");
    }

    [Fact]
    public void ValidateUnknownIgnores_WhenSourcePropertyListContainsLeadingDotName_TreatsLeadingDotAsInvalidDottedPath()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace LeadingDotIgnoreNs;

public sealed class Src { public int Id { get; set; } }
public sealed class Dst { public int Id { get; set; } }

[Mapper]
public partial class LeadingDotIgnoreMapper
{
    [MapIgnoreSource("".Id"")]
    public partial Dst Map(Src source);
}
";
        var comp = CreateCompilation(source);
        var mapperSym = comp.GetTypeByMetadataName("LeadingDotIgnoreNs.LeadingDotIgnoreMapper")!;
        var methodSym = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var ignoreSrcAttr = methodSym.GetAttributes().Single();

        var (leadingDotProp, leadingDotPropState) = ClosureSymbolProxy.CreateSymbol<IPropertySymbol>();
        leadingDotPropState.Name = ".Id";
        leadingDotPropState.PropertyOrReturnType = comp.GetSpecialType(SpecialType.System_Int32);

        var sourceProps = new List<IPropertySymbol> { leadingDotProp };
        var targetProps = MemberResolutionEngine.GetAllProperties(methodSym.ReturnType);
        var diags = new List<DiagnosticInfo>();

        AttributeValidator.ValidateUnknownIgnores(
            methodSym,
            methodSym.Parameters[0].Type,
            sourceProps,
            targetProps,
            selectedCtorOrFactory: null,
            new List<(string, AttributeData)>(),
            new List<(string, AttributeData)> { (".Id", ignoreSrcAttr) },
            diags);

        diags.Should().ContainSingle();
        diags[0].Id.Should().Be("ELM029");
        diags[0].Args[0].Should().Be("[MapIgnoreSource(\".Id\")] references unknown source member '.Id'.");
    }

    [Fact]
    public void TryResolveConstructionAndResolveMembers_WhenPropertyIsReadOnlyWithNonNullAccessibleSetterProxy_TreatsAsUnsettable()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace ReadOnlyNonNullSetNs;

public sealed class Src { public int Id { get; set; } }

public struct DualCtorStruct
{
    public int Id { get; set; }
    public DualCtorStruct() { Id = 0; }
    public DualCtorStruct(int id) { Id = id; }
}

public sealed class ClassTarget
{
    public int Id { get; set; }
}

[Mapper]
public partial class ProxyPropMapper
{
    public partial DualCtorStruct MapStruct(Src s);
    public partial ClassTarget MapClass(Src s);
}
";
        var comp = CreateCompilation(source);
        var mapperSym = comp.GetTypeByMetadataName("ReadOnlyNonNullSetNs.ProxyPropMapper")!;

        // Obtain a real public accessible SetMethod symbol from DualCtorStruct.Id
        var structSym = comp.GetTypeByMetadataName("ReadOnlyNonNullSetNs.DualCtorStruct")!;
        var realIdProp = structSym.GetMembers("Id").OfType<IPropertySymbol>().Single();
        IMethodSymbol realAccessibleSetter = realIdProp.SetMethod!;

        var (readOnlyWithSetterProxy, proxyState) = ClosureSymbolProxy.CreateSymbol<IPropertySymbol>();
        proxyState.Name = "UnsettableReadOnly";
        proxyState.IsReadOnly = true;
        proxyState.SetMethod = realAccessibleSetter;
        proxyState.DeclaredAccessibility = Accessibility.Public;
        proxyState.PropertyOrReturnType = comp.GetSpecialType(SpecialType.System_Int32);

        // 1. ConstructionResolver L72: p.IsReadOnly == true && p.SetMethod != null && accessible -> must select ParameterizedConstructor
        var structMethod = mapperSym.GetMembers("MapStruct").OfType<IMethodSymbol>().Single();
        var allStructProps = new List<IPropertySymbol> { realIdProp, readOnlyWithSetterProxy };
        var writableStructProps = new List<IPropertySymbol> { realIdProp };
        var ctorDiags = new List<DiagnosticInfo>();
        var structCtx = new MethodMappingContext(
            mapperSym, structMethod, comp, new List<IMethodSymbol> { structMethod },
            structMethod.Parameters[0].Type, structSym, structMethod.Parameters[0].Type, structSym,
            "s", MemberResolutionEngine.GetAllProperties(structMethod.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: true, enumStrategy: 0, enumIgnoreCase: false, ctorDiags);

        bool resolved = ConstructionResolver.TryResolveConstruction(
            structCtx, allStructProps, ref writableStructProps, out var constructionStrategy, out _, out _);

        resolved.Should().BeTrue();
        constructionStrategy.Should().BeOfType<ConstructionStrategy.ParameterizedConstructor>();
        ctorDiags.Should().BeEmpty();

        // 2. MemberMappingResolver L24: targetProp.IsReadOnly == true && targetProp.SetMethod != null -> must skip without ELM001
        var classMethod = mapperSym.GetMembers("MapClass").OfType<IMethodSymbol>().Single();
        var classSym = comp.GetTypeByMetadataName("ReadOnlyNonNullSetNs.ClassTarget")!;
        var classIdProp = classSym.GetMembers("Id").OfType<IPropertySymbol>().Single();
        var memberDiags = new List<DiagnosticInfo>();
        var classCtx = new MethodMappingContext(
            mapperSym, classMethod, comp, new List<IMethodSymbol> { classMethod },
            classMethod.Parameters[0].Type, classSym, classMethod.Parameters[0].Type, classSym,
            "s", MemberResolutionEngine.GetAllProperties(classMethod.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: true, enumStrategy: 0, enumIgnoreCase: false, memberDiags);

        var members = MemberMappingResolver.ResolveMembers(
            classCtx,
            new List<IPropertySymbol> { classIdProp, readOnlyWithSetterProxy },
            new List<IPropertySymbol> { readOnlyWithSetterProxy, classIdProp },
            isFactoryConstruction: false,
            ctorSatisfiesRequired: false);

        members.Should().ContainSingle().Which.TargetName.Should().Be("Id");
        memberDiags.Should().BeEmpty();
    }

    [Fact]
    public void ProcessMapperSymbol_WhenNonNullableDottedPathMapsToNullableTargetPropertyAndParameter_PreservesNonNullableSourceStrategy()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace SolidDottedToNullableNs;

public enum SrcTone { Warm = 1, Cool = 2 }
public enum DstTone { Warm = 10, Cool = 20 }

public sealed class SolidInner
{
    public SrcTone Tone { get; set; } = SrcTone.Warm;
}

public sealed class SrcRoot
{
    public SolidInner Inner { get; set; } = new SolidInner();
}

public sealed class PropDst
{
    public DstTone? Tone { get; set; }
}

public sealed class CtorDst
{
    public DstTone? Tone { get; }
    public CtorDst(DstTone? tone) { Tone = tone; }
}

[Mapper]
public partial class SolidDottedMapper
{
    [MapProperty(""Inner.Tone"", ""Tone"")]
    public partial PropDst MapToProp(SrcRoot source);

    [MapProperty(""Inner.Tone"", ""tone"")]
    public partial CtorDst MapToCtor(SrcRoot source);
}
";
        var comp = CreateCompilation(source);
        var mapperSym = comp.GetTypeByMetadataName("SolidDottedToNullableNs.SolidDottedMapper")!;
        var mapping = MapperGenerator.ProcessMapperSymbol(mapperSym, comp, CancellationToken.None);

        mapping.Should().NotBeNull();
        mapping!.Methods.Should().HaveCount(2);

        var propMethod = mapping.Methods.Single(m => m.MethodName == "MapToProp");
        var propStrategy = propMethod.Members.Should().ContainSingle().Which.Strategy
            .Should().BeOfType<ConversionStrategy.BuiltinConversion>().Subject;
        propStrategy.IsSourceNullable.Should().BeFalse();
        propStrategy.IsTargetNullable.Should().BeTrue();

        var ctorMethod = mapping.Methods.Single(m => m.MethodName == "MapToCtor");
        var ctorParams = ctorMethod.Construction.Should().BeOfType<ConstructionStrategy.ParameterizedConstructor>().Subject.Parameters;
        var paramStrategy = ctorParams.Should().ContainSingle().Which.Strategy
            .Should().BeOfType<ConversionStrategy.BuiltinConversion>().Subject;
        paramStrategy.IsSourceNullable.Should().BeFalse();
        paramStrategy.IsTargetNullable.Should().BeTrue();

        string generated = CodeEmitter.GenerateSourceCode(mapping);
        generated.Should().NotContain("is { } _v");
    }

    [Fact]
    public void ResolveParameters_WhenDestinationOrSourceIgnoredOnNonDefaultParameter_SetsAllViableFalseAndRejectsTwoArgFactory()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace IgnoredNonDefaultParamNs;

public sealed class Src
{
    public int Id { get; set; }
    public string Secret { get; set; } = ""hidden"";
}

public sealed class DstIgnDest
{
    public int Marker { get; private set; }
    public static DstIgnDest Create(int id, string requiredIgnored) => new DstIgnDest { Marker = 2 };
    public static DstIgnDest Create() => new DstIgnDest { Marker = 0 };
}

public sealed class DstIgnSrc
{
    public int Marker { get; private set; }
    public static DstIgnSrc Create(int id, string secret) => new DstIgnSrc { Marker = 2 };
    public static DstIgnSrc Create() => new DstIgnSrc { Marker = 0 };
}

[Mapper(StrictMapping = false)]
public partial class IgnoredFactoryParamMapper
{
    [MapFactory(""Create"")]
    [MapIgnore(""requiredIgnored"")]
    public partial DstIgnDest MapIgnDest(Src source);

    [MapFactory(""Create"")]
    [MapIgnoreSource(""Secret"")]
    public partial DstIgnSrc MapIgnSrc(Src source);
}
";
        var (diags, generated, comp) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().Contain("DstIgnDest.Create()");
        generated.Should().Contain("DstIgnSrc.Create()");

        // Direct unit check on ParameterMappingResolver.ResolveParameters out allViable for both branches (L24 & L45)
        var mapperSym = comp.GetTypeByMetadataName("IgnoredNonDefaultParamNs.IgnoredFactoryParamMapper")!;

        var mDest = mapperSym.GetMembers("MapIgnDest").OfType<IMethodSymbol>().Single();
        var twoArgDestFactory = ((INamedTypeSymbol)mDest.ReturnType).GetMembers("Create").OfType<IMethodSymbol>().Single(m => m.Parameters.Length == 2);
        var ctxDest = new MethodMappingContext(
            mapperSym, mDest, comp, new List<IMethodSymbol> { mDest },
            mDest.Parameters[0].Type, mDest.ReturnType, mDest.Parameters[0].Type, mDest.ReturnType,
            "source", MemberResolutionEngine.GetAllProperties(mDest.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "requiredIgnored" }, new HashSet<string>(),
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: false, enumStrategy: 0, enumIgnoreCase: false, new List<DiagnosticInfo>());

        ParameterMappingResolver.ResolveParameters(twoArgDestFactory.Parameters, ctxDest, new List<DiagnosticInfo>(), out bool viableDest);
        viableDest.Should().BeFalse();

        var mSrc = mapperSym.GetMembers("MapIgnSrc").OfType<IMethodSymbol>().Single();
        var twoArgSrcFactory = ((INamedTypeSymbol)mSrc.ReturnType).GetMembers("Create").OfType<IMethodSymbol>().Single(m => m.Parameters.Length == 2);
        var ctxSrc = new MethodMappingContext(
            mapperSym, mSrc, comp, new List<IMethodSymbol> { mSrc },
            mSrc.Parameters[0].Type, mSrc.ReturnType, mSrc.Parameters[0].Type, mSrc.ReturnType,
            "source", MemberResolutionEngine.GetAllProperties(mSrc.Parameters[0].Type),
            new Dictionary<string, string>(), new HashSet<string>(), new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Secret" },
            new Dictionary<string, string>(), new Dictionary<string, string>(), new Dictionary<string, string>(),
            isStrict: false, enumStrategy: 0, enumIgnoreCase: false, new List<DiagnosticInfo>());

        ParameterMappingResolver.ResolveParameters(twoArgSrcFactory.Parameters, ctxSrc, new List<DiagnosticInfo>(), out bool viableSrc);
        viableSrc.Should().BeFalse();
    }

    // 4. CrossMapperCycleScanner, DiagnosticLocationHelper & MapperExtractor
    //    Hard Survivor Closure

    [Fact]
    public void CollectCrossMapperEdges_WhenCanceledInRootLoopOrRightBeforeQueueLoop_ThrowsAtExactCancellationGuards()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace ExactCycleCancelNs;

public sealed class S { public int Id { get; set; } }
public sealed class D { public int Id { get; set; } }

public sealed class EmptyConverter : IConverter<S, D>
{
    public D Convert(S source) => new D();
}

[Mapper]
public partial class PureRootNoConverterMapper
{
    public partial D Map(S source);
}

[Mapper]
public partial class PureRootMapper
{
    [UseConverter(typeof(EmptyConverter))]
    public partial D Map(S source);
}
";
        var comp = CreateCompilation(source);
        var noConvSym = comp.GetTypeByMetadataName("ExactCycleCancelNs.PureRootNoConverterMapper")!;
        var noConvMap = noConvSym.GetMembers("Map").OfType<IMethodSymbol>().Single();

        // 1. Kills L26: PureRootNoConverterMapper has ZERO converters and ZERO helper methods, so queue is empty and ONLY L26 checks cancellation!
        using var ctsRoot = new CancellationTokenSource();
        ctsRoot.Cancel();
        Action actRoot = () => CrossMapperCycleScanner.CollectCrossMapperEdges(
            noConvSym, new List<IMethodSymbol> { noConvMap }, comp, ctsRoot.Token);
        actRoot.Should().Throw<OperationCanceledException>();

        var rootSym = comp.GetTypeByMetadataName("ExactCycleCancelNs.PureRootMapper")!;
        var mapMethod = rootSym.GetMembers("Map").OfType<IMethodSymbol>().Single();

        // 2. Kills L60: Token starts uncanceled (passes L26 & enqueues EmptyConverter), then cancels when rootMapper.GetMembers() is called at L46!
        using var ctsQueue = new CancellationTokenSource();
        var (proxyRoot, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>(
            delegateTarget: rootSym,
            customHandler: (mi, args) =>
            {
                if (mi.Name == "GetMembers" && (args == null || args.Length == 0))
                {
                    ctsQueue.Cancel();
                    return Tuple.Create<bool, object?>(true, ImmutableArray<ISymbol>.Empty);
                }
                return Tuple.Create<bool, object?>(false, null);
            });

        Action actQueue = () => CrossMapperCycleScanner.CollectCrossMapperEdges(
            proxyRoot, new List<IMethodSymbol> { mapMethod }, comp, ctsQueue.Token);
        actQueue.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void CollectCrossMapperEdges_WhenExternalMapperHasPartialDefPartNonGeneratedHooksZeroParamIndexersAndLeadingWrongOverloads_ExcludesFalseEdges()
    {
        const string source = @"
using EricksonLopez.Mapper;

namespace ExternalScannerPrecisionNs;

public abstract class PolyBaseSrc { public int Id { get; set; } }
public sealed class PolySubSrc : PolyBaseSrc { }
public sealed class OtherSrc { public int Id { get; set; } }

public abstract class PolyBaseDst { public int Id { get; set; } }
public sealed class PolySubDst : PolyBaseDst { }

public sealed class ChildSrc { public int Value { get; set; } }
public sealed class ChildDst { public int Value { get; set; } }
public sealed class WrongDst { public int Value { get; set; } }

public sealed class MidSrc { public ChildSrc? Child { get; set; } }
public sealed class MidDst { public ChildDst? Child { get; set; } }
public sealed class RootSrc { public MidSrc? Mid { get; set; } }
public sealed class RootDst { public MidDst? Mid { get; set; } }

public sealed class PoisonBackConverter : IConverter<MidSrc, MidDst>
{
    public MidDst Convert(MidSrc source)
    {
        _ = new PrecisionRootMapper().MapRoot(new RootSrc());
        return new MidDst();
    }
}

public sealed class BridgeToExternalConverter : IConverter<RootSrc, RootDst>
{
    private readonly ExternalPrecisionClassMapper _cls = null!;
    private readonly IExternalPrecisionInterfaceMapper _ifc = null!;

    public RootDst Convert(RootSrc source)
    {
        _ = _ifc.MapIfaceValid(new MidSrc());
        return new RootDst { Mid = _cls.MapMid(new MidSrc()) };
    }
}

[Mapper]
public abstract partial class ExternalPrecisionClassMapper
{
    // 0-parameter non-void ordinary method and 1-parameter indexer BEFORE valid methods (kills L148 && -> ||)
    public ChildDst ZeroParamFactory() => new ChildDst();
    public ChildDst this[ChildSrc index] => new ChildDst();

    // Wrong source / wrong return overloads declared BEFORE MapPolySub and MapChild on the SAME mapper (kills L160 & L174 && -> ||)
    public WrongDst MapWrongPolyReturn(PolySubSrc s)
    {
        _ = new PrecisionRootMapper().MapRoot(new RootSrc());
        return new WrongDst();
    }

    public PolySubDst MapWrongPolySource(OtherSrc s)
    {
        _ = new PrecisionRootMapper().MapRoot(new RootSrc());
        return new PolySubDst();
    }

    public WrongDst MapWrongChildReturn(ChildSrc s)
    {
        _ = new PrecisionRootMapper().MapRoot(new RootSrc());
        return new WrongDst();
    }

    public ChildDst MapWrongChildSource(OtherSrc s)
    {
        _ = new PrecisionRootMapper().MapRoot(new RootSrc());
        return new ChildDst();
    }

    [MapDerivedType(typeof(PolySubSrc), typeof(PolySubDst))]
    public partial PolyBaseDst MapPoly(PolyBaseSrc s);

    public partial PolySubDst MapPolySub(PolySubSrc s);
    public partial MidDst MapMid(MidSrc s);
    public partial ChildDst MapChild(ChildSrc s);

    // Non-generated abstract hook on class (TypeKind != Interface, IsAbstract == true -> kills L81 && -> ||)
    [UseConverter(typeof(PoisonBackConverter))]
    public abstract MidDst AbstractHookOnClass(MidSrc s);
}

[Mapper]
public partial interface IExternalPrecisionInterfaceMapper
{
    MidDst MapIfaceValid(MidSrc s);

    // Non-abstract default interface method (TypeKind == Interface, IsAbstract == false -> kills L81 && -> ||)
    [UseConverter(typeof(PoisonBackConverter))]
    MidDst DefaultMethodOnInterface(MidSrc s) => new MidDst();
}

[Mapper]
public partial class PrecisionRootMapper
{
    [UseConverter(typeof(BridgeToExternalConverter))]
    public partial RootDst MapRoot(RootSrc s);
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diags.Where(d => d.Id == "ELM010").Should().BeEmpty();

        // Use pre-generation compilation so external partial definitions still have PartialImplementationPart == null and exercise AddExternalMapperStructuralEdges directly
        var comp = CreateCompilation(source);
        var rootSym = comp.GetTypeByMetadataName("ExternalScannerPrecisionNs.PrecisionRootMapper")!;
        var candidates = MethodSignatureCollector.CollectCandidateMethods(rootSym, false, new List<DiagnosticInfo>(), CancellationToken.None);
        var edges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootSym, candidates, comp, CancellationToken.None);

        // Verify neither AbstractHookOnClass nor DefaultMethodOnInterface got converter edges
        edges.Keys.Should().NotContain(k => k.Contains("AbstractHookOnClass", StringComparison.Ordinal));
        edges.Keys.Should().NotContain(k => k.Contains("DefaultMethodOnInterface", StringComparison.Ordinal));

        string mapPolyKey = "global::ExternalScannerPrecisionNs.ExternalPrecisionClassMapper::MapPoly(global::ExternalScannerPrecisionNs.PolyBaseSrc)";
        edges.Should().ContainKey(mapPolyKey);
        edges[mapPolyKey].Should().Equal(
            "global::ExternalScannerPrecisionNs.ExternalPrecisionClassMapper::MapPolySub(global::ExternalScannerPrecisionNs.PolySubSrc)");

        string mapMidKey = "global::ExternalScannerPrecisionNs.ExternalPrecisionClassMapper::MapMid(global::ExternalScannerPrecisionNs.MidSrc)";
        edges.Should().ContainKey(mapMidKey);
        edges[mapMidKey].Should().Equal(
            "global::ExternalScannerPrecisionNs.ExternalPrecisionClassMapper::MapChild(global::ExternalScannerPrecisionNs.ChildSrc)");

        // Also cover L68 `if (member.PartialDefinitionPart != null) continue;` via external mapper proxy
        var extClassSym = comp.GetTypeByMetadataName("ExternalScannerPrecisionNs.ExternalPrecisionClassMapper")!;
        var hookSym = extClassSym.GetMembers("AbstractHookOnClass").OfType<IMethodSymbol>().Single();

        var (implPartMethodProxy, _) = ClosureSymbolProxy.CreateSymbol<IMethodSymbol>(
            delegateTarget: hookSym,
            customHandler: (mi, _) => mi.Name switch
            {
                "get_PartialDefinitionPart" => Tuple.Create<bool, object?>(true, hookSym),
                "get_IsPartialDefinition" => Tuple.Create<bool, object?>(true, true),
                "get_PartialImplementationPart" => Tuple.Create<bool, object?>(true, null),
                "get_DeclaringSyntaxReferences" => Tuple.Create<bool, object?>(true, ImmutableArray<SyntaxReference>.Empty),
                _ => Tuple.Create<bool, object?>(false, null)
            });

        var (extMapperProxy, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>(
            delegateTarget: extClassSym,
            customHandler: (mi, args) =>
            {
                if (mi.Name == "GetMembers" && (args == null || args.Length == 0))
                {
                    return Tuple.Create<bool, object?>(true, ImmutableArray.Create<ISymbol>(implPartMethodProxy));
                }
                return Tuple.Create<bool, object?>(false, null);
            });

        var (fieldProxy, fieldProxyState) = ClosureSymbolProxy.CreateSymbol<IFieldSymbol>();
        fieldProxyState.Name = "_extProxyField";
        fieldProxyState.PropertyOrReturnType = extMapperProxy;

        const string fieldConvSource = @"
using EricksonLopez.Mapper;
namespace FieldProxyScanNs;
public sealed class S { public int Id { get; set; } }
public sealed class D { public int Id { get; set; } }
[Mapper]
public partial class FieldRootMapper
{
    [UseConverter(""_extProxyField"")]
    public partial D Map(S s);
}
";
        var fieldComp = CreateCompilation(fieldConvSource);
        // Re-bind extMapperProxy.ContainingAssembly to fieldComp.Assembly so EnqueueIfInAssembly enqueues it
        var (extMapperInFieldAsm, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>(
            delegateTarget: extClassSym,
            customHandler: (mi, args) =>
            {
                if (mi.Name == "get_ContainingAssembly")
                {
                    return Tuple.Create<bool, object?>(true, fieldComp.Assembly);
                }
                if (mi.Name == "GetMembers" && args != null && args.Length == 1 && (string?)args[0] == "Convert")
                {
                    return Tuple.Create<bool, object?>(true, ImmutableArray.Create<ISymbol>(hookSym));
                }
                if (mi.Name == "GetMembers" && (args == null || args.Length == 0))
                {
                    return Tuple.Create<bool, object?>(true, ImmutableArray.Create<ISymbol>(implPartMethodProxy));
                }
                return Tuple.Create<bool, object?>(false, null);
            });
        fieldProxyState.PropertyOrReturnType = extMapperInFieldAsm;

        var realFieldRoot = fieldComp.GetTypeByMetadataName("FieldProxyScanNs.FieldRootMapper")!;
        var realFieldMapMethod = realFieldRoot.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var (fieldRootProxy, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>(
            delegateTarget: realFieldRoot,
            customHandler: (mi, args) =>
            {
                if (mi.Name == "GetMembers" && args != null && args.Length == 1 && (string?)args[0] == "_extProxyField")
                {
                    return Tuple.Create<bool, object?>(true, ImmutableArray.Create<ISymbol>(fieldProxy));
                }
                return Tuple.Create<bool, object?>(false, null);
            });

        var proxyEdges = CrossMapperCycleScanner.CollectCrossMapperEdges(
            fieldRootProxy, new List<IMethodSymbol> { realFieldMapMethod }, fieldComp, CancellationToken.None);
        proxyEdges.Keys.Should().NotContain(k => k.Contains("AbstractHookOnClass", StringComparison.Ordinal));
    }

    [Fact]
    public void ReportDiagnosticsAndProcessMapperSymbol_WhenCancellationFiresAtExactGuards_ThrowsOperationCanceledException()
    {
        // 1. DiagnosticLocationHelper.ReportDiagnostics L44 cancellation guard
        var diagInfo = new DiagnosticInfo(
            "ELM001",
            "Unmapped",
            "Member {0}",
            "Mapper",
            (int)DiagnosticSeverity.Error,
            true,
            "",
            0,
            0,
            new[] { "Id" }.AsEquatableArray());
        var diagModel = new DiagnosticsModel(new[] { diagInfo }.AsEquatableArray());

        using var ctsSpc = new CancellationTokenSource();
        ctsSpc.Cancel();

        ConstructorInfo spcCtor = typeof(SourceProductionContext)
            .GetConstructors(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
            .OrderBy(c => c.GetParameters().Length)
            .First();
        ParameterInfo[] spcParams = spcCtor.GetParameters();
        var spcArgs = new object?[spcParams.Length];
        for (int i = 0; i < spcParams.Length; i++)
        {
            if (spcParams[i].ParameterType == typeof(CancellationToken))
            {
                spcArgs[i] = ctsSpc.Token;
            }
            else if (spcParams[i].ParameterType.IsValueType)
            {
                spcArgs[i] = Activator.CreateInstance(spcParams[i].ParameterType);
            }
        }
        var canceledSpc = (SourceProductionContext)spcCtor.Invoke(spcArgs);

        Action actReport = () => DiagnosticLocationHelper.ReportDiagnostics(diagModel, compilation: null, canceledSpc);
        actReport.Should().Throw<OperationCanceledException>();

        // 2. MapperExtractor.ProcessMapperSymbol L75 cancellation guard (cancels right after CollectCandidateMethods L63)
        const string mapperSource = @"
using EricksonLopez.Mapper;
namespace ExtractorCancelNs;
public sealed class S { public int Id { get; set; } }
public sealed class D { public int Id { get; set; } }
[Mapper]
public partial class CancelAtL75Mapper
{
    public partial D Map(S source);
}
";
        var comp = CreateCompilation(mapperSource);
        var realMapper = comp.GetTypeByMetadataName("ExtractorCancelNs.CancelAtL75Mapper")!;
        var realMap = realMapper.GetMembers("Map").OfType<IMethodSymbol>().Single();

        using var ctsL75 = new CancellationTokenSource();
        bool passedCollectCandidates = false;
        var (mapMethodProxy, _) = ClosureSymbolProxy.CreateSymbol<IMethodSymbol>(
            delegateTarget: realMap,
            customHandler: (mi, _) =>
            {
                if (mi.Name == "get_TypeParameters" && !passedCollectCandidates)
                {
                    passedCollectCandidates = true;
                    ctsL75.Cancel();
                }
                else if (mi.Name == "get_ReturnType" && passedCollectCandidates)
                {
                    throw new InvalidOperationException("Reached ExtractMethodMapping without throwing at MapperExtractor L75.");
                }
                return Tuple.Create<bool, object?>(false, null);
            });

        var (mapperProxy, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>(
            delegateTarget: realMapper,
            customHandler: (mi, args) =>
            {
                if (mi.Name == "GetMembers" && (args == null || args.Length == 0))
                {
                    return Tuple.Create<bool, object?>(true, ImmutableArray.Create<ISymbol>(mapMethodProxy));
                }
                return Tuple.Create<bool, object?>(false, null);
            });

        Action actExtract = () => MapperExtractor.ProcessMapperSymbol(
            mapperProxy, comp, new AssemblyDefaults(true, 0, false), ctsL75.Token);
        actExtract.Should().Throw<OperationCanceledException>();
    }

    // 5. FastAst Direct AST Reinforcement for Strategy, MemberResolution &
    //    Pipeline Contracts (Zero EmitAndExecute Dependency)

    [Fact]
    public void MemberResolutionEngine_WhenEvaluatingIgnoreHierarchyPathsAndInterfaceShadowing_EnforcesAllContractsFast()
    {
        const string source = @"
using System;
using EricksonLopez.Mapper;

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class MapProperty : Attribute
{
    public MapProperty(string one) { }
    public MapProperty(string src, string dst) { }
}

public interface IIgnoredIface
{
    [MapperIgnore] string Hidden { get; }
    public static int StaticVal => 1;
    string this[int idx] { get; }
    int Code { get; }
}

public interface IChildIface : IIgnoredIface
{
    new string Code { get; }
}

public interface ISiblingIface
{
    string Code { get; }
}

public interface IDiamondIface : IIgnoredIface, ISiblingIface { }

public class BaseModel : IIgnoredIface
{
    public string Hidden { get; set; } = """";
    public string this[int idx] => """";
    public int Code => 0;
    [MapperIgnore] public virtual string Secret { get; set; } = """";
}

public sealed class DerivedModel : BaseModel
{
    public override string Secret { get; set; } = """";
}

public sealed class ExplicitDualModel : IIgnoredIface
{
    string IIgnoredIface.Hidden => """";
    public string Hidden { get; set; } = """";
    public string this[int idx] => """";
    public int Code => 0;
}

public sealed class PathHolder
{
    [MapProperty(""OnlyOne"")]
    [MapProperty(""Missing.Leaf"", ""Dest"")]
    public void Map() { }
}
";
        var comp = CreateCompilation(source, filePath: "FastMemberRes.cs");

        var derived = comp.GetTypeByMetadataName("DerivedModel")!;
        var derivedAllProps = MemberResolutionEngine.GetAllProperties(derived);
        MemberResolutionEngine.HasMapperIgnore(derivedAllProps.Single(p => p.Name == "Secret")).Should().BeTrue();
        MemberResolutionEngine.HasMapperIgnore(derivedAllProps.Single(p => p.Name == "Hidden")).Should().BeTrue();

        var dual = comp.GetTypeByMetadataName("ExplicitDualModel")!;
        MemberResolutionEngine.HasMapperIgnore(dual.GetMembers("Hidden").OfType<IPropertySymbol>().Single()).Should().BeFalse();

        var childProps = MemberResolutionEngine.GetAllProperties(comp.GetTypeByMetadataName("IChildIface")!);
        childProps.Where(p => p.Name == "Code").Should().ContainSingle().Which.Type.SpecialType.Should().Be(SpecialType.System_String);

        var diamondProps = MemberResolutionEngine.GetAllProperties(comp.GetTypeByMetadataName("IDiamondIface")!);
        var mapMethod = comp.GetTypeByMetadataName("PathHolder")!.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var diamondDiags = new List<DiagnosticInfo>();
        MemberResolutionEngine.MatchProperty(diamondProps, "Code", mapMethod, "Code", diamondDiags).Should().BeNull();
        diamondDiags.Should().ContainSingle(d => d.Id == "ELM005");

        var ignoredSet = new HashSet<string>(StringComparer.Ordinal) { "   ", "  order.secret  " };
        MemberResolutionEngine.IsSourcePathIgnored(".Lead", ignoredSet).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Order.Secret", ignoredSet).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("Order.Secret.Token", ignoredSet).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("Other.Secret.Token", ignoredSet).Should().BeFalse();

        var pathDiags = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(derived, "Missing.Leaf", mapMethod, "Dest", pathDiags).Should().BeNull();
        pathDiags.Should().ContainSingle(d => d.Id == "ELM027" && d.FilePath == "FastMemberRes.cs");

        var metaMethod = comp.GetSpecialType(SpecialType.System_Object).GetMembers("ToString").OfType<IMethodSymbol>().First();
        var metaDiags = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(derived, "Secret.Length", metaMethod, "Dest", metaDiags).Should().BeNull();
        metaDiags.Should().ContainSingle(d => d.Id == "ELM027" && d.FilePath == "");
    }

    [Fact]
    public void ConversionStrategyFactory_WhenCollectionsFlagsValueObjectsAndExtendedNumericsEvaluated_ResolvesExactStrategiesFast()
    {
        const string source = @"
#nullable enable
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using EricksonLopez.Mapper;

[Flags] public enum UlongSrcFlags : ulong { None = 0UL, A = 1UL, High = 1UL << 42, Both = (1UL << 42) | 1UL }
[Flags] public enum UlongDstFlags : ulong { None = 0UL, A = 1UL, High = 1UL << 42 }
[Flags] public enum CompSrcFlags : uint { A = 1U, B = 2U, AB = 3U }
[Flags] public enum CompDstDiffFlags : uint { A = 10U, B = 20U, AB = 30U }
public enum PlainThreeEnum { A = 1, B = 2, Three = 3 }
[Flags] public enum TwoBitFlags { A = 1, B = 2 }

[ValueObject]
public readonly struct CreateOnlyVo
{
    public int Value { get; }
    private CreateOnlyVo(int v) { Value = v; }
    public static CreateOnlyVo Create(int v) => new CreateOnlyVo(v);
}

[ValueObject]
public sealed class GenericRejectedVo<T>
{
    public T Value { get; }
    public GenericRejectedVo(T v) { Value = v; }
}

public sealed class MatrixHolder
{
    public List<string?> NullStrList { get; set; } = new();
    public List<string> NonNullStrList { get; set; } = new();
    public string?[] NullStrArr { get; set; } = Array.Empty<string?>();
    public ImmutableList<int> ImmList { get; set; } = ImmutableList<int>.Empty;
    public ImmutableHashSet<int> ImmSet { get; set; } = ImmutableHashSet<int>.Empty;
    public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenSet<string> FrozSet { get; set; } = FrozenSet<string>.Empty;
    public FrozenDictionary<string, int> FrozDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public Dictionary<string, long> MutDictLong { get; set; } = new();
    public HashSet<string> MutHashStr { get; set; } = new();
    public ImmutableHashSet<long> ImmSetLong { get; set; } = ImmutableHashSet<long>.Empty;
    public IImmutableSet<long> IImmSetLong { get; set; } = ImmutableHashSet<long>.Empty;
    public ReadOnlyCollection<long> RoCollLong { get; set; } = new(new List<long>());
    public List<int> ListInt { get; set; } = new();
    public GenericRejectedVo<string> GenVo { get; set; } = new("""");
    public CreateOnlyVo? NullCreateVo { get; set; }
    public Guid? NullGuid { get; set; }
    public nint NIntVal { get; set; }
    public nuint NUIntVal { get; set; }
    public ulong U64Val { get; set; }
    public long I64Val { get; set; }
    public Int128 I128Val { get; set; }
    public UInt128 U128Val { get; set; }
    public decimal DecVal { get; set; }
    public double DblVal { get; set; }
}
";
        var comp = CreateCompilation(source, filePath: "FastStrategy.cs");
        var holder = comp.GetTypeByMetadataName("MatrixHolder")!;
        var loc = holder.Locations[0];
        var methods = new List<IMethodSymbol>();
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var longType = comp.GetSpecialType(SpecialType.System_Int64);

        // Element nullability mismatch on array -> list & FilePath vs Location.None
        var dArr = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "NullStrArr"), GetPropertyType(holder, "NonNullStrList"), methods, dArr, loc, "Arr", isStrict: true);
        dArr.Should().ContainSingle(d => d.Id == "ELM004" && d.FilePath == "FastStrategy.cs");

        var dNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "NullStrList"), GetPropertyType(holder, "NonNullStrList"), methods, dNone, Location.None, "Lst", isStrict: true);
        dNone.Should().ContainSingle(d => d.Id == "ELM004" && d.FilePath == "");

        // Immutable/Frozen same-type direct assignment
        foreach (string p in new[] { "ImmList", "ImmSet", "ImmDict", "FrozSet", "FrozDict" })
        {
            var t = GetPropertyType(holder, p);
            ConversionStrategyFactory.GetConversionStrategy(t, t, methods, new List<DiagnosticInfo>(), Location.None, p, isStrict: true)
                .Should().BeOfType<ConversionStrategy.DirectAssignment>();
        }

        // Frozen comparer preservation & collection targets
        ((ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "FrozDict"), GetPropertyType(holder, "MutDictLong"), methods, new List<DiagnosticInfo>(), Location.None, "FD", isStrict: true))
            .PreserveComparer.Should().BeTrue();
        ((ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "FrozSet"), GetPropertyType(holder, "MutHashStr"), methods, new List<DiagnosticInfo>(), Location.None, "FS", isStrict: true))
            .PreserveComparer.Should().BeTrue();
        ((ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "ListInt"), GetPropertyType(holder, "ImmSetLong"), methods, new List<DiagnosticInfo>(), Location.None, "IS", isStrict: true))
            .IsImmutableHashSet.Should().BeTrue();
        ((ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "ListInt"), GetPropertyType(holder, "IImmSetLong"), methods, new List<DiagnosticInfo>(), Location.None, "IIS", isStrict: true))
            .IsImmutableHashSet.Should().BeTrue();
        ((ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "ListInt"), GetPropertyType(holder, "RoCollLong"), methods, new List<DiagnosticInfo>(), Location.None, "ROC", isStrict: true))
            .IsReadOnlyCollection.Should().BeTrue();

        // Generic VO rejection + Create factory narrowing diagnostic propagation & TargetNullableType
        ConversionStrategyFactory.GetConversionStrategy(
            strType, GetPropertyType(holder, "GenVo"), methods, new List<DiagnosticInfo>(), Location.None, "GV", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        var dNarrowVo = new List<DiagnosticInfo>();
        var sNarrowVo = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longType, GetPropertyType(holder, "NullCreateVo"), methods, dNarrowVo, loc, "NCV", isStrict: false, compilation: comp, mapperSymbol: holder);
        sNarrowVo.Kind.Should().Be(3);
        sNarrowVo.ValuePropertyName.Should().Be("Create");
        sNarrowVo.TargetNullableType.Should().Be("global::CreateOnlyVo?");
        dNarrowVo.Should().ContainSingle(d => d.Id == "ELM015" && d.FilePath == "FastStrategy.cs");

        // String -> Guid? single-side nullable BuiltinConversion
        var bcGuid = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            strType, GetPropertyType(holder, "NullGuid"), methods, new List<DiagnosticInfo>(), Location.None, "NG", isStrict: true);
        bcGuid.TargetNullableType.Should().Be("global::System.Guid?");

        // Flags high-bit ulong, overlapping composite mask, and asymmetric non-flags rejection
        var dFlags = new List<DiagnosticInfo>();
        var sUlongFlags = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            comp.GetTypeByMetadataName("UlongSrcFlags")!, comp.GetTypeByMetadataName("UlongDstFlags")!, methods, dFlags, Location.None, "UF", isStrict: true, enumStrategy: 1);
        dFlags.Should().BeEmpty();
        sUlongFlags.ExpressionTemplate.Should().Contain("0x40000000001UL");

        var sCompByName = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            comp.GetTypeByMetadataName("CompSrcFlags")!, comp.GetTypeByMetadataName("CompDstDiffFlags")!, methods, new List<DiagnosticInfo>(), Location.None, "CF", isStrict: true, enumStrategy: 0);
        sCompByName.ExpressionTemplate.Should().Contain("0x3UL");

        var dAsym = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            comp.GetTypeByMetadataName("PlainThreeEnum")!, comp.GetTypeByMetadataName("TwoBitFlags")!, methods, dAsym, Location.None, "AF", isStrict: true, enumStrategy: 1)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        dAsym.Should().ContainSingle(d => d.Id == "ELM014");

        // Extended numerics widening + decimal ELM025 FilePath
        foreach ((string sProp, string dProp) in new[]
        {
            ("U64Val", "I128Val"), ("U64Val", "U128Val"), ("U64Val", "DecVal"),
            ("NIntVal", "I64Val"), ("NIntVal", "I128Val"), ("NIntVal", "DecVal"),
            ("NUIntVal", "U64Val"), ("NUIntVal", "I128Val"), ("NUIntVal", "U128Val"), ("NUIntVal", "DecVal")
        })
        {
            ConversionStrategyFactory.GetConversionStrategy(
                GetPropertyType(holder, sProp), GetPropertyType(holder, dProp), methods, new List<DiagnosticInfo>(), Location.None, sProp, isStrict: true)
                .Should().BeOfType<ConversionStrategy.DirectAssignment>();
        }

        var dDec = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "DecVal"), GetPropertyType(holder, "DblVal"), methods, dDec, loc, "Dec", isStrict: false);
        dDec.Should().ContainSingle(d => d.Id == "ELM025" && d.FilePath == "FastStrategy.cs");
    }

    [Fact]
    public void PipelineResolvers_WhenEvaluatedPurelyViaAstAndGeneratorDriver_EnforceConverterStructSetsRequiredFactoryAndAttributeContractsFast()
    {
        const string validPipelineSource = @"
using System;
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace FastPipelineValidNs;

public enum SrcMode { alpha_mode = 1 }
public enum DstMode { ALPHA_MODE = 50 }

public sealed class Src
{
    public int Id { get; set; }
    public long Narrow { get; set; }
    public string? MaybeLabel { get; set; }
    public SrcMode Mode { get; set; }
    public int IgnoredSecret { get; set; }
}

public sealed class MultiCtorConv : IConverter<Src, SimpleDst>
{
    public MultiCtorConv(int unused) { }
    public MultiCtorConv() { }
    public SimpleDst Convert(Src source) => new SimpleDst { Id = source.Id };
}

public sealed class SimpleDst
{
    public int Id { get; set; }
    public string EqualityContract { get; set; } = ""keep"";
}

public struct StructWithEqContract
{
    public Type EqualityContract => typeof(StructWithEqContract);
    public int Id { get; set; }
    public StructWithEqContract() { Id = 0; }
    public StructWithEqContract(int id, string unmapped) { Id = id; }
}

public struct StructWithPrivSet
{
    public int Id { get; private set; }
    public StructWithPrivSet() { Id = 0; }
    public StructWithPrivSet(int id) { Id = id; }
}

public sealed class SetsReqDst
{
    public required int Id { get; init; }
    public required string UnmappedReq { get; init; }

    [SetsRequiredMembers]
    public SetsReqDst(int id)
    {
        Id = id;
        UnmappedReq = ""ok"";
    }
}

public sealed class OverloadFactoryDst
{
    public int Narrow { get; }
    public string Label { get; } = ""default"";

    public static OverloadFactoryDst Create(string maybeLabel, int narrow) => new OverloadFactoryDst(narrow, maybeLabel);
    public static OverloadFactoryDst Create(int narrow) => new OverloadFactoryDst(narrow, ""default"");

    private OverloadFactoryDst(int narrow, string label)
    {
        Narrow = narrow;
        Label = label;
    }
}

public sealed class AttrConfiguredDst
{
    public int IgnoredSecret { get; set; }
    public DstMode Mode { get; set; }
    public string FixedStamp { get; set; } = """";
}

[Mapper(StrictMapping = false)]
public partial class FastValidPipelineMapper
{
    [UseConverter(typeof(MultiCtorConv))]
    public partial SimpleDst MapViaMultiCtorConv(Src s);

    public partial SimpleDst MapEqContractClass(Src s);
    public partial StructWithEqContract MapEqContractStruct(Src s);
    public partial StructWithPrivSet MapPrivSetStruct(Src s);
    public partial SetsReqDst MapSetsReq(Src s);

    [MapFactory(""Create"")]
    public partial OverloadFactoryDst MapFactoryOverload(Src s);

    [MapIgnoreSource(""IgnoredSecret"")]
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapValue(""FixedStamp"", ""\""stamped\"""")]
    public partial AttrConfiguredDst MapAttrs(Src s);
}
";
        var (diags, generated, _) = GeneratorTestHelper.RunGenerator(validPipelineSource, verifyEmittedCodeCompiles: true);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags.Should().ContainSingle(d => d.Id == "ELM015" && d.Severity == DiagnosticSeverity.Warning);

        generated.Should().NotContain("EqualityContract");
        generated.Should().Contain("new global::FastPipelineValidNs.StructWithEqContract()");
        generated.Should().Contain("new global::FastPipelineValidNs.StructWithPrivSet(s.Id)");
        generated.Should().Contain("new global::FastPipelineValidNs.SetsReqDst(s.Id)");
        generated.Should().Contain("global::FastPipelineValidNs.OverloadFactoryDst.Create(checked((int)(s.Narrow)))");
        generated.Should().Contain("FixedStamp = (\"stamped\"),");
        generated.Should().Contain("ALPHA_MODE");
        generated.Should().NotContain("IgnoredSecret");

        // Inaccessible private struct converter must be rejected with ELM013 (kills L54 accessibility check on struct converters)
        const string inaccessibleStructConvSource = @"
using EricksonLopez.Mapper;

namespace FastInaccessibleConvNs;

public sealed class Src { public int Id { get; set; } }
public sealed class Dst { public int Id { get; set; } }

public static class SecretHolder
{
    private struct PrivateStructConverter : IConverter<Src, Dst>
    {
        public Dst Convert(Src source) => new Dst { Id = source.Id };
    }
}

[Mapper]
public partial class DummyMapper
{
    public partial Dst Map(Src s);
}
";
        var compPriv = CreateCompilation(inaccessibleStructConvSource);
        var mapperSym = compPriv.GetTypeByMetadataName("FastInaccessibleConvNs.DummyMapper")!;
        var methodSym = mapperSym.GetMembers("Map").OfType<IMethodSymbol>().Single();
        var privStructConv = compPriv.GetTypeByMetadataName("FastInaccessibleConvNs.SecretHolder")!
            .GetTypeMembers("PrivateStructConverter").Single();
        var convDiags = new List<DiagnosticInfo>();

        string? validatedConv = AttributeValidator.ValidateConverterType(
            mapperSym,
            privStructConv,
            methodSym.Parameters[0].Type,
            methodSym.ReturnType,
            mapperSym.GetAttributes().Single(),
            methodSym,
            compPriv,
            convDiags);

        validatedConv.Should().BeNull();
        convDiags.Should().ContainSingle(d => d.Id == "ELM013");
    }

    // 6. FastAst Complete Matrix Closure (Zero-EmitAndExecute)

    [Fact]
    public void PolymorphismResolverAndSymbolTypeHelpers_WhenTopologicalCyclesSubtypesAndHintNamesEvaluated_EnforceExactOrderingAndHashesFast()
    {
        // Blank ParameterName fallback to "source" in CodeEmitter.GenerateSourceCode (L144)
        var blankParamMap = new TypeMapping(
            "Ns",
            "BlankParamMapper",
            IsStatic: false,
            Methods: new[]
            {
                new MethodMapping(
                    "MapBlank",
                    new TypeReference("Src", false),
                    new TypeReference("Dst", false),
                    new ConstructionStrategy.ObjectInitializer(),
                    new[] { new MemberMapping("Id", "Id", new ConversionStrategy.DirectAssignment()) }.AsEquatableArray(),
                    IsStrict: true,
                    DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
                    ParameterName: "   ")
            }.AsEquatableArray());
        CodeEmitter.GenerateSourceCode(blankParamMap).Should().Contain("MapBlank(Src source)");

        // Single-entry topological sort fast return (n <= 1)
        var (singleSym, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var singleMap = new DerivedTypeMapping("global::OnlySrc", "global::OnlyDst", "MapOnly");
        PolymorphismResolver.SortDerivedTypesTopologically(
            new List<(ITypeSymbol, DerivedTypeMapping)> { (singleSym, singleMap) })
            .Should().Equal(singleMap);

        // Interface DAG where super-interface has higher AllInterfaces count (3) than sub-interfaces (1),
        // proving topological edge ordering overrides raw GetInheritanceDepth sorting
        var (d1, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var (d2, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var (d3, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var (superIface, superState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        superState.TypeKind = TypeKind.Interface;
        superState.AllInterfaces = ImmutableArray.Create(d1, d2, d3);

        var (subA, subAState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        subAState.TypeKind = TypeKind.Interface;
        subAState.AllInterfaces = ImmutableArray.Create(superIface);

        var (subZ, subZState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        subZState.TypeKind = TypeKind.Interface;
        subZState.AllInterfaces = ImmutableArray.Create(superIface);

        var mapSuper = new DerivedTypeMapping("global::Super", "global::SuperDto", "MapSuper");
        var mapSubA = new DerivedTypeMapping("global::SubA", "global::SubADto", "MapSubA");
        var mapSubZ = new DerivedTypeMapping("global::SubZ", "global::SubZDto", "MapSubZ");

        PolymorphismResolver.SortDerivedTypesTopologically(
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (superIface, mapSuper),
                (subZ, mapSubZ),
                (subA, mapSubA)
            }).Should().Equal(mapSubA, mapSubZ, mapSuper);

        // Class BaseType depth + AllInterfaces depth tie-breaking (depth + AllInterfaces.Length)
        var (baseRoot, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var (baseMid, baseMidState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        baseMidState.BaseType = baseRoot;
        var (clsDepth2, clsDepth2State) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        clsDepth2State.BaseType = baseMid;

        var (ifaceDepth3, ifaceDepth3State) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        ifaceDepth3State.AllInterfaces = ImmutableArray.Create(d1, d2, d3);

        var (clsDepth1, clsDepth1State) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        clsDepth1State.BaseType = baseRoot;

        var mDepth3 = new DerivedTypeMapping("global::ZDepth3", "global::Dto", "M3");
        var mDepth2 = new DerivedTypeMapping("global::MDepth2", "global::Dto", "M2");
        var mDepth1 = new DerivedTypeMapping("global::ADepth1", "global::Dto", "M1");

        PolymorphismResolver.SortDerivedTypesTopologically(
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (clsDepth1, mDepth1),
                (clsDepth2, mDepth2),
                (ifaceDepth3, mDepth3)
            }).Should().Equal(mDepth3, mDepth2, mDepth1);

        // Cycle fallback (result.Count < n) with 1 visited root + 2 unvisited cyclic interface nodes sorted by CompareEntries
        var (cycShallow, cycShallowState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        var (cycDeep, cycDeepState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        cycShallowState.TypeKind = TypeKind.Interface;
        cycDeepState.TypeKind = TypeKind.Interface;
        cycShallowState.AllInterfaces = ImmutableArray.Create(cycDeep);
        cycDeepState.AllInterfaces = ImmutableArray.Create(cycShallow, d1, d2);
        var (acyclicRoot, _) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();

        var mapRoot = new DerivedTypeMapping("global::RootNode", "global::Dto", "MR");
        var mapCycShallow = new DerivedTypeMapping("global::AShallow", "global::Dto", "MS");
        var mapCycDeep = new DerivedTypeMapping("global::ZDeep", "global::Dto", "MD");

        PolymorphismResolver.SortDerivedTypesTopologically(
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (cycShallow, mapCycShallow),
                (acyclicRoot, mapRoot),
                (cycDeep, mapCycDeep)
            }).Should().Equal(mapRoot, mapCycDeep, mapCycShallow);

        // ShouldEmitIncompletePolymorphismWarning: empty MethodName in multi-entry list & nested concrete subtype discovery
        const string polySource = @"
namespace PolyFastNs
{
    public abstract class PolyBase { }
    public class CoveredMid : PolyBase { }
    public sealed class TransitiveLeaf : CoveredMid { }
    public static class OuterHolder
    {
        public sealed class NestedUncovered : PolyBase { }
    }
    public sealed class DummyMapper
    {
        private sealed class PrivateNestedMapper { }
    }
}
namespace FnvNs
{
    file partial class FMap { }
}
";
        var compPoly = CreateCompilation(polySource, filePath: "a");
        var polyBase = compPoly.GetTypeByMetadataName("PolyFastNs.PolyBase")!;
        var coveredMid = compPoly.GetTypeByMetadataName("PolyFastNs.CoveredMid")!;
        var nestedUncovered = compPoly.GetTypeByMetadataName("PolyFastNs.OuterHolder+NestedUncovered")!;
        var dummyMapper = compPoly.GetTypeByMetadataName("PolyFastNs.DummyMapper")!;

        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(
            dummyMapper,
            polyBase,
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (coveredMid, new DerivedTypeMapping("CoveredMid", "Dto", "MapCovered")),
                (nestedUncovered, new DerivedTypeMapping("NestedUncovered", "Dto", ""))
            },
            compPoly).Should().BeTrue();

        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(
            dummyMapper,
            polyBase,
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (coveredMid, new DerivedTypeMapping("CoveredMid", "Dto", "MapCovered"))
            },
            compPoly).Should().BeTrue();

        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(
            dummyMapper,
            polyBase,
            new List<(ITypeSymbol, DerivedTypeMapping)>
            {
                (coveredMid, new DerivedTypeMapping("CoveredMid", "Dto", "MapCovered")),
                (nestedUncovered, new DerivedTypeMapping("NestedUncovered", "Dto", "MapNested"))
            },
            compPoly).Should().BeFalse();

        // SymbolTypeHelpers: GetAccessibilityModifier & BuildHintName (global:: prefix, _, `, empty name, empty Locations, FNV-1a "a" -> e40c292c)
        SymbolTypeHelpers.GetAccessibilityModifier(compPoly.GetSpecialType(SpecialType.System_Object)).Should().Be("public");
        SymbolTypeHelpers.GetAccessibilityModifier(dummyMapper.GetTypeMembers("PrivateNestedMapper").Single()).Should().Be("private");

        var fmapDecl = compPoly.SyntaxTrees.Single().GetRoot()
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
            .Single(c => c.Identifier.ValueText == "FMap");
        var fmap = compPoly.GetSemanticModel(compPoly.SyntaxTrees.Single()).GetDeclaredSymbol(fmapDecl)!;
        SymbolTypeHelpers.GetAccessibilityModifier(fmap).Should().Be("file");
        SymbolTypeHelpers.BuildHintName(fmap, "file").Should().Be("FnvNs.FMap_e40c292c.g.cs");

        var (nsProxy, nsState) = ClosureSymbolProxy.CreateSymbol<INamespaceSymbol>();
        nsState.DisplayString = "global::My$Ns";
        var (hintSym, hintState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        hintState.ContainingNamespace = nsProxy;
        hintState.Name = "Bad$Name_Ok`1";
        SymbolTypeHelpers.BuildHintName(hintSym, "public").Should().Be("My_Ns.Bad_Name_Ok`1.g.cs");

        var (emptyNameSym, emptyNameState) = ClosureSymbolProxy.CreateSymbol<INamedTypeSymbol>();
        emptyNameState.Name = "";
        SymbolTypeHelpers.BuildHintName(emptyNameSym, "file").Should().Be("_.g.cs");
    }

    [Fact]
    public void DiagnosticLocationHelperAssemblyAndEnumExtractors_WhenRehydratingSpansAndExtractingAttributes_EnforceExactContractsFast()
    {
        const string namedCode = "// line0 header\nint x = 1;\n";
        var namedTree = CSharpSyntaxTree.ParseText(namedCode, path: "Rehyd.cs");
        var unnamedTree = CSharpSyntaxTree.ParseText("int unnamed = 42;\n", path: "");
        var comp = CSharpCompilation.Create(
            "RehydAsm",
            new[] { namedTree, unnamedTree },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var namedDiag = DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.UnmappedDestinationMember,
            Location.Create(namedTree, new TextSpan(0, 2)),
            "Prop");
        namedDiag.FilePath.Should().Be("Rehyd.cs");

        var noneDiag = DiagnosticLocationHelper.CreateDiagnostic(
            DiagnosticDescriptors.UnmappedDestinationMember,
            Location.None,
            "Prop");
        noneDiag.FilePath.Should().Be("");

        static DiagnosticInfo MakeInfo(string path, int line, int col, int start, int len)
            => new(
                "ELM999",
                "T",
                "M",
                "C",
                (int)DiagnosticSeverity.Error,
                true,
                path,
                line,
                col,
                ImmutableArray<string>.Empty.AsEquatableArray(),
                start,
                len);

        // Named tree line/column clamping and span boundary checks
        var locColOnly = DiagnosticLocationHelper.RehydrateLocation(MakeInfo("Rehyd.cs", 0, 6, 0, 0), comp, CancellationToken.None);
        locColOnly.IsInSource.Should().BeTrue();
        locColOnly.SourceSpan.Start.Should().Be(6);

        var locLineOnly = DiagnosticLocationHelper.RehydrateLocation(MakeInfo("Rehyd.cs", 1, 0, 0, 0), comp, CancellationToken.None);
        locLineOnly.IsInSource.Should().BeTrue();
        locLineOnly.SourceSpan.Start.Should().Be(16);

        var locNonZeroLen = DiagnosticLocationHelper.RehydrateLocation(MakeInfo("Rehyd.cs", 1, 3, 0, 5), comp, CancellationToken.None);
        locNonZeroLen.IsInSource.Should().BeTrue();
        locNonZeroLen.SourceSpan.Should().Be(new TextSpan(0, 5));

        var locClampedCol = DiagnosticLocationHelper.RehydrateLocation(MakeInfo("Rehyd.cs", 1, 500, 0, 0), comp, CancellationToken.None);
        locClampedCol.IsInSource.Should().BeTrue();
        locClampedCol.SourceSpan.Start.Should().Be(26);

        var locOutOfBounds = DiagnosticLocationHelper.RehydrateLocation(MakeInfo("Rehyd.cs", 0, 0, 0, 999), comp, CancellationToken.None);
        locOutOfBounds.IsInSource.Should().BeFalse();

        // Unnamed tree matching: (0,0,0,0) must NOT match, while any single > 0 field MUST match the single unnamed tree
        DiagnosticLocationHelper.RehydrateLocation(MakeInfo("", 0, 0, 0, 0), comp, CancellationToken.None)
            .IsInSource.Should().BeFalse();
        DiagnosticLocationHelper.RehydrateLocation(MakeInfo("", 0, 0, 2, 0), comp, CancellationToken.None)
            .SourceTree.Should().BeSameAs(unnamedTree);
        DiagnosticLocationHelper.RehydrateLocation(MakeInfo("", 0, 0, 0, 2), comp, CancellationToken.None)
            .SourceTree.Should().BeSameAs(unnamedTree);
        DiagnosticLocationHelper.RehydrateLocation(MakeInfo("", 1, 0, 0, 0), comp, CancellationToken.None)
            .SourceTree.Should().BeSameAs(unnamedTree);
        DiagnosticLocationHelper.RehydrateLocation(MakeInfo("", 0, 2, 0, 0), comp, CancellationToken.None)
            .SourceTree.Should().BeSameAs(unnamedTree);

        // AssemblyAttributeExtractor.TryExtractDiAttribute: cancellation, named args + ELM028 message, invalid ctor fallback, misplaced attribute
        const string diAttrCode = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration(MethodName = ""AddCustom"", ClassName = ""CustomExt"", Lifetime = 2, IsPublic = false)]
[assembly: GenerateMapperRegistration(123)]

public enum SrcE { A = 1 }
public enum DstE { B = 2 }

[GenerateMapperRegistration]
public sealed class MisplacedHolder
{
    [System.Obsolete]
    [MapEnumValue((SrcE)999, DstE.B)]
    [MapEnumValue(SrcE.A, (DstE)999)]
    [MapEnumValue(SrcE.A, DstE.B)]
    public void Demo() { }
}
";
        var compDi = CreateCompilation(diAttrCode, filePath: "DiExtract.cs");
        var treeDi = compDi.SyntaxTrees.Single();
        var modelDi = compDi.GetSemanticModel(treeDi);
        var attrLists = treeDi.GetRoot()
            .DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.AttributeListSyntax>()
            .ToList();

        using var preCanceled = new CancellationTokenSource();
        preCanceled.Cancel();
        Action actCanceled = () => AssemblyAttributeExtractor.TryExtractDiAttribute(attrLists[0], modelDi, preCanceled.Token);
        actCanceled.Should().Throw<OperationCanceledException>();

        var validDi = AssemblyAttributeExtractor.TryExtractDiAttribute(attrLists[0], modelDi, CancellationToken.None);
        validDi.Should().NotBeNull();
        validDi!.MethodName.Should().Be("AddCustom");
        validDi.ClassName.Should().Be("CustomExt");
        validDi.Lifetime.Should().Be(2);
        validDi.IsPublic.Should().BeFalse();
        validDi.MissingServiceCollectionDiagnostic!.Args[0].Should().Contain("Microsoft.Extensions.DependencyInjection.Abstractions");

        var badCtorDi = AssemblyAttributeExtractor.TryExtractDiAttribute(attrLists[1], modelDi, CancellationToken.None);
        badCtorDi.Should().NotBeNull();
        badCtorDi!.HasAttribute.Should().BeTrue();

        const string noAsmAttrCode = @"
using EricksonLopez.Mapper;
[GenerateMapperRegistration]
public sealed class OnlyClassAttr { }
";
        var compNoAsm = CreateCompilation(noAsmAttrCode);
        var treeNoAsm = compNoAsm.SyntaxTrees.Single();
        var listNoAsm = treeNoAsm.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.AttributeListSyntax>().Single();
        var misplaced = AssemblyAttributeExtractor.TryExtractDiAttribute(listNoAsm, compNoAsm.GetSemanticModel(treeNoAsm), CancellationToken.None);
        misplaced.Should().NotBeNull();
        misplaced!.MethodName.Should().BeNull();

        // EnumAttributeHelper.ParseMapEnumValue: <2 args ignored, one-sided invalid numeric ignored, valid pair recorded
        var demoAttrs = compDi.GetTypeByMetadataName("MisplacedHolder")!.GetMembers("Demo").Single().GetAttributes();
        var enumDict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in demoAttrs)
        {
            EnumAttributeHelper.ParseMapEnumValue(a, enumDict);
        }

        enumDict.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, string>("A", "B"));
    }

    [Fact]
    public void MethodAttributeParserSignatureCollectorAndValidator_WhenInvalidDuplicateOrSpecialSignaturesProvided_EmitExactDiagnosticsFast()
    {
        // AttributeValidator.IsValidExpression: parenthesized non-throw vs bare throw vs parenthesized throw
        AttributeValidator.IsValidExpression("(1 + 2) * 3").Should().BeTrue();
        AttributeValidator.IsValidExpression("throw new System.Exception()").Should().BeFalse();
        AttributeValidator.IsValidExpression("x ?? (throw new System.Exception())").Should().BeFalse();

        const string code = @"
#nullable enable
using System;
using EricksonLopez.Mapper;

namespace FastAttrSigNs;

public sealed class FakeZeroArgAttrs
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MapNullFallbackAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MapValueAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class UseConverterAttribute : Attribute { }
}

public interface IDiamA { int Dup { get; } }
public interface IDiamB { string Dup { get; } }
public interface IDiamondSrc : IDiamA, IDiamB { int Id { get; } }

public sealed class Src { public int Id { get; set; } public string Name { get; set; } = """"; }
public sealed class Dst { public int Id { get; set; } public string Name { get; set; } = """"; }
public sealed class CtorOnlyDst
{
    public int Id { get; }
    public CtorOnlyDst(int id, string secretParam) { Id = id; }
}

public sealed class GoodConv : IConverter<Src, Dst>
{
    public Dst Convert(Src source) => new Dst { Id = source.Id, Name = source.Name };
}

public class PlainUnattributedClass { }

public partial class SignatureHostMapper
{
    public GoodConv WriteOnlyConv { set { } }
    public int BadTypeField = 0;

    public abstract Dst AbstractNonPartial(Src s);
    public partial T GenImpl<T>(T x);
    public partial void VoidImpl(Src s);
    public partial Dst TwoArgImpl(Src a, Src b);

    public partial void TwoParamVoid(Src a, Dst b);
    public partial Dst TwoParamNonVoid(Src a, Src b);
    public partial void OneParamVoid(Src a);
    public partial T UnimplGeneric<T>(T x);
    public partial int MapNullableInt(int? x);

    [MapFactory(null!)]
    [MapIgnore(""Id"")]
    [MapProperty(""Id"", ""Id"")]
    [MapNullFallback(""Name"", null!)]
    [MapValue(""Name"", null!)]
    [UseConverter((string)null!)]
    public partial Dst BadNullAttrs(Src s);

    [MapNullFallback(""Name"", ""\""a\"""")]
    [MapNullFallback(""Name"", ""\""b\"""")]
    [MapValue(""Name"", ""\""x\"""")]
    [MapValue(""Name"", ""\""y\"""")]
    [FakeZeroArgAttrs.MapNullFallback]
    [FakeZeroArgAttrs.MapValue]
    [FakeZeroArgAttrs.UseConverter]
    public partial Dst DuplicateAttrs(Src s);

    [MapIgnore(""Name"")]
    [MapIgnoreSource(""Name"")]
    public partial Dst ValidMultiPropIgnore(Src s);

    [MapIgnore(""secretParam"")]
    public partial CtorOnlyDst ValidCtorParamIgnore(Src s);

    [MapIgnoreSource(""Dup"")]
    public partial Dst ValidDiamondSourceIgnore(IDiamondSrc s);
}

public partial class SignatureHostMapper
{
    public partial T GenImpl<T>(T x) => x;
    public partial void VoidImpl(Src s) { }
    public partial Dst TwoArgImpl(Src a, Src b) => new Dst();
}

public interface IInterfaceWithPropertyMapper
{
    int SomeProp { get; set; }
    Dst MapValid(Src s);
}
";
        var comp = CreateCompilation(code);
        var host = comp.GetTypeByMetadataName("FastAttrSigNs.SignatureHostMapper")!;
        var srcType = comp.GetTypeByMetadataName("FastAttrSigNs.Src")!;
        var dstType = comp.GetTypeByMetadataName("FastAttrSigNs.Dst")!;
        var badNullMethod = host.GetMembers("BadNullAttrs").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var firstAttr = badNullMethod.GetAttributes()[0];

        // TryValidateConverterField: null -> ELM026("", ""), missing/write-only -> ELM026, incompatible field -> ELM013
        var dFieldNull = new List<DiagnosticInfo>();
        AttributeValidator.TryValidateConverterField(host, null, srcType, dstType, firstAttr, badNullMethod, comp, dFieldNull, out string? fieldOutNull)
            .Should().BeFalse();
        fieldOutNull.Should().BeNull();
        dFieldNull.Should().ContainSingle(d => d.Id == "ELM026" && d.Args[0] == "UseConverter" && d.Args[1] == string.Empty);

        var dFieldMissing = new List<DiagnosticInfo>();
        AttributeValidator.TryValidateConverterField(host, "_missing", srcType, dstType, firstAttr, badNullMethod, comp, dFieldMissing, out _)
            .Should().BeFalse();
        dFieldMissing.Should().ContainSingle(d => d.Id == "ELM026" && d.Args[0] == "UseConverter" && d.Args[1] == "_missing");

        var dWriteOnly = new List<DiagnosticInfo>();
        AttributeValidator.TryValidateConverterField(host, "WriteOnlyConv", srcType, dstType, firstAttr, badNullMethod, comp, dWriteOnly, out _)
            .Should().BeFalse();
        dWriteOnly.Should().ContainSingle(d => d.Id == "ELM026" && d.Args[0] == "UseConverter" && d.Args[1] == "WriteOnlyConv");

        var dBadTypeField = new List<DiagnosticInfo>();
        AttributeValidator.TryValidateConverterField(host, "BadTypeField", srcType, dstType, firstAttr, badNullMethod, comp, dBadTypeField, out _)
            .Should().BeFalse();
        dBadTypeField.Should().ContainSingle(d => d.Id == "ELM013");

        // MethodAttributeParser: null/invalid MapFactory, contradictory MapIgnore+MapProperty, null/duplicate MapNullFallback & MapValue, 0-arg attributes
        var dBadNull = new List<DiagnosticInfo>();
        var parsedBad = MethodAttributeParser.Parse(host, badNullMethod, srcType, dstType, new List<IMethodSymbol>(), comp, 0, false, dBadNull);
        parsedBad.HasInvalidAttribute.Should().BeTrue();
        parsedBad.NullFallbacks.Should().BeEmpty();
        parsedBad.MapValues.Should().BeEmpty();
        dBadNull.Should().Contain(d => d.Id == "ELM026" && d.Args[0] == "MapFactory" && d.Args[1] == string.Empty);
        dBadNull.Should().Contain(d => d.Id == "ELM026" && d.Args[0] == "MapNullFallback" && d.Args[1] == string.Empty);
        dBadNull.Should().Contain(d => d.Id == "ELM026" && d.Args[0] == "MapValue" && d.Args[1] == string.Empty);
        dBadNull.Should().Contain(d => d.Id == "ELM029" && d.Args[0].Contains("Contradictory [MapIgnore(\"Id\")]"));

        var dupMethod = host.GetMembers("DuplicateAttrs").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var dDup = new List<DiagnosticInfo>();
        var parsedDup = MethodAttributeParser.Parse(host, dupMethod, srcType, dstType, new List<IMethodSymbol>(), comp, 0, false, dDup);
        parsedDup.HasInvalidAttribute.Should().BeFalse();
        dDup.Should().Contain(d => d.Id == "ELM029" && d.Args[0] == "Duplicate [MapNullFallback] targeting destination member 'Name'.");
        dDup.Should().Contain(d => d.Id == "ELM029" && d.Args[0] == "Duplicate [MapValue] targeting destination member 'Name'.");

        // ValidateUnknownIgnores: multi-prop target/source, ctor-only param (selected vs null), diamond interface non-dotted source ignore
        var multiMethod = host.GetMembers("ValidMultiPropIgnore").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var dMultiIgn = new List<DiagnosticInfo>();
        var pMulti = MethodAttributeParser.Parse(host, multiMethod, srcType, dstType, new List<IMethodSymbol>(), comp, 0, false, dMultiIgn);
        AttributeValidator.ValidateUnknownIgnores(
            multiMethod,
            srcType,
            MemberResolutionEngine.GetAllProperties(srcType),
            MemberResolutionEngine.GetAllProperties(dstType),
            null,
            pMulti.MapIgnoreAttributes,
            pMulti.MapIgnoreSourceAttributes,
            dMultiIgn);
        dMultiIgn.Should().BeEmpty();

        var ctorOnlyType = comp.GetTypeByMetadataName("FastAttrSigNs.CtorOnlyDst")!;
        var ctorIgnoreMethod = host.GetMembers("ValidCtorParamIgnore").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var pCtorIgn = MethodAttributeParser.Parse(host, ctorIgnoreMethod, srcType, ctorOnlyType, new List<IMethodSymbol>(), comp, 0, false, new List<DiagnosticInfo>());
        var dWithCtor = new List<DiagnosticInfo>();
        AttributeValidator.ValidateUnknownIgnores(
            ctorIgnoreMethod,
            srcType,
            MemberResolutionEngine.GetAllProperties(srcType),
            MemberResolutionEngine.GetAllProperties(ctorOnlyType),
            ctorOnlyType.InstanceConstructors.Single(),
            pCtorIgn.MapIgnoreAttributes,
            pCtorIgn.MapIgnoreSourceAttributes,
            dWithCtor);
        dWithCtor.Should().BeEmpty();

        var dWithoutCtor = new List<DiagnosticInfo>();
        AttributeValidator.ValidateUnknownIgnores(
            ctorIgnoreMethod,
            srcType,
            MemberResolutionEngine.GetAllProperties(srcType),
            MemberResolutionEngine.GetAllProperties(ctorOnlyType),
            null,
            pCtorIgn.MapIgnoreAttributes,
            pCtorIgn.MapIgnoreSourceAttributes,
            dWithoutCtor);
        dWithoutCtor.Should().ContainSingle(d => d.Id == "ELM029");

        var diamType = comp.GetTypeByMetadataName("FastAttrSigNs.IDiamondSrc")!;
        var diamMethod = host.GetMembers("ValidDiamondSourceIgnore").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var pDiam = MethodAttributeParser.Parse(host, diamMethod, diamType, dstType, new List<IMethodSymbol>(), comp, 0, false, new List<DiagnosticInfo>());
        var dDiamIgn = new List<DiagnosticInfo>();
        AttributeValidator.ValidateUnknownIgnores(
            diamMethod,
            diamType,
            MemberResolutionEngine.GetAllProperties(diamType),
            MemberResolutionEngine.GetAllProperties(dstType),
            null,
            pDiam.MapIgnoreAttributes,
            pDiam.MapIgnoreSourceAttributes,
            dDiamIgn);
        dDiamIgn.Should().BeEmpty();

        // MethodSignatureCollector: ExtractClassSettings on unattributed class, CollectCandidateMethods, ExtractDirectConversionMethod
        MethodSignatureCollector.ExtractClassSettings(
            comp.GetTypeByMetadataName("FastAttrSigNs.PlainUnattributedClass")!,
            new AssemblyDefaults(true, 1, true),
            out bool strictOut,
            out int enumStratOut,
            out bool ignoreCaseOut);
        strictOut.Should().BeTrue();
        enumStratOut.Should().Be(1);
        ignoreCaseOut.Should().BeTrue();

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Action actSigCancel = () => MethodSignatureCollector.CollectCandidateMethods(host, false, new List<DiagnosticInfo>(), cts.Token);
        actSigCancel.Should().Throw<OperationCanceledException>();

        var dSig = new List<DiagnosticInfo>();
        var candidates = MethodSignatureCollector.CollectCandidateMethods(host, false, dSig, CancellationToken.None);
        candidates.Select(m => m.Name).Should().NotContain(new[] { "AbstractNonPartial", "GenImpl", "VoidImpl", "TwoArgImpl" });
        dSig.Should().Contain(d => d.Id == "ELM028" && d.Args[0].Contains("Two-parameter void update mapping method 'TwoParamVoid'"));
        dSig.Should().Contain(d => d.Id == "ELM028" && d.Args[0].Contains("Mapping method 'TwoParamNonVoid' must have exactly one parameter"));
        dSig.Should().Contain(d => d.Id == "ELM028" && d.Args[0].Contains("Mapping method 'OneParamVoid' must have exactly one parameter"));
        dSig.Should().Contain(d => d.Id == "ELM028" && d.Args[0].Contains("Generic mapping method 'UnimplGeneric'"));

        var ifaceMapper = comp.GetTypeByMetadataName("FastAttrSigNs.IInterfaceWithPropertyMapper")!;
        var dIface = new List<DiagnosticInfo>();
        MethodSignatureCollector.CollectCandidateMethods(ifaceMapper, true, dIface, CancellationToken.None)
            .Select(m => m.Name).Should().Equal("MapValid");
        dIface.Should().BeEmpty();

        var nullIntMethod = host.GetMembers("MapNullableInt").OfType<IMethodSymbol>().First(m => m.IsPartialDefinition);
        var dDirect = new List<DiagnosticInfo>();
        var pDirect = MethodAttributeParser.Parse(host, nullIntMethod, nullIntMethod.Parameters[0].Type, nullIntMethod.ReturnType, candidates, comp, 0, false, dDirect);
        var directMapping = MethodSignatureCollector.ExtractDirectConversionMethod(
            host,
            nullIntMethod,
            nullIntMethod.Parameters[0].Type,
            nullIntMethod.ReturnType,
            candidates,
            comp,
            pDirect,
            true,
            "public",
            "x",
            dDirect);
        dDirect.Should().ContainSingle(d => d.Id == "ELM004");
        directMapping.Should().NotBeNull();
        directMapping!.Members.Single().TargetName.Should().Be("");
        directMapping.Members.Single().SourceName.Should().Be("");
    }

    [Fact]
    public void ConstructionFactoryMapperMemberAndParameterResolvers_WhenEdgeCasesEvaluated_EnforceExactDiagnosticsAndModelsFast()
    {
        const string code = @"
#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace FakeAttrNs
{
    public sealed class SetsRequiredMembersAttribute : Attribute { }
}

namespace FastResolversNs
{
    public sealed class Child { public int Count { get; set; } }
    public sealed class Src
    {
        public int Id { get; set; }
        public Child? MaybeChild { get; set; }
        public string BadDate { get; set; } = """";
    }

    public abstract class AbstractWithCtorDst
    {
        public int Id { get; set; }
        protected AbstractWithCtorDst() { }
    }

    public sealed class PrivateCtorDst
    {
        public int Id { get; set; }
        private PrivateCtorDst() { }
    }

    public sealed class AmbigCtorDst
    {
        public AmbigCtorDst(int id) { }
        public AmbigCtorDst(string badDate) { }
    }

    public sealed class SpoofedSetsReqDst
    {
        public required int Id { get; init; }
        public required string UnmappedReq { get; init; }
        public required int UnmappedReqField;

        [FakeAttrNs.SetsRequiredMembers]
        [SuppressMessage(""Cat"", ""Id"")]
        public SpoofedSetsReqDst(int id) { Id = id; }
    }

    public sealed class FactoryWithExtraPropDst
    {
        public int Id { get; set; }
        public int ExtraId { get; set; }
        public static FactoryWithExtraPropDst Create(int id, Guid unmapped) => new() { Id = id };
        public static FactoryWithExtraPropDst Create(int id) => new() { Id = id };
    }

    public sealed class AllFailFactoryDst
    {
        public static AllFailFactoryDst Create(Guid a) => new();
        public static AllFailFactoryDst Create(TimeSpan b) => new();
    }

    public class BaseCaseDup { public int id { get; set; } }
    public sealed class DerivedCaseDup : BaseCaseDup
    {
        public new int Id { get; set; }
        public int PrivSet { get; private set; }
    }

    public sealed class SimpleDst { public int Id { get; set; } public int Count { get; set; } }
    public sealed record RecDst { public int Id { get; set; } }

    public sealed class OptParamDst
    {
        public OptParamDst(int skippedOpt = 1, int id = 0) { }
    }

    public sealed class BadParamDst
    {
        public BadParamDst(DateTime badDate) { }
    }

    public sealed class CountParamDst
    {
        public CountParamDst(int count) { }
    }

    [Mapper]
    public partial class OpenGenMapper<T>
    {
        public partial SimpleDst Map(Src s);
    }

    [Mapper, EnumMappingStrategy(EnumMappingStrategy.ByName)]
    public partial class SplitDupMapper
    {
        public partial RecDst MapRec(Src s);
    }

    public partial class SplitDupMapper
    {
    }

    [Mapper(StrictMapping = true)]
    public partial class StrictEdgeMapper
    {
        [MapFactory(null!)]
        public partial SimpleDst MapInvalidAttrSkipped(Src s);

        [MapFactory(""NoSuchFactory"")]
        public partial SimpleDst MapMissingFactory(Src s);

        public partial AbstractWithCtorDst MapAbstract(Src s);

        [MapIgnore(""UnknownGhostProp"")]
        public partial PrivateCtorDst MapPrivateCtor(Src s);
        public partial AmbigCtorDst MapAmbigCtor(Src s);
        public partial SpoofedSetsReqDst MapSpoofedSetsReq(Src s);
        public partial DerivedCaseDup MapCaseDup(Src s);

        [MapIgnoreSource(""Id"")]
        public partial SimpleDst MapStrictIgnoredProp(Src s);

        [MapProperty("".Id"", ""Id"")]
        public partial SimpleDst MapLeadingDotProp(Src s);

        [MapProperty(""MaybeChild.Count"", ""Count"")]
        public partial SimpleDst MapNullableDottedProp(Src s);

        [MapIgnoreSource(""Id"")]
        public partial CountParamDst MapStrictIgnoredParam(Src s);

        [MapProperty("".Id"", ""count"")]
        public partial CountParamDst MapLeadingDotParam(Src s);

        [MapProperty(""MaybeChild.Count"", ""count"")]
        public partial CountParamDst MapNullableDottedParam(Src s);

        [MapIgnore(""skippedOpt"")]
        public partial OptParamDst MapSkippedOptParam(Src s);

        public partial BadParamDst MapBadParam(Src s);
    }

    [Mapper(StrictMapping = false)]
    public partial class NonStrictErrorMapper
    {
        [MapFactory(""Create"")]
        public partial AllFailFactoryDst MapAllFailFactory(Src s);
    }

    [Mapper(StrictMapping = false)]
    public partial class NonStrictFactoryMapper
    {
        [MapFactory(""Create"")]
        [MapProperty(""Id"", ""ExtraId"")]
        public partial FactoryWithExtraPropDst MapFactoryExtra(Src s);

        [MapIgnoreSource(""skippedOpt"")]
        public partial OptParamDst MapIgnoredSrcOptParam(Src s);
    }
}
";
        var (diags, generated, _) = GeneratorTestHelper.RunGenerator(code, verifyEmittedCodeCompiles: false);

        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("Open generic mapper type 'FastResolversNs.OpenGenMapper<T>' is not supported."));
        diags.Should().Contain(d => d.Id == "ELM017" && d.GetMessage().Contains("NoSuchFactory"));
        diags.Should().Contain(d => d.Id == "ELM017" && d.GetMessage().Contains("AllFailFactoryDst"));
        diags.Should().Contain(d => d.Id == "ELM002" && d.GetMessage().Contains("AbstractWithCtorDst"));
        diags.Should().Contain(d => d.Id == "ELM002" && d.GetMessage().Contains("PrivateCtorDst"));
        diags.Should().Contain(d => d.Id == "ELM007" && d.GetMessage().Contains("AmbigCtorDst"));
        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("Required destination member 'UnmappedReq' on 'FastResolversNs.SpoofedSetsReqDst' is unmapped and cannot be omitted."));
        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("Required destination field 'UnmappedReqField' on 'FastResolversNs.SpoofedSetsReqDst' cannot be mapped."));
        diags.Should().Contain(d => d.Id == "ELM004");
        diags.Should().Contain(d => d.Id == "ELM027");
        diags.Should().Contain(d => d.Id == "ELM001");
        diags.Should().NotContain(d => d.GetMessage().Contains("UnknownGhostProp"));

        // SplitDupMapper emitted once without EqualityContract and without MapInvalidAttrSkipped; FactoryWithExtraPropDst keeps ExtraId; OptParamDst uses named arg "id: s.Id"
        generated.Should().Contain("MapRec(");
        generated.Should().NotContain("MapInvalidAttrSkipped(");
        generated.Should().Contain("FactoryWithExtraPropDst.Create(s.Id)");
        generated.Should().Contain("new global::FastResolversNs.OptParamDst(id: s.Id)");

        // Duplicate [Mapper] across split partial declarations in raw CSharpGeneratorDriver deduplicates cleanly (MapperExtractor L21-28)
        const string dupPartialAttrCode = @"
using EricksonLopez.Mapper;
namespace DupSplitNs;
public sealed class S { public int Id { get; set; } }
public sealed class D { public int Id { get; set; } }
[Mapper] public partial class DupSplitMapper { public partial D Map(S s); }
[Mapper] public partial class DupSplitMapper { }
";
        var dupDriver = CSharpGeneratorDriver.Create(new MapperGenerator()).RunGenerators(CreateCompilation(dupPartialAttrCode));
        dupDriver.GetRunResult().GeneratedTrees.Should().ContainSingle();

        // Direct resolver assertions for bool return values & unnamed parameter fallback ("source") in MapperExtractor
        var comp = CreateCompilation(code);
        var strictMapper = comp.GetTypeByMetadataName("FastResolversNs.StrictEdgeMapper")!;
        var nonStrictMapper = comp.GetTypeByMetadataName("FastResolversNs.NonStrictFactoryMapper")!;

        static MethodMappingContext BuildCtx(Compilation c, INamedTypeSymbol mapper, string methodName, bool strict)
        {
            var m = mapper.GetMembers(methodName).OfType<IMethodSymbol>().First(x => x.IsPartialDefinition);
            var d = new List<DiagnosticInfo>();
            var all = new List<IMethodSymbol> { m };
            var attrs = MethodAttributeParser.Parse(mapper, m, m.Parameters[0].Type, m.ReturnType, all, c, 0, false, d);
            var unwrappedSrc = SymbolTypeHelpers.UnwrapNullable(m.Parameters[0].Type);
            var unwrappedDst = SymbolTypeHelpers.UnwrapNullable(m.ReturnType);
            return new MethodMappingContext(
                mapper,
                m,
                c,
                all,
                m.Parameters[0].Type,
                m.ReturnType,
                unwrappedSrc,
                unwrappedDst,
                "s",
                MemberResolutionEngine.GetAllProperties(unwrappedSrc),
                attrs.CustomMappings,
                attrs.IgnoredDestinations,
                attrs.IgnoredSources,
                attrs.NullFallbacks,
                attrs.MapValues,
                attrs.ExplicitEnumValues,
                strict,
                attrs.EnumStrategy,
                attrs.EnumIgnoreCase,
                d);
        }

        foreach (string failCtorMethod in new[] { "MapMissingFactory", "MapAbstract", "MapPrivateCtor", "MapAmbigCtor" })
        {
            var ctx = BuildCtx(comp, strictMapper, failCtorMethod, true);
            var allProps = MemberResolutionEngine.GetAllProperties(ctx.UnwrappedTarget);
            var mutableProps = allProps.ToList();
            ConstructionResolver.TryResolveConstruction(ctx, allProps, ref mutableProps, out _, out _, out bool hasSetsReq)
                .Should().BeFalse();
            hasSetsReq.Should().BeFalse();
        }

        var nonStrictErrorMapper = comp.GetTypeByMetadataName("FastResolversNs.NonStrictErrorMapper")!;
        var ctxFailFact = BuildCtx(comp, nonStrictErrorMapper, "MapAllFailFactory", false);
        var failFactProps = MemberResolutionEngine.GetAllProperties(ctxFailFact.UnwrappedTarget);
        ConstructionResolver.TryResolveConstruction(ctxFailFact, failFactProps.ToList(), ref failFactProps, out _, out _, out _)
            .Should().BeFalse();

        var ctxExtraFact = BuildCtx(comp, nonStrictMapper, "MapFactoryExtra", false);
        var extraProps = MemberResolutionEngine.GetAllProperties(ctxExtraFact.UnwrappedTarget);
        ConstructionResolver.TryResolveConstruction(ctxExtraFact, extraProps.ToList(), ref extraProps, out _, out _, out _)
            .Should().BeTrue();
        extraProps.Select(p => p.Name).Should().Equal("ExtraId");

        // Direct MemberMappingResolver duplicate target property guard (L32-36 NoCoverage closure: [3351, 3352])
        var ctxDupProp = BuildCtx(comp, strictMapper, "MapCaseDup", true);
        var dupTargetProps = MemberResolutionEngine.GetAllProperties(ctxDupProp.UnwrappedTarget);
        var dupIdProp = dupTargetProps.First(p => string.Equals(p.Name, "Id", StringComparison.OrdinalIgnoreCase));
        var resolvedDupMembers = MemberMappingResolver.ResolveMembers(
            ctxDupProp,
            new List<IPropertySymbol> { dupIdProp, dupIdProp },
            new List<IPropertySymbol> { dupIdProp, dupIdProp },
            isFactoryConstruction: false,
            ctorSatisfiesRequired: false);
        resolvedDupMembers.Should().ContainSingle();
        ctxDupProp.Diagnostics.Should().ContainSingle(d => d.Id == "ELM005");

        // ParameterMappingResolver allViable false on non-default ignored/ignored-source/dot/unsupported params
        foreach (string nonViableParamMethod in new[] { "MapStrictIgnoredParam", "MapLeadingDotParam", "MapBadParam" })
        {
            var ctx = BuildCtx(comp, strictMapper, nonViableParamMethod, false);
            var ctor = ((INamedTypeSymbol)ctx.UnwrappedTarget).InstanceConstructors.Single();
            ParameterMappingResolver.ResolveParameters(ctor.Parameters, ctx, new List<DiagnosticInfo>(), out bool viable);
            viable.Should().BeFalse();
        }

        // MapperExtractor.ProcessMapperSymbol with empty parameter name in C# syntax -> falls back to "source" (kills L116 [3291, 3294])
        const string unnamedParamCode = @"
using EricksonLopez.Mapper;
namespace UnnamedParamNs;
[Mapper]
public partial class UnnamedParamMapper
{
    public partial long MapUnnamed(int );
}
";
        var compUnnamed = CreateCompilation(unnamedParamCode);
        var unnamedMapperSym = compUnnamed.GetTypeByMetadataName("UnnamedParamNs.UnnamedParamMapper")!;
        var extractedResult = MapperExtractor.ProcessMapperSymbol(
            unnamedMapperSym,
            compUnnamed,
            new AssemblyDefaults(true, 0, false),
            CancellationToken.None);
        extractedResult.Should().NotBeNull();
        extractedResult!.Mapping.Should().NotBeNull();
        extractedResult.Mapping!.Methods.Single().ParameterName.Should().Be("source");
    }

    [Fact]
    public void ConversionStrategyFactoryAndMemberResolution_WhenRemainingMatrixBranchesEvaluated_KillAllFastAstGaps()
    {
        const string code = @"
#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using EricksonLopez.Mapper;

namespace CustomFlagsNs
{
    public sealed class FlagsAttribute : Attribute { }
}

namespace FastMatrix2Ns
{
    public interface IDomainPrimitive { }
    public interface IStrongId<T> { }
    public interface IUnrelatedTwo<T1, T2> { }
    public interface IDomainPrimitive<TSelf, TValue> { TValue Value { get; } }
    public interface IStrongId<TSelf, TValue> { TValue Value { get; } }

    public readonly struct DomGuidId : IDomainPrimitive<DomGuidId, Guid>
    {
        public Guid Value { get; }
        public DomGuidId(Guid v) { Value = v; }
    }

    public readonly struct StrongIntId : IStrongId<StrongIntId, int>
    {
        public int Value { get; }
        public StrongIntId(int v) { Value = v; }
    }

    public sealed class FakeDomainDecoy : IDomainPrimitive, IStrongId<int>, IUnrelatedTwo<FakeDomainDecoy, int>
    {
        public int Value { get; }
        public FakeDomainDecoy(int v) { Value = v; }
    }

    [ValueObject]
    public sealed class ZeroPropVo { }

    [ValueObject]
    public sealed class TwoPropVo
    {
        public int A { get; }
        public int B { get; }
        public TwoPropVo(int a, int b) { A = a; B = b; }
    }

    [ValueObject]
    public sealed class BadCreateDecoysVo
    {
        public long Value { get; }
        private BadCreateDecoysVo(long v) { Value = v; }
        public BadCreateDecoysVo Create(long v) => new(v);
        public static BadCreateDecoysVo NotCreate(long v) => new(v);
        public static BadCreateDecoysVo Create(long a, long b) => new(a);
        private static BadCreateDecoysVo Create(int v) => new(v);
        public static object Create(string v) => new BadCreateDecoysVo(0);
        public static BadCreateDecoysVo operator +(BadCreateDecoysVo a, long b) => a;
    }

    [ValueObject]
    public readonly struct IntVo
    {
        public int Value { get; }
        public IntVo(int v) { Value = v; }
    }

    [ValueObject]
    public readonly struct LongVo
    {
        public long Value { get; }
        public LongVo(long v) { Value = v; }
    }

    [ValueObject]
    public readonly struct StringVo
    {
        public string Value { get; }
        public StringVo(string v) { Value = v; }
    }

    [ValueObject]
    public readonly struct CreateOnlyIntVo
    {
        public int Value { get; }
        private CreateOnlyIntVo(int v) { Value = v; }
        public static CreateOnlyIntVo Create(int v) => new(v);
    }

    [ValueObject]
    public sealed class NullableListVo
    {
        public List<int>? Value { get; }
        public NullableListVo(List<int>? v) { Value = v; }
    }

    [Flags] public enum CompUlongSrcFlags : ulong { A = 1UL, B = 2UL, AB = 3UL }
    [Flags] public enum CompUlongDstFlags : ulong { A = 1UL, B = 2UL, AB = 3UL }
    public enum PlainSrcSameEnum { A = 1, B = 2 }
    public enum PlainDstEnum { A = 1, B = 2 }
    public enum ExtraSrcEnum { A = 1, B = 2, C = 3 }

    [CustomFlagsNs.Flags]
    [Obsolete]
    public enum FakeFlagsEnum { Alpha = 1, Beta = 2 }

    public struct ChildSrc { public int Id { get; set; } }
    public struct ChildDst { public int Id { get; set; } }

    public interface IBaseStaticIdx
    {
        static int StaticProp => 1;
        int this[int i] { get; }
        int RealProp { get; }
    }
    public interface IDerivedStaticIdx : IBaseStaticIdx { }

    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class TwoArgDecoyAttribute : Attribute
    {
        public TwoArgDecoyAttribute(string a, string b) { }
    }

    public sealed class Holder
    {
        public List<string?> NullRefList { get; set; } = new();
        public List<int?> NullValList { get; set; } = new();
        public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
        public IImmutableDictionary<string, int> IImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
        public Dictionary<string, long> MutDict { get; set; } = new();
        public IntVo NonNullIntVo { get; set; }
        public IntVo? NullIntVo { get; set; }
        public LongVo NonNullLongVo { get; set; }
        public StringVo NonNullStringVo { get; set; }
        public CreateOnlyIntVo NonNullCreateVo { get; set; }
        public NullableListVo NonNullListVo { get; set; } = new(null);
        public List<int>? NullIntList { get; set; }
        public int? NullInt { get; set; }
        public long? NullLong { get; set; }
        public ChildSrc NonNullChildSrc { get; set; }
        public ChildDst NonNullChildDst { get; set; }
        public ChildDst? NullChildDst { get; set; }

        public ChildDst? MapLoose(ChildSrc? s) => null;
        public ChildDst MapExact(ChildSrc s) => default;

        [TwoArgDecoy(""Missing.Leaf"", ""TargetDst"")]
        [MapProperty(""Other.Path"", ""OtherDst"")]
        [MapProperty(""Missing.Leaf"", ""TargetDst"")]
        public ChildDst MapWithLocatedAttr(ChildSrc s) => new();
    }
}
";
        var comp = CreateCompilation(code, filePath: "FastMatrix2.cs");
        var holder = comp.GetTypeByMetadataName("FastMatrix2Ns.Holder")!;
        var loc = holder.Locations[0];
        var emptyMethods = new List<IMethodSymbol>();
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var longType = comp.GetSpecialType(SpecialType.System_Int64);
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var guidType = comp.GetTypeByMetadataName("System.Guid")!;
        var dtType = comp.GetTypeByMetadataName("System.DateTime")!;

        // Nullable-to-nullable element lists emit 0 ELM004
        foreach (string listProp in new[] { "NullRefList", "NullValList" })
        {
            var d = new List<DiagnosticInfo>();
            var t = GetPropertyType(holder, listProp);
            var listCopy = comp.GetTypeByMetadataName("System.Collections.Generic.IEnumerable`1")!.Construct(((INamedTypeSymbol)t).TypeArguments[0]);
            ConversionStrategyFactory.GetConversionStrategy(listCopy, t, emptyMethods, d, loc, listProp, true);
            d.Should().NotContain(x => x.Id == "ELM004");
        }

        // IDomainPrimitive<,> & IStrongId<,> valid vs decoy interfaces, plus 0-prop / 2-prop / bad-Create VOs
        ConversionStrategyFactory.GetConversionStrategy(guidType, comp.GetTypeByMetadataName("FastMatrix2Ns.DomGuidId")!, emptyMethods, new List<DiagnosticInfo>(), loc, "DG", true, compilation: comp, mapperSymbol: holder)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
        ConversionStrategyFactory.GetConversionStrategy(intType, comp.GetTypeByMetadataName("FastMatrix2Ns.StrongIntId")!, emptyMethods, new List<DiagnosticInfo>(), loc, "SI", true, compilation: comp, mapperSymbol: holder)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
        foreach (string badVo in new[] { "FastMatrix2Ns.FakeDomainDecoy", "FastMatrix2Ns.ZeroPropVo", "FastMatrix2Ns.TwoPropVo" })
        {
            ConversionStrategyFactory.GetConversionStrategy(intType, comp.GetTypeByMetadataName(badVo)!, emptyMethods, new List<DiagnosticInfo>(), loc, badVo, true, compilation: comp, mapperSymbol: holder)
                .Should().BeOfType<ConversionStrategy.Unsupported>();
        }

        var badCreateVo = comp.GetTypeByMetadataName("FastMatrix2Ns.BadCreateDecoysVo")!;
        var dBadVoLoc = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(longType, badCreateVo, emptyMethods, dBadVoLoc, loc, "BC1", true, compilation: comp, mapperSymbol: holder)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        dBadVoLoc.Should().ContainSingle(d => d.Id == "ELM002" && d.FilePath == "FastMatrix2.cs");

        var dBadVoNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(intType, badCreateVo, emptyMethods, dBadVoNone, Location.None, "BC2", true, compilation: comp, mapperSymbol: holder)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        dBadVoNone.Should().ContainSingle(d => d.Id == "ELM002" && d.FilePath == "");

        // ImmutableDictionary & IImmutableDictionary -> mutable Dictionary
        foreach (string dictProp in new[] { "ImmDict", "IImmDict" })
        {
            ConversionStrategyFactory.GetConversionStrategy(GetPropertyType(holder, dictProp), GetPropertyType(holder, "MutDict"), emptyMethods, new List<DiagnosticInfo>(), loc, dictProp, true)
                .Should().BeOfType<ConversionStrategy.DictionaryMapping>();
        }

        // TargetNullableType non-null vs null across Builtin, Narrowing Cast, VO wrap/unwrap (direct & inner & NullableListVo clone), and MapMethodInvocation exact-first
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(strType, guidType, emptyMethods, new List<DiagnosticInfo>(), loc, "IS", true))
            .TargetNullableType.Should().BeNull();
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(longType, intType, emptyMethods, new List<DiagnosticInfo>(), Location.None, "EC1", false))
            .TargetNullableType.Should().BeNull();
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(longType, GetPropertyType(holder, "NullInt"), emptyMethods, new List<DiagnosticInfo>(), Location.None, "EC2", false))
            .TargetNullableType.Should().EndWith("?");

        var intVo = GetPropertyType(holder, "NonNullIntVo");
        var nullIntVo = GetPropertyType(holder, "NullIntVo");
        var createVo = GetPropertyType(holder, "NonNullCreateVo");
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(GetPropertyType(holder, "NullInt"), intVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VW1", false, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().BeNull();
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(intType, nullIntVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VW2", true, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().Be("global::FastMatrix2Ns.IntVo?");
        var createDirect = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(intType, createVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VWC", true, compilation: comp, mapperSymbol: holder);
        createDirect.ValuePropertyName.Should().Be("Create");
        createDirect.TargetNullableType.Should().BeNull();
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(longType, intVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VWI1", false, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().BeNull();
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(longType, nullIntVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VWI2", false, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().Be("global::FastMatrix2Ns.IntVo?");
        var createInner = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(longType, createVo, emptyMethods, new List<DiagnosticInfo>(), loc, "VWIC", false, compilation: comp, mapperSymbol: holder);
        createInner.Kind.Should().Be(3);
        createInner.TargetNullableType.Should().BeNull();

        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(nullIntVo, intType, emptyMethods, new List<DiagnosticInfo>(), loc, "VU1", false, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().BeNull();
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(intVo, GetPropertyType(holder, "NullInt"), emptyMethods, new List<DiagnosticInfo>(), loc, "VU2", true, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().EndWith("?");
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(GetPropertyType(holder, "NonNullListVo"), GetPropertyType(holder, "NullIntList"), emptyMethods, new List<DiagnosticInfo>(), loc, "VUL", true, compilation: comp, mapperSymbol: holder))
            .InnerStrategy.Should().BeOfType<ConversionStrategy.EnumerableMapping>();

        var dUnwrapNarrow = new List<DiagnosticInfo>();
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(GetPropertyType(holder, "NonNullLongVo"), intType, emptyMethods, dUnwrapNarrow, loc, "VUI1", false, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().BeNull();
        dUnwrapNarrow.Should().ContainSingle(d => d.Id == "ELM015");
        ((ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(intVo, GetPropertyType(holder, "NullLong"), emptyMethods, new List<DiagnosticInfo>(), loc, "VUI2", true, compilation: comp, mapperSymbol: holder))
            .TargetNullableType.Should().EndWith("?");
        ConversionStrategyFactory.GetConversionStrategy(GetPropertyType(holder, "NonNullStringVo"), dtType, emptyMethods, new List<DiagnosticInfo>(), loc, "VUBad", true, compilation: comp, mapperSymbol: holder)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        var mapLoose = holder.GetMembers("MapLoose").OfType<IMethodSymbol>().Single();
        var mapExact = holder.GetMembers("MapExact").OfType<IMethodSymbol>().Single();
        var cmExact = (ConversionStrategy.MapMethodInvocation)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "NonNullChildSrc"), GetPropertyType(holder, "NonNullChildDst"), new List<IMethodSymbol> { mapLoose, mapExact }, new List<DiagnosticInfo>(), loc, "CM1", true);
        cmExact.MethodName.Should().Be("MapExact");
        cmExact.TargetNullableType.Should().BeNull();
        ((ConversionStrategy.MapMethodInvocation)ConversionStrategyFactory.GetConversionStrategy(
            GetPropertyType(holder, "NonNullChildSrc"), GetPropertyType(holder, "NullChildDst"), new List<IMethodSymbol> { mapExact }, new List<DiagnosticInfo>(), loc, "CM2", true))
            .TargetNullableType.Should().Be("global::FastMatrix2Ns.ChildDst?");

        // Enum/Flags & Decimal: ELM014, ELM025 & ELM030 FilePath vs Location.None, overlapping composite ByValue & String->Flags ulong, explicitEnumValues, asymmetric ByName, fake FlagsAttribute
        var decType = comp.GetSpecialType(SpecialType.System_Decimal);
        var dblType = comp.GetSpecialType(SpecialType.System_Double);
        var d25None = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(decType, dblType, emptyMethods, d25None, Location.None, "D25N", false);
        d25None.Should().ContainSingle(d => d.Id == "ELM025" && d.FilePath == "");

        var extraEnum = comp.GetTypeByMetadataName("FastMatrix2Ns.ExtraSrcEnum")!;
        var plainEnum = comp.GetTypeByMetadataName("FastMatrix2Ns.PlainDstEnum")!;
        var d14Loc = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(extraEnum, plainEnum, emptyMethods, d14Loc, loc, "E14L", false);
        d14Loc.Should().ContainSingle(d => d.Id == "ELM014" && d.FilePath == "FastMatrix2.cs");
        var d14None = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(extraEnum, plainEnum, emptyMethods, d14None, Location.None, "E14N", false);
        d14None.Should().ContainSingle(d => d.Id == "ELM014" && d.FilePath == "");

        var dtoType = comp.GetTypeByMetadataName("System.DateTimeOffset")!;
        var d30Loc = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(dtoType, dtType, emptyMethods, d30Loc, loc, "E30L", true);
        d30Loc.Should().ContainSingle(d => d.Id == "ELM030" && d.FilePath == "FastMatrix2.cs");
        var d30None = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(dtoType, dtType, emptyMethods, d30None, Location.None, "E30N", true);
        d30None.Should().ContainSingle(d => d.Id == "ELM030" && d.FilePath == "");

        var compSrcF = comp.GetTypeByMetadataName("FastMatrix2Ns.CompUlongSrcFlags")!;
        var compDstF = comp.GetTypeByMetadataName("FastMatrix2Ns.CompUlongDstFlags")!;
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(compSrcF, compDstF, emptyMethods, new List<DiagnosticInfo>(), loc, "CFB", true, enumStrategy: 1))
            .ExpressionTemplate.Should().Contain("0x3UL");
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(strType, compDstF, emptyMethods, new List<DiagnosticInfo>(), loc, "CFS", true))
            .ExpressionTemplate.Should().Contain("0x3UL");
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(compSrcF, plainEnum, emptyMethods, new List<DiagnosticInfo>(), loc, "AsymBN", false, enumStrategy: 0))
            .ExpressionTemplate.Should().NotContain("&");
        var sameSrcEnum = comp.GetTypeByMetadataName("FastMatrix2Ns.PlainSrcSameEnum")!;
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            sameSrcEnum, plainEnum, emptyMethods, new List<DiagnosticInfo>(), loc, "EV0", true, enumStrategy: 0,
            explicitEnumValues: null))
            .ExpressionTemplate.Should().Be("(global::FastMatrix2Ns.PlainDstEnum)({0})");
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            sameSrcEnum, plainEnum, emptyMethods, new List<DiagnosticInfo>(), loc, "EV1", true, enumStrategy: 0,
            explicitEnumValues: new Dictionary<string, string> { ["A"] = "B" }))
            .ExpressionTemplate.Should().Contain("PlainDstEnum.B");
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            comp.GetTypeByMetadataName("FastMatrix2Ns.FakeFlagsEnum")!, strType, emptyMethods, new List<DiagnosticInfo>(), loc, "FFE1", true))
            .ExpressionTemplate.Should().Contain("nameof(");
        ((ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            strType, comp.GetTypeByMetadataName("FastMatrix2Ns.FakeFlagsEnum")!, emptyMethods, new List<DiagnosticInfo>(), loc, "FFE2", true))
            .ExpressionTemplate.Should().NotContain("0x");

        // MemberResolutionEngine: base-interface static & indexer skipped, empty path segment "A..B", exact MapProperty attribute line location
        MemberResolutionEngine.GetAllProperties(comp.GetTypeByMetadataName("FastMatrix2Ns.IDerivedStaticIdx")!)
            .Select(p => p.Name).Should().Equal("RealProp");

        var locatedMethod = holder.GetMembers("MapWithLocatedAttr").OfType<IMethodSymbol>().Single();
        var dEmptySeg = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(holder, "NonNullChildSrc..Id", locatedMethod, "TargetDst", dEmptySeg).Should().BeNull();
        dEmptySeg.Should().ContainSingle(d => d.Id == "ELM027");

        var dAttrLoc = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(holder, "Missing.Leaf", locatedMethod, "TargetDst", dAttrLoc).Should().BeNull();
        int expectedAttrLine = locatedMethod.GetAttributes()[2].ApplicationSyntaxReference!.GetSyntax().GetLocation().GetLineSpan().StartLinePosition.Line;
        int methodDeclLine = locatedMethod.Locations[0].GetLineSpan().StartLinePosition.Line;
        dAttrLoc.Single().Line.Should().Be(expectedAttrLine).And.NotBe(methodDeclLine);
    }

    [Fact]
    public void CrossMapperCycleScanner_WhenRootPartialImplSelfConverterContravariantAndMultiAttrExternalScanned_EnforcesExactGraphFast()
    {
        const string code = @"
#nullable enable
using System;
using EricksonLopez.Mapper;

namespace FastCycleScanNs;

public class BaseItem { public int Id { get; set; } }
public sealed class SubItem : BaseItem { }
public sealed class UnmatchedItem : BaseItem { }
public sealed class ItemDto { public int Id { get; set; } }
public sealed class ParentSrc { public SubItem Child { get; set; } = new(); }
public sealed class ParentDst { public ItemDto Child { get; set; } = new(); }

public sealed class ContravariantConv
{
    public ItemDto Convert(int a, int b) => new();
    public ItemDto Convert(BaseItem item) => new() { Id = item.Id };
}

[Mapper, EnumMappingStrategy(EnumMappingStrategy.ByName)]
public partial record ExternalRecordMapper
{
    public int Counter => HelperPing();
    public static int HelperPing() => 1;
    public partial ItemDto MapSub(SubItem s);
}

public partial record ExternalRecordMapper
{
    public partial ItemDto MapSub(SubItem s) => new() { Id = HelperPing() };
}

[Mapper]
public interface IExternalPolyInterfaceMapper
{
    [MapDerivedType(typeof(UnmatchedItem), typeof(ItemDto))]
    [MapDerivedType(typeof(SubItem), typeof(ItemDto))]
    ItemDto MapBase(BaseItem b);
    ItemDto MapSub(SubItem s);
}

[Mapper]
public partial class RootSelfConvMapper : IConverter<SubItem, ItemDto>
{
    private readonly ContravariantConv _contra = new();
    private readonly IExternalPolyInterfaceMapper _iface = null!;
    private readonly ExternalRecordMapper _rec = new();

    public ItemDto Convert(SubItem source) => _rec.MapSub(source);

    [UseConverter(typeof(RootSelfConvMapper))]
    public partial ItemDto MapViaSelf(SubItem s);

    [MapIgnore(""_contra"")]
    [UseConverter(""_contra"")]
    public partial ItemDto MapViaContra(SubItem s);

    public partial ItemDto MapViaUserImpl(SubItem s);
    public partial ParentDst MapParent(ParentSrc p);
    public partial ItemDto MapChild(SubItem s);
}

public partial class RootSelfConvMapper
{
    public partial ItemDto MapViaUserImpl(SubItem s) => _iface.MapBase(s);
}
";
        var comp = CreateCompilation(code);
        var rootMapper = comp.GetTypeByMetadataName("FastCycleScanNs.RootSelfConvMapper")!;
        var rootMethods = MethodSignatureCollector.CollectCandidateMethods(rootMapper, false, new List<DiagnosticInfo>(), CancellationToken.None);

        var edges = CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapper, rootMethods, comp, CancellationToken.None);

        // visitedTypes.Add(rootMapper) at L23 prevents rootMapper from being re-scanned as an external mapper (so MapParent has no external structural edge)
        edges.Should().NotContainKey("MapParent(global::FastCycleScanNs.ParentSrc)");

        // Root user-implemented partial method body scanned (L41), contravariant 1-arg Convert fallback selected over 2-arg Convert (L211),
        // multi-attribute external record mapper PartialImplementationPart scanned (L62, L67, L75), and external interface MapDerivedType matched (L159)
        edges["MapViaUserImpl(global::FastCycleScanNs.SubItem)"]
            .Should().Contain("global::FastCycleScanNs.IExternalPolyInterfaceMapper::MapBase(global::FastCycleScanNs.BaseItem)");
        edges["MapViaContra(global::FastCycleScanNs.SubItem)"]
            .Should().Contain("global::FastCycleScanNs.ContravariantConv::Convert(global::FastCycleScanNs.BaseItem)");
        edges["global::FastCycleScanNs.ExternalRecordMapper::MapSub(global::FastCycleScanNs.SubItem)"]
            .Should().Contain("global::FastCycleScanNs.ExternalRecordMapper::HelperPing");
        edges["global::FastCycleScanNs.IExternalPolyInterfaceMapper::MapBase(global::FastCycleScanNs.BaseItem)"]
            .Should().Contain("global::FastCycleScanNs.IExternalPolyInterfaceMapper::MapSub(global::FastCycleScanNs.SubItem)");

        // Missing syntax tree guard (L117: !compilation.ContainsSyntaxTree(tree)) returns cleanly without throwing
        var strippedComp = comp.RemoveAllSyntaxTrees();
        var edgesStripped = CrossMapperCycleScanner.CollectCrossMapperEdges(rootMapper, rootMethods, strippedComp, CancellationToken.None);
        edgesStripped.Should().ContainKey("MapViaSelf(global::FastCycleScanNs.SubItem)");
    }
}
