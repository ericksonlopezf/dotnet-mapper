// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Strategies;

public sealed class StrategyAndMemberMutation95GateTests
{
    private static Compilation CreateCompilation(
        string code,
        string filePath = "GateTestSource.cs",
        NullableContextOptions nullableOptions = NullableContextOptions.Enable)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(code, path: filePath);
        return CSharpCompilation.Create(
            "GateTestAssembly",
            new[] { syntaxTree },
            GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: nullableOptions));
    }

    private static ITypeSymbol GetPropType(INamedTypeSymbol holder, string propertyName)
        => holder.GetMembers().OfType<IPropertySymbol>().First(p => p.Name == propertyName).Type;

    // SECTION 1: MemberResolutionEngine — HasMapperIgnore, IsSourcePathIgnored,
    //            GetInterfaceProperties, MatchProperty, ResolvePropertyPath,
    //            GetMapPropertyLocation

    [Fact]
    public void HasMapperIgnore_WhenOverriddenBasePropertyHasAttribute_ShouldReturnTrue()
    {
        string code = @"
using EricksonLopez.Mapper;

public class BaseEntity
{
    [MapperIgnore]
    public virtual string SecretToken { get; set; } = """";

    public virtual string PublicName { get; set; } = """";
}

public class DerivedEntity : BaseEntity
{
    public override string SecretToken { get; set; } = """";

    public override string PublicName { get; set; } = """";
}
";
        var comp = CreateCompilation(code);
        var derived = comp.GetTypeByMetadataName("DerivedEntity")!;
        var secretOverride = derived.GetMembers("SecretToken").OfType<IPropertySymbol>().Single();
        var publicOverride = derived.GetMembers("PublicName").OfType<IPropertySymbol>().Single();

        MemberResolutionEngine.HasMapperIgnore(secretOverride).Should().BeTrue();
        MemberResolutionEngine.HasMapperIgnore(publicOverride).Should().BeFalse();
    }

    [Fact]
    public void HasMapperIgnore_WhenInterfacePropertyImplicitOrExplicit_ShouldMatchExactImplementationOnly()
    {
        string code = @"
using EricksonLopez.Mapper;

public interface IIgnoredContract
{
    [MapperIgnore]
    string SecretData { get; }
}

public interface INormalContract
{
    string NormalData { get; }
}

public sealed class ImplicitIgnoredImpl : IIgnoredContract, INormalContract
{
    public string SecretData { get; set; } = """";
    public string NormalData { get; set; } = """";
}

public sealed class ExplicitIgnoredWithSeparatePublicProp : IIgnoredContract
{
    string IIgnoredContract.SecretData => ""hidden"";
    public string SecretData { get; set; } = ""visible"";
}
";
        var comp = CreateCompilation(code);

        var implicitImpl = comp.GetTypeByMetadataName("ImplicitIgnoredImpl")!;
        var implicitSecret = implicitImpl.GetMembers("SecretData").OfType<IPropertySymbol>().Single();
        var implicitNormal = implicitImpl.GetMembers("NormalData").OfType<IPropertySymbol>().Single();

        MemberResolutionEngine.HasMapperIgnore(implicitSecret).Should().BeTrue();
        MemberResolutionEngine.HasMapperIgnore(implicitNormal).Should().BeFalse();

        var dualImpl = comp.GetTypeByMetadataName("ExplicitIgnoredWithSeparatePublicProp")!;
        var publicSecret = dualImpl.GetMembers("SecretData").OfType<IPropertySymbol>().Single();
        var explicitSecret = dualImpl.GetMembers().OfType<IPropertySymbol>().Single(p => p.ExplicitInterfaceImplementations.Length > 0);

        // Public property does NOT implement IIgnoredContract.SecretData because the explicit member does.
        MemberResolutionEngine.HasMapperIgnore(publicSecret).Should().BeFalse();
        MemberResolutionEngine.HasMapperIgnore(explicitSecret).Should().BeTrue();
    }

    [Fact]
    public void IsSourcePathIgnored_WhenWhitespaceCaseInsensitiveAndPrefixBoundaries_ShouldEvaluateAccurately()
    {
        MemberResolutionEngine.IsSourcePathIgnored("", new HashSet<string> { "A" }).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("   ", new HashSet<string> { "A" }).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Name", new HashSet<string>()).Should().BeFalse();

        // Whitespace entry in ignoredSources must be skipped; if continue is removed, Trim() -> "" and ".Foo"[0] == '.' would falsely match!
        var whitespaceOnly = new HashSet<string>(StringComparer.Ordinal) { "   ", "" };
        MemberResolutionEngine.IsSourcePathIgnored(".Foo", whitespaceOnly).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Foo", whitespaceOnly).Should().BeFalse();

        // Case-insensitive and untrimmed exact match (not hit by Ordinal HashSet.Contains)
        var ordinalSet = new HashSet<string>(StringComparer.Ordinal) { "  customer  ", "Order.Internal" };
        MemberResolutionEngine.IsSourcePathIgnored("Customer", ordinalSet).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("CUSTOMER", ordinalSet).Should().BeTrue();

        // Ancestor dotted prefix match
        MemberResolutionEngine.IsSourcePathIgnored("Customer.Address.City", ordinalSet).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("order.internal.Secret", ordinalSet).Should().BeTrue();

        // Non-matching prefix of identical length before '.' ("Abc" length 3 vs "Xyz.Name" where index 3 is '.')
        var abcSet = new HashSet<string>(StringComparer.Ordinal) { "Abc" };
        MemberResolutionEngine.IsSourcePathIgnored("Xyz.Name", abcSet).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("AbcExtra.Name", abcSet).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Ab", abcSet).Should().BeFalse();
    }

    [Fact]
    public void GetAllProperties_WhenInterfaceInheritsStaticIndexerAndShadowedProperties_ShouldFilterAndDeduplicate()
    {
        string code = @"
public interface IBaseContract
{
    public static int BaseStatic => 10;
    string this[int index] { get; }
    int ShadowedOnSelf { get; }
    int InheritedClean { get; }
}

public interface IDerivedContract : IBaseContract
{
    public static int DerivedStatic => 20;
    string this[string key] { get; }
    new string ShadowedOnSelf { get; }
}
";
        var comp = CreateCompilation(code);
        var derived = comp.GetTypeByMetadataName("IDerivedContract")!;

        var props = MemberResolutionEngine.GetAllProperties(derived);

        props.Should().HaveCount(2);
        props.Should().NotContain(p => p.IsStatic || p.IsIndexer);
        props.Single(p => p.Name == "ShadowedOnSelf").Type.SpecialType.Should().Be(SpecialType.System_String);
        props.Single(p => p.Name == "InheritedClean").Type.SpecialType.Should().Be(SpecialType.System_Int32);
    }

    [Fact]
    public void GetAllProperties_WhenLinearInterfaceShadowingVsSiblingDiamondAmbiguity_ShouldResolveOrReportELM005()
    {
        string code = @"
public interface IRoot
{
    int Code { get; }
}

public interface IMiddle : IRoot
{
    new string Code { get; }
}

public interface ILeaf : IMiddle
{
    int Extra { get; }
}

public interface ILeft
{
    int Code { get; }
}

public interface IRight
{
    string Code { get; }
}

public interface IDiamond : ILeft, IRight
{
}

public sealed class DummyMapper
{
    public void Map() {}
}
";
        var comp = CreateCompilation(code);
        var mapperMethod = comp.GetTypeByMetadataName("DummyMapper")!.GetMembers("Map").OfType<IMethodSymbol>().Single();

        // Linear chain: IMiddle shadows IRoot.Code; ILeaf inherits both IMiddle and IRoot in AllInterfaces.
        // Only IMiddle.Code (string) must survive!
        var leaf = comp.GetTypeByMetadataName("ILeaf")!;
        var leafProps = MemberResolutionEngine.GetAllProperties(leaf);
        leafProps.Where(p => p.Name == "Code").Should().ContainSingle()
            .Which.Type.SpecialType.Should().Be(SpecialType.System_String);

        // Sibling diamond: neither ILeft nor IRight inherits the other, so both Code properties remain and MatchProperty emits ELM005.
        var diamond = comp.GetTypeByMetadataName("IDiamond")!;
        var diamondProps = MemberResolutionEngine.GetAllProperties(diamond);
        diamondProps.Where(p => p.Name == "Code").Should().HaveCount(2);

        var diagnostics = new List<DiagnosticInfo>();
        var matched = MemberResolutionEngine.MatchProperty(diamondProps, "Code", mapperMethod, "Code", diagnostics);
        matched.Should().BeNull();
        diagnostics.Should().ContainSingle(d => d.Id == "ELM005");
    }

    [Fact]
    public void ResolvePropertyPath_WhenEmptySegmentOrIgnoredMemberOrMissing_ShouldEmitELM027WithFilePathAndMetadataFallback()
    {
        string code = @"
using EricksonLopez.Mapper;

public sealed class Inner
{
    public string City { get; set; } = """";
}

public sealed class SourceModel
{
    public Inner ValidInner { get; set; } = new();

    [MapperIgnore]
    public Inner IgnoredInner { get; set; } = new();
}

public sealed class SampleMapper
{
    public void Map() {}
}
";
        var comp = CreateCompilation(code, filePath: "PathResolutionTest.cs");
        var sourceType = comp.GetTypeByMetadataName("SourceModel")!;
        var methodSymbol = comp.GetTypeByMetadataName("SampleMapper")!.GetMembers("Map").OfType<IMethodSymbol>().Single();

        // 1. Empty segment -> emits ELM027 with FilePath
        var diagEmptySeg = new List<DiagnosticInfo>();
        var resEmptySeg = MemberResolutionEngine.ResolvePropertyPath(sourceType, "ValidInner..City", methodSymbol, "DestCity", diagEmptySeg);
        resEmptySeg.Should().BeNull();
        diagEmptySeg.Should().ContainSingle(d => d.Id == "ELM027");
        diagEmptySeg[0].FilePath.Should().Be("PathResolutionTest.cs");
        diagEmptySeg[0].Args.Should().Contain("ValidInner..City");

        // 2. [MapperIgnore] segment -> emits ELM027 with FilePath
        var diagIgnored = new List<DiagnosticInfo>();
        var resIgnored = MemberResolutionEngine.ResolvePropertyPath(sourceType, "IgnoredInner.City", methodSymbol, "DestCity", diagIgnored);
        resIgnored.Should().BeNull();
        diagIgnored.Should().ContainSingle(d => d.Id == "ELM027");
        diagIgnored[0].FilePath.Should().Be("PathResolutionTest.cs");
        diagIgnored[0].Args.Should().Contain("IgnoredInner");

        // 3. Metadata IMethodSymbol (SourceTree == null) -> FilePath falls back to ""
        var metadataMethod = comp.GetSpecialType(SpecialType.System_Object).GetMembers("ToString").OfType<IMethodSymbol>().First();
        var diagMetadata = new List<DiagnosticInfo>();
        var resMetadata = MemberResolutionEngine.ResolvePropertyPath(sourceType, "MissingSeg.City", metadataMethod, "DestCity", diagMetadata);
        resMetadata.Should().BeNull();
        diagMetadata.Should().ContainSingle(d => d.Id == "ELM027");
        diagMetadata[0].FilePath.Should().Be("");
    }

    [Fact]
    public void ResolvePropertyPath_WhenMapPropertyAttributeAndShortMapPropertyPresent_ShouldPinpointExactAttributeLine()
    {
        string codeLongAttr = @"using System;
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OtherAttrAttribute : Attribute { public OtherAttrAttribute(string a, string b) {} }
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class MapPropertyAttribute : Attribute
{
    public MapPropertyAttribute(string onlyOne) {}
    public MapPropertyAttribute(string source, string target) {}
}
public sealed class Src { public int Id { get; set; } }
public sealed class TestMapper
{
    [OtherAttr(""Bad.Path"", ""TargetProp"")]
    [MapPropertyAttribute(""SingleArgOnly"")]
    [MapPropertyAttribute(""Other.Path"", ""TargetProp"")]
    [MapPropertyAttribute(""Bad.Path"", ""OtherTarget"")]
    [MapPropertyAttribute(""Bad.Path"", ""TargetProp"")]
    [OtherAttr(""Bad.Path"", ""TargetProp"")]
    public void MapMethod() {}
}";
        var compLong = CreateCompilation(codeLongAttr, filePath: "AttrLocLong.cs");
        var srcLong = compLong.GetTypeByMetadataName("Src")!;
        var methodLong = compLong.GetTypeByMetadataName("TestMapper")!.GetMembers("MapMethod").OfType<IMethodSymbol>().Single();

        var expectedAttrLong = methodLong.GetAttributes().Single(a =>
            a.AttributeClass?.Name == "MapPropertyAttribute" &&
            a.ConstructorArguments.Length == 2 &&
            (string?)a.ConstructorArguments[0].Value == "Bad.Path" &&
            (string?)a.ConstructorArguments[1].Value == "TargetProp");
        int expectedLineLong = expectedAttrLong.ApplicationSyntaxReference!.GetSyntax().GetLocation().GetLineSpan().StartLinePosition.Line;
        int methodLineLong = methodLong.Locations[0].GetLineSpan().StartLinePosition.Line;
        expectedLineLong.Should().NotBe(methodLineLong);

        var diagLong = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(srcLong, "Bad.Path", methodLong, "targetprop", diagLong).Should().BeNull();
        diagLong.Should().ContainSingle(d => d.Id == "ELM027");
        diagLong[0].Line.Should().Be(expectedLineLong);

        // Unmatched attribute falls back to method line
        var diagFallback = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(srcLong, "Unlisted.Path", methodLong, "TargetProp", diagFallback).Should().BeNull();
        diagFallback.Should().ContainSingle(d => d.Id == "ELM027");
        diagFallback[0].Line.Should().Be(methodLineLong);

        // Literal short class name "MapProperty" (without "Attribute" suffix)
        string codeShortAttr = @"using System;
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class OtherShort : Attribute { public OtherShort(string a, string b) {} }
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class MapProperty : Attribute
{
    public MapProperty(string onlyOne) {}
    public MapProperty(string source, string target) {}
}
public sealed class Src { public int Id { get; set; } }
public sealed class TestMapper
{
    [OtherShort(""Missing.Path"", ""DestProp"")]
    [MapProperty(""OnlyOne"")]
    [MapProperty(""Missing.Path"", ""DestProp"")]
    [OtherShort(""Missing.Path"", ""DestProp"")]
    public void MapMethod() {}
}";
        var compShort = CreateCompilation(codeShortAttr, filePath: "AttrLocShort.cs");
        var srcShort = compShort.GetTypeByMetadataName("Src")!;
        var methodShort = compShort.GetTypeByMetadataName("TestMapper")!.GetMembers("MapMethod").OfType<IMethodSymbol>().Single();

        var expectedAttrShort = methodShort.GetAttributes().Single(a =>
            a.AttributeClass?.Name == "MapProperty" &&
            a.ConstructorArguments.Length == 2);
        int expectedLineShort = expectedAttrShort.ApplicationSyntaxReference!.GetSyntax().GetLocation().GetLineSpan().StartLinePosition.Line;
        int methodLineShort = methodShort.Locations[0].GetLineSpan().StartLinePosition.Line;
        expectedLineShort.Should().NotBe(methodLineShort);

        var diagShort = new List<DiagnosticInfo>();
        MemberResolutionEngine.ResolvePropertyPath(srcShort, "Missing.Path", methodShort, "DestProp", diagShort).Should().BeNull();
        diagShort.Should().ContainSingle(d => d.Id == "ELM027");
        diagShort[0].Line.Should().Be(expectedLineShort);
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SECTION 2: ConversionStrategyFactory — Collection Element Nullability,
    //            Immutable / Frozen DirectAssignment, Comparer Preservation,
    //            Dictionary & Set Sources/Targets
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void GetConversionStrategy_WhenCollectionElementNullabilityCombinations_ShouldEmitELM004OnlyOnNullableToNonNullable()
    {
        string code = @"
#nullable enable
using System.Collections.Generic;

public sealed class NullabilityHolder
{
    public List<string?> NullableRefList { get; set; } = new();
    public List<string> NonNullRefList { get; set; } = new();
    public List<int?> NullableValList { get; set; } = new();
    public List<int> NonNullValList { get; set; } = new();
    public string?[] NullableRefArray { get; set; } = System.Array.Empty<string?>();
    public int?[] NullableValArray { get; set; } = System.Array.Empty<int?>();
}
";
        var comp = CreateCompilation(code, filePath: "CollectionNullability.cs");
        var holder = comp.GetTypeByMetadataName("NullabilityHolder")!;
        var loc = holder.Locations[0];

        var nullRefList = GetPropType(holder, "NullableRefList");
        var nonNullRefList = GetPropType(holder, "NonNullRefList");
        var nullValList = GetPropType(holder, "NullableValList");
        var nonNullValList = GetPropType(holder, "NonNullValList");
        var nullRefArr = GetPropType(holder, "NullableRefArray");
        var nullValArr = GetPropType(holder, "NullableValArray");

        // Nullable ref -> Nullable ref: NO ELM004 (kills !(type.IsValueType) in IsNonNullableType)
        var dRefToRefNull = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullRefList, nullRefList, new List<IMethodSymbol>(), dRefToRefNull, loc, "P", isStrict: true);
        dRefToRefNull.Should().BeEmpty();

        // Nullable val -> Nullable val: NO ELM004 (kills !IsNullableValueType removal)
        var dValToValNull = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullValList, nullValList, new List<IMethodSymbol>(), dValToValNull, loc, "P", isStrict: true);
        dValToValNull.Should().BeEmpty();

        // Nullable ref -> Non-nullable ref with SourceTree FilePath: ELM004 + exact FilePath
        var dRefMismatch = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullRefList, nonNullRefList, new List<IMethodSymbol>(), dRefMismatch, loc, "RefProp", isStrict: true);
        dRefMismatch.Should().ContainSingle(d => d.Id == "ELM004");
        dRefMismatch[0].FilePath.Should().Be("CollectionNullability.cs");

        // Nullable val -> Non-nullable val with Location.None: ELM004 + empty FilePath
        var dValMismatchNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullValList, nonNullValList, new List<IMethodSymbol>(), dValMismatchNone, Location.None, "ValProp", isStrict: true);
        dValMismatchNone.Should().ContainSingle(d => d.Id == "ELM004");
        dValMismatchNone[0].FilePath.Should().Be("");

        // Array of nullable element -> generic collection of non-nullable element (kills L417 CheckCollectionElementNullability removal)
        var dArrToRefList = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullRefArr, nonNullRefList, new List<IMethodSymbol>(), dArrToRefList, loc, "ArrRef", isStrict: true);
        dArrToRefList.Should().ContainSingle(d => d.Id == "ELM004");

        var dArrToValList = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(nullValArr, nonNullValList, new List<IMethodSymbol>(), dArrToValList, loc, "ArrVal", isStrict: true);
        dArrToValList.Should().ContainSingle(d => d.Id == "ELM004");
    }

    [Fact]
    public void GetConversionStrategy_WhenSameImmutableOrFrozenCollectionType_ShouldReturnDirectAssignmentOnlyForImmutableAndFrozen()
    {
        string code = @"
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

public sealed class ImmutableHolder
{
    public ImmutableArray<int> ImmArr { get; set; }
    public ImmutableList<int> ImmList { get; set; } = ImmutableList<int>.Empty;
    public IImmutableList<int> IImmList { get; set; } = ImmutableList<int>.Empty;
    public ImmutableHashSet<int> ImmSet { get; set; } = ImmutableHashSet<int>.Empty;
    public IImmutableSet<int> IImmSet { get; set; } = ImmutableHashSet<int>.Empty;
    public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public IImmutableDictionary<string, int> IImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenSet<int> FrozSet { get; set; } = FrozenSet<int>.Empty;
    public FrozenDictionary<string, int> FrozDict { get; set; } = FrozenDictionary<string, int>.Empty;

    public List<int> MutList { get; set; } = new();
    public HashSet<int> MutSet { get; set; } = new();
    public ReadOnlyCollection<int> RoColl { get; set; } = new(new List<int>());
    public Dictionary<string, int> MutDict { get; set; } = new();
}
";
        var comp = CreateCompilation(code);
        var holder = comp.GetTypeByMetadataName("ImmutableHolder")!;
        var methods = new List<IMethodSymbol>();
        var diagnostics = new List<DiagnosticInfo>();

        string[] directImmutableProps =
        {
            "ImmArr", "ImmList", "IImmList", "ImmSet", "IImmSet",
            "ImmDict", "IImmDict", "FrozSet", "FrozDict"
        };

        foreach (string propName in directImmutableProps)
        {
            var type = GetPropType(holder, propName);
            var strategy = ConversionStrategyFactory.GetConversionStrategy(type, type, methods, diagnostics, Location.None, propName, isStrict: true);
            strategy.Should().BeOfType<ConversionStrategy.DirectAssignment>($"because {propName} is an immutable/frozen collection");
        }

        // Mutable / wrapper collections with identical source & target types must clone, NOT DirectAssignment
        foreach (string mutableProp in new[] { "MutList", "MutSet", "RoColl" })
        {
            var type = GetPropType(holder, mutableProp);
            var strategy = ConversionStrategyFactory.GetConversionStrategy(type, type, methods, diagnostics, Location.None, mutableProp, isStrict: true);
            strategy.Should().BeOfType<ConversionStrategy.EnumerableMapping>();
        }

        var mutDictType = GetPropType(holder, "MutDict");
        ConversionStrategyFactory.GetConversionStrategy(mutDictType, mutDictType, methods, diagnostics, Location.None, "MutDict", isStrict: true)
            .Should().BeOfType<ConversionStrategy.DictionaryMapping>();
    }

    [Fact]
    public void GetConversionStrategy_WhenImmutableAndFrozenDictionariesAndSetsWithComparers_ShouldResolveAndPreserveComparers()
    {
        string code = @"
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

public sealed class DictAndSetHolder
{
    public ImmutableDictionary<string, int> SrcImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public IImmutableDictionary<string, int> SrcIImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenDictionary<string, int> SrcFrozenDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public ReadOnlyDictionary<string, int> SrcRoDict { get; set; } = new(new Dictionary<string, int>());
    public Dictionary<string, int> SrcMutDict { get; set; } = new();

    public Dictionary<string, long> DstMutDict { get; set; } = new();
    public Dictionary<object, long> DstDiffKeyDict { get; set; } = new();
    public ImmutableDictionary<string, long> DstImmDict { get; set; } = ImmutableDictionary<string, long>.Empty;
    public IImmutableDictionary<string, long> DstIImmDict { get; set; } = ImmutableDictionary<string, long>.Empty;
    public FrozenDictionary<string, long> DstFrozenDict { get; set; } = FrozenDictionary<string, long>.Empty;

    public FrozenSet<string> SrcFrozenSet { get; set; } = FrozenSet<string>.Empty;
    public HashSet<string> SrcHashSet { get; set; } = new();
    public List<int> SrcListInt { get; set; } = new();
    public int[] SrcArrInt { get; set; } = System.Array.Empty<int>();

    public HashSet<string> DstHashSetSameElem { get; set; } = new();
    public ImmutableHashSet<string> DstImmHashSetSameElem { get; set; } = ImmutableHashSet<string>.Empty;
    public FrozenSet<string> DstFrozenSetSameElem { get; set; } = FrozenSet<string>.Empty;

    public ImmutableHashSet<long> DstImmHashSetLong { get; set; } = ImmutableHashSet<long>.Empty;
    public IImmutableSet<long> DstIImmSetLong { get; set; } = ImmutableHashSet<long>.Empty;
    public ReadOnlyCollection<long> DstRoCollLong { get; set; } = new(new List<long>());
}
";
        var comp = CreateCompilation(code);
        var holder = comp.GetTypeByMetadataName("DictAndSetHolder")!;
        var methods = new List<IMethodSymbol>();
        var diagnostics = new List<DiagnosticInfo>();

        var dstMutDict = GetPropType(holder, "DstMutDict");

        // ImmutableDictionary source -> Dictionary target (kills L309x2)
        var fromImmDict = (ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcImmDict"), dstMutDict, methods, diagnostics, Location.None, "D1", isStrict: true);
        fromImmDict.PreserveComparer.Should().BeFalse();

        // IImmutableDictionary source -> Dictionary target (kills L310x2)
        var fromIImmDict = (ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcIImmDict"), dstMutDict, methods, diagnostics, Location.None, "D2", isStrict: true);
        fromIImmDict.PreserveComparer.Should().BeFalse();

        // FrozenDictionary source -> Dictionary target with same key type/nullability -> PreserveComparer == true (kills L58x2 & L311x2)
        var fromFrozenDict = (ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcFrozenDict"), dstMutDict, methods, diagnostics, Location.None, "D3", isStrict: true);
        fromFrozenDict.PreserveComparer.Should().BeTrue();

        // ReadOnlyDictionary source -> ImmutableDictionary / IImmutableDictionary / FrozenDictionary targets
        var srcRoDict = GetPropType(holder, "SrcRoDict");
        ((ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcRoDict, GetPropType(holder, "DstImmDict"), methods, diagnostics, Location.None, "D4", isStrict: true))
            .IsImmutableDictionary.Should().BeTrue();
        ((ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcRoDict, GetPropType(holder, "DstIImmDict"), methods, diagnostics, Location.None, "D5", isStrict: true))
            .IsImmutableDictionary.Should().BeTrue();
        ((ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcRoDict, GetPropType(holder, "DstFrozenDict"), methods, diagnostics, Location.None, "D6", isStrict: true))
            .IsFrozenDictionary.Should().BeTrue();

        // FrozenSet source -> HashSet / ImmutableHashSet with same element -> PreserveComparer == true (kills L59x2)
        var srcFrozenSet = GetPropType(holder, "SrcFrozenSet");
        var frozToHash = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcFrozenSet, GetPropType(holder, "DstHashSetSameElem"), methods, diagnostics, Location.None, "S1", isStrict: true);
        frozToHash.IsHashSet.Should().BeTrue();
        frozToHash.PreserveComparer.Should().BeTrue();

        var frozToImmHash = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcFrozenSet, GetPropType(holder, "DstImmHashSetSameElem"), methods, diagnostics, Location.None, "S2", isStrict: true);
        frozToImmHash.IsImmutableHashSet.Should().BeTrue();
        frozToImmHash.PreserveComparer.Should().BeTrue();

        var hashToFroz = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcHashSet"), GetPropType(holder, "DstFrozenSetSameElem"), methods, diagnostics, Location.None, "S3", isStrict: true);
        hashToFroz.IsFrozenSet.Should().BeTrue();
        hashToFroz.PreserveComparer.Should().BeTrue();

        // List<int> & int[] -> ImmutableHashSet<long>, IImmutableSet<long>, ReadOnlyCollection<long> (kills L362x2, L363x2, L365x2)
        var srcList = GetPropType(holder, "SrcListInt");
        var srcArr = GetPropType(holder, "SrcArrInt");

        var toImmHash = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcList, GetPropType(holder, "DstImmHashSetLong"), methods, diagnostics, Location.None, "C1", isStrict: true);
        toImmHash.IsImmutableHashSet.Should().BeTrue();
        toImmHash.IsList.Should().BeFalse();
        toImmHash.PreserveComparer.Should().BeFalse();

        var toIImmSet = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcList, GetPropType(holder, "DstIImmSetLong"), methods, diagnostics, Location.None, "C2", isStrict: true);
        toIImmSet.IsImmutableHashSet.Should().BeTrue();
        toIImmSet.IsList.Should().BeFalse();

        var toRoColl = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcList, GetPropType(holder, "DstRoCollLong"), methods, diagnostics, Location.None, "C3", isStrict: true);
        toRoColl.IsReadOnlyCollection.Should().BeTrue();
        toRoColl.IsList.Should().BeFalse();

        var arrToRoColl = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            srcArr, GetPropType(holder, "DstRoCollLong"), methods, diagnostics, Location.None, "C4", isStrict: true);
        arrToRoColl.IsReadOnlyCollection.Should().BeTrue();
        arrToRoColl.SourceIsArray.Should().BeTrue();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // SECTION 3: Value Objects, Domain Primitives, Create Factories, Cycle Guard,
    //            Nullable TargetNullableType across Builtin / Cast / VO / Cross-Mapper
    // ═══════════════════════════════════════════════════════════════════════════

    [Fact]
    public void GetConversionStrategy_WhenExplicitValueObjectInterfacesGenericsAndPropertyCounts_ShouldEnforceStrictInvariants()
    {
        string code = @"
using System;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class ValueObjectAttribute : Attribute {}

public interface IDomainPrimitive<TSelf, TValue> {}
public interface IStrongId<TSelf, TValue> {}
public interface IEntityId<TValue> {}

// Negative interface shapes (wrong name, non-generic, wrong arity)
public interface IDomainPrimitive {}
public interface IStrongId<TSelf> {}
public interface IUnrelatedTwoArg<TSelf, TValue> {}

[ValueObject]
public sealed class GenericVo<T>
{
    public T Value { get; }
    public GenericVo(T value) { Value = value; }
}

[ValueObject]
public sealed class MultiPropExplicitVo
{
    public string First { get; }
    public string Second { get; }
    public MultiPropExplicitVo(string first) { First = first; Second = first; }
}

[ValueObject]
public sealed class ZeroPropExplicitVo
{
    public ZeroPropExplicitVo(string value) {}
}

public readonly struct ValidDomainPrim : IDomainPrimitive<ValidDomainPrim, string>
{
    public string Value { get; }
    public ValidDomainPrim(string value) { Value = value; }
}

public readonly struct ValidStrongId : IStrongId<ValidStrongId, int>
{
    public int Value { get; }
    public ValidStrongId(int value) { Value = value; }
}

public sealed class NonGenericDomainPrim : IDomainPrimitive
{
    public string Value { get; }
    public NonGenericDomainPrim(string value) { Value = value; }
}

public sealed class SingleArgStrongId : IStrongId<SingleArgStrongId>
{
    public string Value { get; }
    public SingleArgStrongId(string value) { Value = value; }
}

public sealed class UnrelatedTwoArgClass : IUnrelatedTwoArg<UnrelatedTwoArgClass, string>
{
    public string Value { get; }
    public UnrelatedTwoArgClass(string value) { Value = value; }
}

public sealed class Holder
{
    public GenericVo<string> GenVo { get; set; } = new("""");
}
";
        var comp = CreateCompilation(code);
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var methods = new List<IMethodSymbol>();
        var diagnostics = new List<DiagnosticInfo>();

        // Generic [ValueObject] must be rejected (kills L113 return false -> true)
        var genVo = GetPropType(comp.GetTypeByMetadataName("Holder")!, "GenVo");
        ConversionStrategyFactory.GetConversionStrategy(strType, genVo, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        ConversionStrategyFactory.GetConversionStrategy(genVo, strType, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        // Multi-property and zero-property explicit [ValueObject] must return Unsupported (kills L151 properties.Count == 1)
        var multiVo = comp.GetTypeByMetadataName("MultiPropExplicitVo")!;
        var zeroVo = comp.GetTypeByMetadataName("ZeroPropExplicitVo")!;
        ConversionStrategyFactory.GetConversionStrategy(strType, multiVo, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        ConversionStrategyFactory.GetConversionStrategy(strType, zeroVo, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        // Valid IDomainPrimitive<TSelf, TValue> and IStrongId<TSelf, TValue> (kills L119 "IDomainPrimitive" string mutation)
        var validDp = comp.GetTypeByMetadataName("ValidDomainPrim")!;
        var validSid = comp.GetTypeByMetadataName("ValidStrongId")!;
        ConversionStrategyFactory.GetConversionStrategy(strType, validDp, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
        ConversionStrategyFactory.GetConversionStrategy(intType, validSid, methods, diagnostics, Location.None, "P", isStrict: true)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();

        // Negative interface implementations must all return Unsupported (kills both L119 logical mutations)
        foreach (string invalidName in new[] { "NonGenericDomainPrim", "SingleArgStrongId", "UnrelatedTwoArgClass" })
        {
            var invalidType = comp.GetTypeByMetadataName(invalidName)!;
            ConversionStrategyFactory.GetConversionStrategy(strType, invalidType, methods, diagnostics, Location.None, invalidName, isStrict: true)
                .Should().BeOfType<ConversionStrategy.Unsupported>($"because {invalidName} is not a valid domain primitive");
        }
    }

    [Fact]
    public void GetConversionStrategy_WhenCreateFactoryPredicatesAndCycleGuardEvaluated_ShouldRejectInvalidFactoriesAndCycles()
    {
        string code = @"
using System;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class ValueObjectAttribute : Attribute {}

// 1. Valid Create factory on class and struct
[ValueObject]
public readonly struct ValidCreateStructVo
{
    public int Value { get; }
    private ValidCreateStructVo(int v) { Value = v; }
    public static ValidCreateStructVo Create(int v) => new(v);
}

// 2. Five targeted negative Create factory decoys (each breaks exactly one predicate in FindAccessibleCreateFactory)
[ValueObject]
public sealed class VoWrongReturnCreate
{
    public string Value { get; }
    private VoWrongReturnCreate(string v) { Value = v; }
    public static int Create(string v) => v.Length;
}

[ValueObject]
public sealed class VoPrivateCreate
{
    public string Value { get; }
    private VoPrivateCreate(string v) { Value = v; }
    private static VoPrivateCreate Create(string v) => new(v);
}

[ValueObject]
public sealed class VoWrongArityCreate
{
    public string Value { get; }
    private VoWrongArityCreate(string v) { Value = v; }
    public static VoWrongArityCreate Create(string a, string b) => new(a + b);
    public static VoWrongArityCreate Create() => new("""");
}

[ValueObject]
public sealed class VoWrongMethodNameStatic
{
    public string Value { get; }
    private VoWrongMethodNameStatic(string v) { Value = v; }
    public static VoWrongMethodNameStatic From(string v) => new(v);
}

[ValueObject]
public sealed class VoInstanceCreateOnly
{
    public string Value { get; }
    private VoInstanceCreateOnly(string v) { Value = v; }
    public VoInstanceCreateOnly Create(string v) => new(v);
}

// 3. Inner conversion missing factory/ctor (int -> long property on VO with private ctor)
[ValueObject]
public sealed class LongNoFactoryVo
{
    public long Value { get; }
    private LongNoFactoryVo(long v) { Value = v; }
}

// 4. Mutual recursive [ValueObject] cycle (triggers activePairs cycle guard L253)
[ValueObject]
public sealed class MutualCycleVoA
{
    public MutualCycleVoB Value { get; }
    public MutualCycleVoA(MutualCycleVoB v) { Value = v; }
}

[ValueObject]
public sealed class MutualCycleVoB
{
    public MutualCycleVoA Value { get; }
    public MutualCycleVoB(MutualCycleVoA v) { Value = v; }
}

public sealed class SampleMapper {}
";
        var comp = CreateCompilation(code, filePath: "FactoryGate.cs");
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var longType = comp.GetSpecialType(SpecialType.System_Int64);
        var mapperSymbol = comp.GetTypeByMetadataName("SampleMapper")!;
        var loc = mapperSymbol.Locations[0];
        var methods = new List<IMethodSymbol>();

        // Valid Create factory: direct (int -> ValidCreateStructVo) & inner narrowing (long -> ValidCreateStructVo)
        var validCreateType = comp.GetTypeByMetadataName("ValidCreateStructVo")!;
        var nullableGen = comp.GetTypeByMetadataName("System.Nullable`1")!;
        var nullableValidCreateType = nullableGen.Construct(validCreateType);

        var dDirect = new List<DiagnosticInfo>();
        var sDirect = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, validCreateType, methods, dDirect, loc, "DirectP", isStrict: true, compilation: comp, mapperSymbol: mapperSymbol);
        sDirect.Kind.Should().Be(3);
        sDirect.ValuePropertyName.Should().Be("Create");
        sDirect.TargetNullableType.Should().BeNull();
        dDirect.Should().BeEmpty();

        var sDirectNullable = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, nullableValidCreateType, methods, dDirect, loc, "DirectNullP", isStrict: true, compilation: comp, mapperSymbol: mapperSymbol);
        sDirectNullable.Kind.Should().Be(3);
        sDirectNullable.ValuePropertyName.Should().Be("Create");
        sDirectNullable.TargetNullableType.Should().Be("global::ValidCreateStructVo?");

        // Inner conversion (long -> int) + Create factory -> propagates speculative ELM015 diagnostic (kills L572, L581, L583x3)
        var dInner = new List<DiagnosticInfo>();
        var sInner = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longType, validCreateType, methods, dInner, loc, "InnerP", isStrict: false, compilation: comp, mapperSymbol: mapperSymbol);
        sInner.Kind.Should().Be(3);
        sInner.ValuePropertyName.Should().Be("Create");
        sInner.TargetNullableType.Should().BeNull();
        dInner.Should().ContainSingle(d => d.Id == "ELM015");

        var dInnerNull = new List<DiagnosticInfo>();
        var sInnerNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longType, nullableValidCreateType, methods, dInnerNull, loc, "InnerNullP", isStrict: false, compilation: comp, mapperSymbol: mapperSymbol);
        sInnerNull.Kind.Should().Be(3);
        sInnerNull.ValuePropertyName.Should().Be("Create");
        sInnerNull.TargetNullableType.Should().Be("global::ValidCreateStructVo?");
        dInnerNull.Should().ContainSingle(d => d.Id == "ELM015");

        // All 5 negative Create decoys must return Unsupported AND emit ELM002 with FilePath (kills all 5 L186 mutants, L543, L672, L679)
        string[] negativeFactoryTypes =
        {
            "VoWrongReturnCreate",
            "VoPrivateCreate",
            "VoWrongArityCreate",
            "VoWrongMethodNameStatic",
            "VoInstanceCreateOnly"
        };

        foreach (string negName in negativeFactoryTypes)
        {
            var negType = comp.GetTypeByMetadataName(negName)!;
            var diagWithFile = new List<DiagnosticInfo>();
            var res = ConversionStrategyFactory.GetConversionStrategy(
                strType, negType, methods, diagWithFile, loc, negName, isStrict: true, compilation: comp, mapperSymbol: mapperSymbol);
            res.Should().BeOfType<ConversionStrategy.Unsupported>($"because {negName} has no valid public static Create(string) returning itself");
            diagWithFile.Should().ContainSingle(d => d.Id == "ELM002");
            diagWithFile[0].FilePath.Should().Be("FactoryGate.cs");
        }

        // ELM002 with Location.None -> empty FilePath (kills L679:54) + inner conversion missing factory (kills L586:58)
        var longNoFactory = comp.GetTypeByMetadataName("LongNoFactoryVo")!;
        var diagInnerMissing = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            intType, longNoFactory, methods, diagInnerMissing, Location.None, "MissingInner", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        diagInnerMissing.Should().ContainSingle(d => d.Id == "ELM002");
        diagInnerMissing[0].FilePath.Should().Be("");

        // Mutual ValueObject cycle terminates via activePairs and returns Unsupported (kills L253 [NoCoverage])
        var cycleA = comp.GetTypeByMetadataName("MutualCycleVoA")!;
        var diagCycle = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(cycleA, intType, methods, diagCycle, Location.None, "CycleSrc", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        ConversionStrategyFactory.GetConversionStrategy(intType, cycleA, methods, diagCycle, Location.None, "CycleDst", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
    }

    [Fact]
    public void GetConversionStrategy_WhenNullableCombinationsAcrossBuiltinCastVoAndCrossMapper_ShouldPopulateTargetNullableTypeAndDiagnostics()
    {
        string code = @"
#nullable enable
using System;
using System.Collections.Generic;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class ValueObjectAttribute : Attribute {}

public struct CastStructTarget
{
    public int X;
    public static explicit operator CastStructTarget(int v) => new CastStructTarget { X = v };
}

[ValueObject]
public readonly struct IntCtorVo
{
    public int Value { get; }
    public IntCtorVo(int value) { Value = value; }
}

[ValueObject]
public readonly struct LongCtorVo
{
    public long Value { get; }
    public LongCtorVo(long value) { Value = value; }
}

[ValueObject]
public readonly struct StringCtorVo
{
    public string Value { get; }
    public StringCtorVo(string value) { Value = value; }
}

[ValueObject]
public sealed class NullableListVo
{
    public List<string>? Items { get; }
    public NullableListVo(List<string>? items) { Items = items; }
}

[ValueObject]
public sealed class NonNullListVo
{
    public List<string> Items { get; }
    public NonNullListVo(List<string> items) { Items = items; }
}

public struct CrossSrc { public int A; }
public struct CrossDst { public int B; }

public sealed class Holder
{
    public Guid NonNullGuid { get; set; }
    public Guid? NullGuid { get; set; }
    public string NonNullString { get; set; } = """";
    public string? NullString { get; set; }
    public List<string> NonNullList { get; set; } = new();
    public DateTime NonNullDateTime { get; set; }
}

public sealed class CrossMapper
{
    public CrossDst? MapRelaxedFirst(CrossSrc? s) => default;
    public CrossDst MapExactSecond(CrossSrc s) => default;
}
";
        var comp = CreateCompilation(code);
        var nullableGen = comp.GetTypeByMetadataName("System.Nullable`1")!;
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var longType = comp.GetSpecialType(SpecialType.System_Int64);
        var nullInt = nullableGen.Construct(intType);
        var holder = comp.GetTypeByMetadataName("Holder")!;
        var nonNullGuid = GetPropType(holder, "NonNullGuid");
        var nullGuid = GetPropType(holder, "NullGuid");
        var nonNullStr = GetPropType(holder, "NonNullString");
        var nonNullList = GetPropType(holder, "NonNullList");
        var nonNullDt = GetPropType(holder, "NonNullDateTime");
        var methods = new List<IMethodSymbol>();

        // 1. BuiltinConversion single-side nullable combinations (kills L451, L457x2, L458)
        var bcSrcNullOnly = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            nullGuid, nonNullStr, methods, new List<DiagnosticInfo>(), Location.None, "G1", isStrict: true);
        bcSrcNullOnly.IsSourceNullable.Should().BeTrue();
        bcSrcNullOnly.IsTargetNullable.Should().BeFalse();
        bcSrcNullOnly.TargetNullableType.Should().BeNull();

        var bcDstNullOnly = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            nonNullStr, nullGuid, methods, new List<DiagnosticInfo>(), Location.None, "G2", isStrict: true);
        bcDstNullOnly.IsSourceNullable.Should().BeFalse();
        bcDstNullOnly.IsTargetNullable.Should().BeTrue();
        bcDstNullOnly.TargetNullableType.Should().Be("global::System.Guid?");
        bcDstNullOnly.TargetIsValueType.Should().BeTrue();

        // 2. Explicit cast operator (Kind == 2) non-nullable vs nullable target (kills L494x3)
        var castTarget = comp.GetTypeByMetadataName("CastStructTarget")!;
        var nullCastTarget = nullableGen.Construct(castTarget);

        var sCastNonNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, castTarget, methods, new List<DiagnosticInfo>(), Location.None, "Cast1", isStrict: true);
        sCastNonNull.Kind.Should().Be(2);
        sCastNonNull.TargetNullableType.Should().BeNull();

        var sCastNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, nullCastTarget, methods, new List<DiagnosticInfo>(), Location.None, "Cast2", isStrict: true);
        sCastNull.Kind.Should().Be(2);
        sCastNull.TargetNullableType.Should().Be("global::CastStructTarget?");

        // 3. VO wrap direct ctor (Kind == 0) & inner narrowing ctor (kills L525x3, L556, L567x3)
        var intVo = comp.GetTypeByMetadataName("IntCtorVo")!;
        var nullIntVo = nullableGen.Construct(intVo);

        var sVoDirectNonNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, intVo, methods, new List<DiagnosticInfo>(), Location.None, "Vo1", isStrict: true);
        sVoDirectNonNull.Kind.Should().Be(0);
        sVoDirectNonNull.TargetNullableType.Should().BeNull();

        var sVoDirectNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intType, nullIntVo, methods, new List<DiagnosticInfo>(), Location.None, "Vo2", isStrict: true);
        sVoDirectNull.Kind.Should().Be(0);
        sVoDirectNull.TargetNullableType.Should().Be("global::IntCtorVo?");

        var diagVoInner1 = new List<DiagnosticInfo>();
        var sVoInnerNonNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longType, intVo, methods, diagVoInner1, Location.None, "Vo3", isStrict: false);
        sVoInnerNonNull.Kind.Should().Be(0);
        sVoInnerNonNull.TargetNullableType.Should().BeNull();
        diagVoInner1.Should().ContainSingle(d => d.Id == "ELM015");

        var diagVoInner2 = new List<DiagnosticInfo>();
        var sVoInnerNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longType, nullIntVo, methods, diagVoInner2, Location.None, "Vo4", isStrict: false);
        sVoInnerNull.Kind.Should().Be(0);
        sVoInnerNull.TargetNullableType.Should().Be("global::IntCtorVo?");
        diagVoInner2.Should().ContainSingle(d => d.Id == "ELM015");

        // 4. VO unwrap on source (Kind == 1) (kills L607, L619x3, L623, L628, L630, L641x3)
        var nullListVo = comp.GetTypeByMetadataName("NullableListVo")!;
        var nonNullListVo = comp.GetTypeByMetadataName("NonNullListVo")!;

        // NullableListVo (List<string>?) -> List<string> must clone via EnumerableMapping, NOT DirectAssignment (kills L607)
        var sUnwrapNullList = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            nullListVo, nonNullList, methods, new List<DiagnosticInfo>(), Location.None, "Ul1", isStrict: true);
        sUnwrapNullList.Kind.Should().Be(1);
        sUnwrapNullList.InnerStrategy.Should().BeOfType<ConversionStrategy.EnumerableMapping>();

        var sUnwrapNonNullList = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            nonNullListVo, nonNullList, methods, new List<DiagnosticInfo>(), Location.None, "Ul2", isStrict: true);
        sUnwrapNonNullList.Kind.Should().Be(1);
        sUnwrapNonNullList.InnerStrategy.Should().BeOfType<ConversionStrategy.DirectAssignment>();

        // IntCtorVo -> int and IntCtorVo -> int? (kills L619x3)
        var sUnwrapDirectNonNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intVo, intType, methods, new List<DiagnosticInfo>(), Location.None, "Ud1", isStrict: true);
        sUnwrapDirectNonNull.TargetNullableType.Should().BeNull();

        var sUnwrapDirectNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            intVo, nullInt, methods, new List<DiagnosticInfo>(), Location.None, "Ud2", isStrict: true);
        sUnwrapDirectNull.TargetNullableType.Should().Be("int?");

        // StringCtorVo -> Guid? preserves target nullability on inner BuiltinConversion (kills L623)
        var strVo = comp.GetTypeByMetadataName("StringCtorVo")!;
        var sUnwrapToNullGuid = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            strVo, nullGuid, methods, new List<DiagnosticInfo>(), Location.None, "Ug1", isStrict: true);
        var innerGuidBc = (ConversionStrategy.BuiltinConversion)sUnwrapToNullGuid.InnerStrategy;
        innerGuidBc.IsTargetNullable.Should().BeTrue();
        innerGuidBc.TargetNullableType.Should().Be("global::System.Guid?");

        // StringCtorVo -> DateTime (unsupported inner conversion) returns Unsupported (kills L628)
        ConversionStrategyFactory.GetConversionStrategy(
            strVo, nonNullDt, methods, new List<DiagnosticInfo>(), Location.None, "Udt", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        // LongCtorVo -> int and LongCtorVo -> int? propagates ELM015 and TargetNullableType (kills L630, L641x3)
        var longVo = comp.GetTypeByMetadataName("LongCtorVo")!;
        var diagUnwrapNarrow1 = new List<DiagnosticInfo>();
        var sUnwrapNarrowNonNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longVo, intType, methods, diagUnwrapNarrow1, Location.None, "Un1", isStrict: false);
        sUnwrapNarrowNonNull.TargetNullableType.Should().BeNull();
        diagUnwrapNarrow1.Should().ContainSingle(d => d.Id == "ELM015");

        var diagUnwrapNarrow2 = new List<DiagnosticInfo>();
        var sUnwrapNarrowNull = (ConversionStrategy.ValueObjectMapping)ConversionStrategyFactory.GetConversionStrategy(
            longVo, nullInt, methods, diagUnwrapNarrow2, Location.None, "Un2", isStrict: false);
        sUnwrapNarrowNull.TargetNullableType.Should().Be("int?");
        diagUnwrapNarrow2.Should().ContainSingle(d => d.Id == "ELM015");

        // 5. Cross-mapper exact match priority over relaxed nullable match + TargetNullableType (kills L648, L665x3)
        var crossSrc = comp.GetTypeByMetadataName("CrossSrc")!;
        var crossDst = comp.GetTypeByMetadataName("CrossDst")!;
        var nullCrossDst = nullableGen.Construct(crossDst);
        var crossMapper = comp.GetTypeByMetadataName("CrossMapper")!;
        var crossMethods = new List<IMethodSymbol>
        {
            crossMapper.GetMembers("MapRelaxedFirst").OfType<IMethodSymbol>().Single(),
            crossMapper.GetMembers("MapExactSecond").OfType<IMethodSymbol>().Single()
        };

        var mmiExact = (ConversionStrategy.MapMethodInvocation)ConversionStrategyFactory.GetConversionStrategy(
            crossSrc, crossDst, crossMethods, new List<DiagnosticInfo>(), Location.None, "Cm1", isStrict: true);
        mmiExact.MethodName.Should().Be("MapExactSecond");
        mmiExact.TargetNullableType.Should().BeNull();

        var mmiNullDst = (ConversionStrategy.MapMethodInvocation)ConversionStrategyFactory.GetConversionStrategy(
            crossSrc, nullCrossDst, crossMethods, new List<DiagnosticInfo>(), Location.None, "Cm2", isStrict: true);
        mmiNullDst.IsTargetNullable.Should().BeTrue();
        mmiNullDst.TargetNullableType.Should().Be("global::CrossDst?");
    }

    // SECTION 4: Diagnostics FilePath (Decimal ELM025, Narrowing ELM015,
    //            String->Enum ELM016, Temporal ELM030), [Flags] Enums, Masks,
    //            and Extended Numerics (UInt128, Int128, nint, nuint, Half)

    [Fact]
    public void GetConversionStrategy_WhenBuiltinDiagnosticsEmittedWithSourceTreeVsLocationNone_ShouldPopulateExactFilePath()
    {
        string code = @"
public enum DiagTargetEnum { Alpha = 1 }
public sealed class Marker {}
";
        var comp = CreateCompilation(code, filePath: "BuiltinDiagnostics.cs");
        var loc = comp.GetTypeByMetadataName("Marker")!.Locations[0];
        var decType = comp.GetSpecialType(SpecialType.System_Decimal);
        var dblType = comp.GetSpecialType(SpecialType.System_Double);
        var longType = comp.GetSpecialType(SpecialType.System_Int64);
        var intType = comp.GetSpecialType(SpecialType.System_Int32);
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var enumType = comp.GetTypeByMetadataName("DiagTargetEnum")!;
        var dtoType = comp.GetTypeByMetadataName("System.DateTimeOffset")!;
        var dtType = comp.GetTypeByMetadataName("System.DateTime")!;
        var methods = new List<IMethodSymbol>();

        // ELM025 (decimal -> double): SourceTree FilePath vs Location.None (kills L733:21 & L733:54)
        var dDecFile = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(decType, dblType, methods, dDecFile, loc, "DecP", isStrict: false);
        dDecFile.Should().ContainSingle(d => d.Id == "ELM025");
        dDecFile[0].FilePath.Should().Be("BuiltinDiagnostics.cs");

        var dDecNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(decType, dblType, methods, dDecNone, Location.None, "DecP", isStrict: false);
        dDecNone.Should().ContainSingle(d => d.Id == "ELM025");
        dDecNone[0].FilePath.Should().Be("");

        // ELM015 (long -> int): Location.None vs FilePath (kills L749:50)
        var dNarNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(longType, intType, methods, dNarNone, Location.None, "NarP", isStrict: false);
        dNarNone.Should().ContainSingle(d => d.Id == "ELM015");
        dNarNone[0].FilePath.Should().Be("");

        // ELM016 (string -> enum): Location.None vs FilePath (kills L1011:50)
        var dStrEnumNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(strType, enumType, methods, dStrEnumNone, Location.None, "EnumP", isStrict: false);
        dStrEnumNone.Should().ContainSingle(d => d.Id == "ELM016");
        dStrEnumNone[0].FilePath.Should().Be("");

        // ELM030 (DateTimeOffset -> DateTime): SourceTree FilePath vs Location.None (kills L1074:17 & L1074:50)
        var dTempFile = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(dtoType, dtType, methods, dTempFile, loc, "TempP", isStrict: true);
        dTempFile.Should().ContainSingle(d => d.Id == "ELM030");
        dTempFile[0].FilePath.Should().Be("BuiltinDiagnostics.cs");

        var dTempNone = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(dtoType, dtType, methods, dTempNone, Location.None, "TempP", isStrict: true);
        dTempNone.Should().ContainSingle(d => d.Id == "ELM030");
        dTempNone[0].FilePath.Should().Be("");
    }

    [Fact]
    public void GetConversionStrategy_WhenFlagsEnumsWithHighBitUlongOverlappingMasksAndAsymmetricFlags_ShouldComputeExactBitwiseStrategies()
    {
        string code = @"
using System;

namespace CustomNs
{
    [AttributeUsage(AttributeTargets.Enum)]
    public sealed class FlagsAttribute : Attribute {}
}

// High-bit 64-bit [Flags] enums (> Int32.MaxValue so mutating underlying type to Int32 throws OverflowException!)
[Flags]
public enum SrcUlongFlags : ulong
{
    None = 0UL,
    Read = 1UL,
    HighBit = 1UL << 40,
    ReadAndHigh = (1UL << 40) | 1UL
}

[Flags]
public enum DstUlongFlags : ulong
{
    None = 0UL,
    Read = 1UL,
    HighBit = 1UL << 40
}

// Overlapping composite flags where |= yields 0x3UL while ^= yields 0x0UL!
[Flags]
public enum SrcCompositeFlags : uint
{
    Read = 1U,
    Write = 2U,
    ReadWrite = 3U
}

[Flags]
public enum DstCompositeFlagsSameVal : uint
{
    Read = 1U,
    Write = 2U,
    ReadWrite = 3U
}

[Flags]
public enum DstCompositeFlagsDiffVal : uint
{
    Read = 10U,
    Write = 20U,
    ReadWrite = 30U
}

[Flags]
public enum DstMissingBitFlags : uint
{
    Read = 1U
}

// Non-[Flags] enums for asymmetric checks & fake FlagsAttribute checks
public enum NonFlagsWithCompositeValue
{
    Read = 1,
    Write = 2,
    Three = 3
}

public enum NonFlagsDiffVal
{
    Read = 10,
    Write = 20,
    ReadWrite = 30
}

[CustomNs.Flags]
public enum FakeNamespaceFlagsEnum
{
    Alpha = 1
}

[Obsolete]
public enum SystemObsoleteNonFlagsEnum
{
    Beta = 1
}

public enum IdenticalSrcEnum { Alpha = 1, Beta = 2 }
public enum IdenticalDstEnum { Alpha = 1, Beta = 2 }
";
        var comp = CreateCompilation(code);
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var methods = new List<IMethodSymbol>();

        var srcUlong = comp.GetTypeByMetadataName("SrcUlongFlags")!;
        var dstUlong = comp.GetTypeByMetadataName("DstUlongFlags")!;
        var srcComp = comp.GetTypeByMetadataName("SrcCompositeFlags")!;
        var dstCompSame = comp.GetTypeByMetadataName("DstCompositeFlagsSameVal")!;
        var dstCompDiff = comp.GetTypeByMetadataName("DstCompositeFlagsDiffVal")!;
        var dstMissingBit = comp.GetTypeByMetadataName("DstMissingBitFlags")!;
        var nonFlagsThree = comp.GetTypeByMetadataName("NonFlagsWithCompositeValue")!;
        var nonFlagsDiff = comp.GetTypeByMetadataName("NonFlagsDiffVal")!;

        // 1. High-bit ulong [Flags] ByValue strict: ReadAndHigh ((1UL<<40)|1UL) is covered by DstUlongFlags mask (kills L770, L771, L792 negate, L795x3, L1136)
        var dUlongByVal = new List<DiagnosticInfo>();
        var sUlongByVal = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            srcUlong, dstUlong, methods, dUlongByVal, Location.None, "Uf1", isStrict: true, enumStrategy: 1);
        dUlongByVal.Should().BeEmpty();
        sUlongByVal.ExpressionTemplate.Should().Contain("(ulong)").And.Contain("0x10000000001UL");

        // 2. String -> ulong [Flags] enum (kills L1023 & L1136)
        var sStrToUlongFlags = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            strType, dstUlong, methods, new List<DiagnosticInfo>(), Location.None, "Uf2", isStrict: false);
        sStrToUlongFlags.ExpressionTemplate.Should().Contain("(ulong)").And.Contain("0x10000000001UL");

        // 3. Overlapping composite flags (1 | 2 | 3 == 0x3UL, whereas 1 ^ 2 ^ 3 == 0x0UL!) (kills L782, L911, L1027)
        var sCompByVal = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            srcComp, dstCompSame, methods, new List<DiagnosticInfo>(), Location.None, "Cf1", isStrict: true, enumStrategy: 1);
        sCompByVal.ExpressionTemplate.Should().Contain("0x3UL");

        var sCompByName = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            srcComp, dstCompDiff, methods, new List<DiagnosticInfo>(), Location.None, "Cf2", isStrict: true, enumStrategy: 0);
        sCompByName.ExpressionTemplate.Should().Contain("0x3UL").And.Contain("var _f");

        var sStrToComp = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            strType, dstCompSame, methods, new List<DiagnosticInfo>(), Location.None, "Cf3", isStrict: false);
        sStrToComp.ExpressionTemplate.Should().Contain("0x3UL");

        // 4. [Flags] ByValue strict when bit IS missing in destination mask -> emits ELM014 & returns Unsupported
        var dMissingBit = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            srcComp, dstMissingBit, methods, dMissingBit, Location.None, "Cf4", isStrict: true, enumStrategy: 1)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        dMissingBit.Should().Contain(d => d.Id == "ELM014");

        // 5. Asymmetric non-[Flags] source (Three = 3) -> [Flags] target { Read = 1, Write = 2 } in ByValue strict MUST fail with ELM014 (kills L792 ||)
        var dstTwoBitsCode = "[System.Flags] public enum DstTwoBits { Read = 1, Write = 2 }";
        var compTwo = CreateCompilation(code + "\n" + dstTwoBitsCode);
        var srcNonFlags2 = compTwo.GetTypeByMetadataName("NonFlagsWithCompositeValue")!;
        var dstTwoBits = compTwo.GetTypeByMetadataName("DstTwoBits")!;
        var dAsymByVal = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(
            srcNonFlags2, dstTwoBits, methods, dAsymByVal, Location.None, "Asym1", isStrict: true, enumStrategy: 1)
            .Should().BeOfType<ConversionStrategy.Unsupported>();
        dAsymByVal.Should().ContainSingle(d => d.Id == "ELM014");

        // 6. Asymmetric [Flags] -> non-[Flags] in ByName mode MUST emit member switch, NOT bitwise _f decomposition (kills L899 ||)
        var sAsymByName = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            srcComp, nonFlagsDiff, methods, new List<DiagnosticInfo>(), Location.None, "Asym2", isStrict: true, enumStrategy: 0);
        sAsymByName.ExpressionTemplate.Should().Contain("_unmatched").And.NotContain("var _f");

        // 7. Gate 1 explicitEnumValues empty vs non-empty dictionary (kills L892)
        var idSrc = comp.GetTypeByMetadataName("IdenticalSrcEnum")!;
        var idDst = comp.GetTypeByMetadataName("IdenticalDstEnum")!;

        var sEmptyExplicit = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            idSrc, idDst, methods, new List<DiagnosticInfo>(), Location.None, "Id1", isStrict: true, enumStrategy: 0,
            explicitEnumValues: new Dictionary<string, string>());
        sEmptyExplicit.ExpressionTemplate.Should().Be("(global::IdenticalDstEnum)({0})");

        var sNonEmptyExplicit = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            idSrc, idDst, methods, new List<DiagnosticInfo>(), Location.None, "Id2", isStrict: true, enumStrategy: 0,
            explicitEnumValues: new Dictionary<string, string> { ["Alpha"] = "Alpha" });
        sNonEmptyExplicit.ExpressionTemplate.Should().Contain("switch");

        // 8. HasFlagsAttribute namespace & attribute-name verification (kills L1098 && -> ||)
        var fakeNsFlags = comp.GetTypeByMetadataName("FakeNamespaceFlagsEnum")!;
        var sysObsoleteEnum = comp.GetTypeByMetadataName("SystemObsoleteNonFlagsEnum")!;

        var sFakeFlagsToStr = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            fakeNsFlags, strType, methods, new List<DiagnosticInfo>(), Location.None, "Fk1", isStrict: true);
        sFakeFlagsToStr.ExpressionTemplate.Should().Contain("nameof(global::FakeNamespaceFlagsEnum.Alpha)");

        var sSysObsoleteToStr = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            sysObsoleteEnum, strType, methods, new List<DiagnosticInfo>(), Location.None, "Fk2", isStrict: true);
        sSysObsoleteToStr.ExpressionTemplate.Should().Contain("nameof(global::SystemObsoleteNonFlagsEnum.Beta)");
    }

    [Fact]
    public void GetConversionStrategy_WhenExtendedNumericsNIntNUIntInt128UInt128AndHalf_ShouldApplyExactWideningAndNarrowing()
    {
        string code = @"
using System;

public sealed class NumericMatrixHolder
{
    public ulong U64 { get; set; }
    public long I64 { get; set; }
    public int I32 { get; set; }
    public nint NInt { get; set; }
    public nuint NUInt { get; set; }
    public Int128 I128 { get; set; }
    public UInt128 U128 { get; set; }
    public Half HalfVal { get; set; }
    public float F32 { get; set; }
    public double F64 { get; set; }
    public decimal Dec { get; set; }
}
";
        var comp = CreateCompilation(code);
        var holder = comp.GetTypeByMetadataName("NumericMatrixHolder")!;
        var methods = new List<IMethodSymbol>();

        var u64 = GetPropType(holder, "U64");
        var i64 = GetPropType(holder, "I64");
        var i32 = GetPropType(holder, "I32");
        var nintType = GetPropType(holder, "NInt");
        var nuintType = GetPropType(holder, "NUInt");
        var i128 = GetPropType(holder, "I128");
        var u128 = GetPropType(holder, "U128");
        var half = GetPropType(holder, "HalfVal");
        var f32 = GetPropType(holder, "F32");
        var f64 = GetPropType(holder, "F64");
        var dec = GetPropType(holder, "Dec");

        // Implicit widenings -> DirectAssignment with 0 diagnostics (kills L1184, L1215, L1217x2, L1219x3)
        (ITypeSymbol Src, ITypeSymbol Dst, string Label)[] widenings =
        {
            (u64, i128, "ulong -> Int128"),
            (u64, u128, "ulong -> UInt128"),
            (u64, dec, "ulong -> decimal"),
            (nintType, i64, "nint -> long"),
            (nintType, i128, "nint -> Int128"),
            (nintType, dec, "nint -> decimal"),
            (nuintType, u64, "nuint -> ulong"),
            (nuintType, i128, "nuint -> Int128"),
            (nuintType, u128, "nuint -> UInt128"),
            (nuintType, dec, "nuint -> decimal")
        };

        foreach (var (src, dst, label) in widenings)
        {
            var diag = new List<DiagnosticInfo>();
            var strategy = ConversionStrategyFactory.GetConversionStrategy(src, dst, methods, diag, Location.None, label, isStrict: true);
            strategy.Should().BeOfType<ConversionStrategy.DirectAssignment>($"because {label} is an implicit widening conversion");
            diag.Should().BeEmpty();
        }

        // Half -> float / double explicit widening (0 diagnostics, BuiltinConversion)
        var dHalf = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(half, f32, methods, dHalf, Location.None, "HalfToFloat", isStrict: true)
            .Should().BeOfType<ConversionStrategy.BuiltinConversion>();
        ConversionStrategyFactory.GetConversionStrategy(half, f64, methods, dHalf, Location.None, "HalfToDouble", isStrict: true)
            .Should().BeOfType<ConversionStrategy.BuiltinConversion>();
        dHalf.Should().BeEmpty();

        // UInt128 -> int narrowing -> checked BuiltinConversion + ELM015
        var dU128Narrow = new List<DiagnosticInfo>();
        var sU128Narrow = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            u128, i32, methods, dU128Narrow, Location.None, "U128ToInt", isStrict: false);
        sU128Narrow.ExpressionTemplate.Should().StartWith("checked((");
        dU128Narrow.Should().ContainSingle(d => d.Id == "ELM015");

        // decimal -> Half -> ELM025 precision loss
        var dDecToHalf = new List<DiagnosticInfo>();
        ConversionStrategyFactory.GetConversionStrategy(dec, half, methods, dDecToHalf, Location.None, "DecToHalf", isStrict: false)
            .Should().BeOfType<ConversionStrategy.BuiltinConversion>();
        dDecToHalf.Should().ContainSingle(d => d.Id == "ELM025");
    }

    // SECTION 5: End-to-End Compilation & Runtime Verification via MapperGenerator

    [Fact]
    public void EmitAndExecute_WhenMappingFrozenImmutableCollectionsFlagsEnumsValueObjectsAndExtendedNumerics_ShouldCompileAndExecuteCorrectly()
    {
        string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using EricksonLopez.Mapper;

namespace GateRuntimeSuite
{
    [Flags]
    public enum SourcePerms : ulong
    {
        None = 0UL,
        Read = 1UL,
        Write = 2UL,
        ReadWrite = 3UL,
        High = 1UL << 40
    }

    [Flags]
    public enum TargetPerms : ulong
    {
        None = 0UL,
        Read = 10UL,
        Write = 20UL,
        ReadWrite = 30UL,
        High = 1UL << 42
    }

    [ValueObject]
    public readonly struct AccountCode
    {
        public string Value { get; }
        private AccountCode(string value) { Value = value; }
        public static AccountCode Create(string value) => new AccountCode(value);
    }

    public interface IAuditedBase
    {
        [MapperIgnore]
        string InternalSecret { get; }

        string VisibleTag { get; }
    }

    public sealed class SourcePayload : IAuditedBase
    {
        public string InternalSecret { get; set; } = ""top-secret"";
        public string VisibleTag { get; set; } = ""public-tag"";
        public string IgnoredRoot { get; set; } = ""ignored"";
        public FrozenDictionary<string, int> FrozenScores { get; set; } = FrozenDictionary<string, int>.Empty;
        public FrozenSet<string> FrozenTags { get; set; } = FrozenSet<string>.Empty;
        public ImmutableDictionary<string, int> ImmScores { get; set; } = ImmutableDictionary<string, int>.Empty;
        public IImmutableSet<int> ImmNumbers { get; set; } = ImmutableHashSet<int>.Empty;
        public List<int> RawItems { get; set; } = new();
        public SourcePerms Perms { get; set; }
        public string Code { get; set; } = """";
        public AccountCode? OptionalAccount { get; set; }
        public nint NativeSigned { get; set; }
        public nuint NativeUnsigned { get; set; }
        public ulong LargeUnsigned { get; set; }
    }

    public sealed class TargetPayload
    {
        public string VisibleTag { get; set; } = """";
        public Dictionary<string, long> FrozenScores { get; set; } = new();
        public HashSet<string> FrozenTags { get; set; } = new();
        public Dictionary<string, long> ImmScores { get; set; } = new();
        public IImmutableSet<int> ImmNumbers { get; set; } = ImmutableHashSet<int>.Empty;
        public ReadOnlyCollection<long> RawItems { get; set; } = new(new List<long>());
        public TargetPerms Perms { get; set; }
        public AccountCode Code { get; set; }
        public string? OptionalAccount { get; set; }
        public Int128 NativeSigned { get; set; }
        public UInt128 NativeUnsigned { get; set; }
        public UInt128 LargeUnsigned { get; set; }
    }

    [Mapper]
    public partial class GateRuntimeMapper
    {
        [MapIgnoreSource(""IgnoredRoot"")]
        public partial TargetPayload Map(SourcePayload source);
    }
}
";
        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("GateRuntimeSuite.GateRuntimeMapper")!;
            var srcType = assembly.GetType("GateRuntimeSuite.SourcePayload")!;
            var accountCodeType = assembly.GetType("GateRuntimeSuite.AccountCode")!;
            var srcPermsType = assembly.GetType("GateRuntimeSuite.SourcePerms")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic payload = Activator.CreateInstance(srcType)!;

            var caseInsensitiveDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Alpha"] = 7 };
            payload.FrozenScores = caseInsensitiveDict.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
            payload.FrozenTags = new[] { "TagOne" }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
            payload.ImmScores = ImmutableDictionary<string, int>.Empty.Add("K1", 99);
            var sharedImmSet = (IImmutableSet<int>)ImmutableHashSet.Create(1, 2, 3);
            payload.ImmNumbers = sharedImmSet;
            payload.RawItems = new List<int> { 10, 20 };
            payload.Perms = (dynamic)Enum.ToObject(srcPermsType, (1UL << 40) | 1UL);
            payload.Code = "ACC-900";
            payload.OptionalAccount = (dynamic)accountCodeType.GetMethod("Create")!.Invoke(null, new object[] { "OPT-123" })!;
            payload.NativeSigned = (nint)(-42);
            payload.NativeUnsigned = (nuint)128;
            payload.LargeUnsigned = ulong.MaxValue;

            dynamic result = mapper.Map(payload);

            ((string)result.VisibleTag).Should().Be("public-tag");
            ((Dictionary<string, long>)result.FrozenScores).Comparer.Should().Be(StringComparer.OrdinalIgnoreCase);
            ((Dictionary<string, long>)result.FrozenScores)["ALPHA"].Should().Be(7L);
            ((HashSet<string>)result.FrozenTags).Comparer.Should().Be(StringComparer.OrdinalIgnoreCase);
            ((HashSet<string>)result.FrozenTags).Contains("TAGONE").Should().BeTrue();
            ((Dictionary<string, long>)result.ImmScores)["K1"].Should().Be(99L);
            ReferenceEquals((object)result.ImmNumbers, sharedImmSet).Should().BeTrue();
            ((ReadOnlyCollection<long>)result.RawItems).Should().Equal(10L, 20L);
            ((ulong)result.Perms).Should().Be((1UL << 42) | 10UL);
            ((string)result.Code.Value).Should().Be("ACC-900");
            ((string?)result.OptionalAccount).Should().Be("OPT-123");
            ((Int128)result.NativeSigned).Should().Be((Int128)(-42));
            ((UInt128)result.NativeUnsigned).Should().Be((UInt128)128);
            ((UInt128)result.LargeUnsigned).Should().Be((UInt128)ulong.MaxValue);
        });
    }

    [Fact]
    public void GetConversionStrategy_WhenAllEightFlagsUnderlyingTypesAndZeroOnlyFlags_ShouldFormatExactUnderlyingMasks()
    {
        string code = @"
using System;

[Flags] public enum F_SByte : sbyte { None = 0, Neg = -2, One = 1 }
[Flags] public enum F_Byte : byte { None = 0, One = 1, High = 0x80 }
[Flags] public enum F_Int16 : short { None = 0, Neg = -4, One = 1 }
[Flags] public enum F_UInt16 : ushort { None = 0, One = 1, High = 0x8000 }
[Flags] public enum F_Int32 : int { None = 0, Neg = -8, One = 1 }
[Flags] public enum F_UInt32 : uint { None = 0, One = 1U, High = 0x80000000U }
[Flags] public enum F_Int64 : long { None = 0L, Neg = -16L, One = 1L }
[Flags] public enum F_UInt64 : ulong { None = 0UL, One = 1UL, High = 0x8000000000000000UL }

[Flags] public enum ZeroOnlySrc : byte { None = 0 }
[Flags] public enum ZeroOnlyDst : ushort { None = 0, Extra = 4 }
";
        var comp = CreateCompilation(code);
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var methods = new List<IMethodSymbol>();

        (string TypeName, string Keyword)[] expectations =
        {
            ("F_SByte", "sbyte"),
            ("F_Byte", "byte"),
            ("F_Int16", "short"),
            ("F_UInt16", "ushort"),
            ("F_Int32", "int"),
            ("F_UInt32", "uint"),
            ("F_Int64", "long"),
            ("F_UInt64", "ulong")
        };

        foreach (var (typeName, keyword) in expectations)
        {
            var enumSym = comp.GetTypeByMetadataName(typeName)!;
            var bc = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
                strType, enumSym, methods, new List<DiagnosticInfo>(), Location.None, typeName, isStrict: false);
            bc.ExpressionTemplate.Should().Contain($"({keyword})_ev").And.Contain("0x").And.Contain("UL");
        }

        // Zero-only [Flags] ByName -> default(Target) guard when nonZeroPairs.Count == 0
        var zeroSrc = comp.GetTypeByMetadataName("ZeroOnlySrc")!;
        var zeroDst = comp.GetTypeByMetadataName("ZeroOnlyDst")!;
        var zeroByName = (ConversionStrategy.BuiltinConversion)ConversionStrategyFactory.GetConversionStrategy(
            zeroSrc, zeroDst, methods, new List<DiagnosticInfo>(), Location.None, "ZeroF", isStrict: true, enumStrategy: 0);
        zeroByName.ExpressionTemplate.Should().Contain("(byte)_f").And.Contain("default(global::ZeroOnlyDst)");
    }

    [Fact]
    public void GetConversionStrategy_WhenDictionaryOrSetKeyNullabilityDiffers_ShouldDisablePreserveComparer()
    {
        string code = @"
#nullable enable
using System.Collections.Frozen;
using System.Collections.Generic;

public sealed class NullKeyHolder
{
    public Dictionary<string?, int> SrcNullableKeyDict { get; set; } = new();
    public Dictionary<string, long> DstNonNullKeyDict { get; set; } = new();
    public FrozenSet<string?> SrcNullableFrozenSet { get; set; } = FrozenSet<string?>.Empty;
    public HashSet<string> DstNonNullHashSet { get; set; } = new();
}
";
        var comp = CreateCompilation(code);
        var holder = comp.GetTypeByMetadataName("NullKeyHolder")!;
        var methods = new List<IMethodSymbol>();

        var dDict = new List<DiagnosticInfo>();
        var dm = (ConversionStrategy.DictionaryMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcNullableKeyDict"),
            GetPropType(holder, "DstNonNullKeyDict"),
            methods, dDict, Location.None, "DictNullKey", isStrict: false);
        dm.PreserveComparer.Should().BeFalse();
        dDict.Should().ContainSingle(d => d.Id == "ELM004");

        var dSet = new List<DiagnosticInfo>();
        var em = (ConversionStrategy.EnumerableMapping)ConversionStrategyFactory.GetConversionStrategy(
            GetPropType(holder, "SrcNullableFrozenSet"),
            GetPropType(holder, "DstNonNullHashSet"),
            methods, dSet, Location.None, "SetNullElem", isStrict: false);
        em.PreserveComparer.Should().BeFalse();
        dSet.Should().ContainSingle(d => d.Id == "ELM004");
    }

    [Fact]
    public void GetConversionStrategy_WhenEntityIdAritiesAndInheritedValueObjectMembers_ShouldResolveSupportedShapesOnly()
    {
        string code = @"
using System;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class ValueObjectAttribute : Attribute {}

public interface IEntityId {}
public interface IEntityId<TValue> {}
public interface IEntityId<TSelf, TValue> {}
public interface IEntityId<T1, T2, T3> {}

public readonly struct NonGenericEntityId : IEntityId
{
    public Guid Value { get; }
    public NonGenericEntityId(Guid value) { Value = value; }
}

public readonly struct OneArgEntityId : IEntityId<Guid>
{
    public Guid Value { get; }
    public OneArgEntityId(Guid value) { Value = value; }
}

public readonly struct TwoArgEntityId : IEntityId<TwoArgEntityId, Guid>
{
    public Guid Value { get; }
    public TwoArgEntityId(Guid value) { Value = value; }
}

public readonly struct ThreeArgInvalidEntityId : IEntityId<ThreeArgInvalidEntityId, Guid, int>
{
    public Guid Value { get; }
    public ThreeArgInvalidEntityId(Guid value) { Value = value; }
}

public abstract class BaseValueHolder
{
    public virtual string Value { get; }
    protected BaseValueHolder(string value) { Value = value; }
    public string this[int i] => Value;
    public string WriteOnly { set {} }
    public string PrivateGetter { private get; set; } = """";
}

[ValueObject]
public sealed class DerivedInheritedVo : BaseValueHolder
{
    public override string Value => base.Value;
    public DerivedInheritedVo(string value) : base(value) {}
}
";
        var comp = CreateCompilation(code);
        var guidType = comp.GetTypeByMetadataName("System.Guid")!;
        var strType = comp.GetSpecialType(SpecialType.System_String);
        var methods = new List<IMethodSymbol>();
        var diagnostics = new List<DiagnosticInfo>();

        foreach (string validEntityId in new[] { "NonGenericEntityId", "OneArgEntityId", "TwoArgEntityId" })
        {
            var sym = comp.GetTypeByMetadataName(validEntityId)!;
            ConversionStrategyFactory.GetConversionStrategy(guidType, sym, methods, diagnostics, Location.None, validEntityId, isStrict: true)
                .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
        }

        var invalidThreeArg = comp.GetTypeByMetadataName("ThreeArgInvalidEntityId")!;
        ConversionStrategyFactory.GetConversionStrategy(guidType, invalidThreeArg, methods, diagnostics, Location.None, "ThreeArg", isStrict: true)
            .Should().BeOfType<ConversionStrategy.Unsupported>();

        var derivedVo = comp.GetTypeByMetadataName("DerivedInheritedVo")!;
        ConversionStrategyFactory.GetConversionStrategy(strType, derivedVo, methods, diagnostics, Location.None, "DerivedVo", isStrict: true)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
        ConversionStrategyFactory.GetConversionStrategy(derivedVo, strType, methods, diagnostics, Location.None, "DerivedVoRev", isStrict: true)
            .Should().BeOfType<ConversionStrategy.ValueObjectMapping>();
    }

    [Fact]
    public void RunGenerator_WhenEndToEndMemberResolutionAndDiagnosticPipelinesTriggered_ShouldReportExpectedDiagnostics()
    {
        // 1. Linear interface shadowing succeeds without ambiguity, while [MapProperty] unresolvable segment emits ELM027 on attribute line
        string badMapPropSource = @"
using EricksonLopez.Mapper;

namespace GateDiagSuite
{
    public sealed class Src { public int Id { get; set; } }
    public sealed class Dst { public int Id { get; set; } public string City { get; set; } = """"; }

    [Mapper]
    public partial class BadPathMapper
    {
        [MapProperty(""Address.Missing.City"", ""City"")]
        public partial Dst Map(Src source);
    }
}
";
        var (diagsBadPath, _) = GeneratorTestHelper.RunGeneratorSimple(badMapPropSource);
        diagsBadPath.Should().Contain(d => d.Id == "ELM027");

        // 2. Diamond interface ambiguity emits ELM005, whereas linear interface shadowing compiles cleanly with 0 diagnostics
        string linearInterfaceSource = @"
using EricksonLopez.Mapper;

namespace GateLinearSuite
{
    public interface IRoot { int Code { get; } }
    public interface IMid : IRoot { new string Code { get; } }
    public interface ILeaf : IMid { string Name { get; } }

    public sealed class TargetDto
    {
        public string Code { get; set; } = """";
        public string Name { get; set; } = """";
    }

    [Mapper]
    public partial class LinearInterfaceMapper
    {
        public partial TargetDto Map(ILeaf source);
    }
}
";
        var (diagsLinear, _) = GeneratorTestHelper.RunGeneratorWithValidation(linearInterfaceSource);
        diagsLinear.Should().BeEmpty();

        string diamondInterfaceSource = @"
using EricksonLopez.Mapper;

namespace GateDiamondSuite
{
    public interface ILeft { string Code { get; } }
    public interface IRight { string Code { get; } }
    public interface IDiamond : ILeft, IRight {}

    public sealed class TargetDto
    {
        public string Code { get; set; } = """";
    }

    [Mapper]
    public partial class DiamondInterfaceMapper
    {
        public partial TargetDto Map(IDiamond source);
    }
}
";
        var (diagsDiamond, _) = GeneratorTestHelper.RunGeneratorSimple(diamondInterfaceSource);
        diagsDiamond.Should().Contain(d => d.Id == "ELM005");
    }
}
