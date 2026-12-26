// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class AnalyzersMutationKillRound2Tests
{
    private static DiagnosticDescriptor Desc(string id, string format)
        => CodeFixTestHelper.CreateDescriptor(id, format);

    [Fact]
    public void ProviderAndAnalyzerMetadata_WhenInspected_MatchesExactContracts()
    {
        var providers = new (CodeFixProvider Provider, string ExpectedId)[]
        {
            (new AddPartialMappingMethodCodeFixProvider(), "ELM003"),
            (new MapIgnoreCodeFixProvider(), "ELM001"),
            (new MapPropertyCodeFixProvider(), "ELM001"),
            (new MapNullFallbackCodeFixProvider(), "ELM004"),
            (new MapFactoryCodeFixProvider(), "ELM007"),
            (new MakePartialCodeFixProvider(), "ELM012")
        };

        foreach (var (provider, expectedId) in providers)
        {
            provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be(expectedId);
            provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
        }

        var analyzer = new MapperAnalyzer();
        analyzer.SupportedDiagnostics.Should().HaveCount(3);

        MapperAnalyzer.UsesReflection.Id.Should().Be("ELM008");
        MapperAnalyzer.UsesReflection.Title.ToString().Should().Be("Mapper uses reflection");
        MapperAnalyzer.UsesReflection.Category.Should().Be("EricksonLopez.Mapper");
        MapperAnalyzer.UsesReflection.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);
        MapperAnalyzer.UsesReflection.IsEnabledByDefault.Should().BeTrue();

        MapperAnalyzer.UsesDynamic.Id.Should().Be("ELM009");
        MapperAnalyzer.UsesDynamic.Title.ToString().Should().Be("Mapper uses dynamic");
        MapperAnalyzer.UsesDynamic.Category.Should().Be("EricksonLopez.Mapper");
        MapperAnalyzer.UsesDynamic.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);
        MapperAnalyzer.UsesDynamic.IsEnabledByDefault.Should().BeTrue();

        MapperAnalyzer.MustBePartial.Id.Should().Be("ELM012");
        MapperAnalyzer.MustBePartial.Title.ToString().Should().Be("Mapper must be partial");
        MapperAnalyzer.MustBePartial.Category.Should().Be("EricksonLopez.Mapper");
        MapperAnalyzer.MustBePartial.DefaultSeverity.Should().Be(DiagnosticSeverity.Error);
        MapperAnalyzer.MustBePartial.IsEnabledByDefault.Should().BeTrue();
    }

    [Fact]
    public async Task AllSixCodeFixProviders_InvalidIdsTokensAndOutOfBoundsSpans_RegisterNoFixes()
    {
        string source = @"
namespace TestNamespace;
public class Src {}
public class Dst {}
public partial class MyMapper
{
    private int _field;
    public partial Dst Map(Src s);
}";
        int fieldIdx = source.IndexOf("_field", StringComparison.Ordinal);

        var allProviders = new CodeFixProvider[]
        {
            new AddPartialMappingMethodCodeFixProvider(),
            new MapIgnoreCodeFixProvider(),
            new MapPropertyCodeFixProvider(),
            new MapNullFallbackCodeFixProvider(),
            new MapFactoryCodeFixProvider(),
            new MakePartialCodeFixProvider()
        };

        foreach (var provider in allProviders)
        {
            // 1. Wrong diagnostic ID is skipped
            var wrongId = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, source, Desc("ELM999", "Wrong '{0}'"), new TextSpan(fieldIdx, 6), "X");
            wrongId.Should().BeEmpty();

            // 2. Diagnostic on non-method/non-type field token registers 0 fixes
            var wrongToken = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, source, Desc(provider.FixableDiagnosticIds[0], "Msg '{0}' from '{1}' to '{2}' for member '{3}'"),
                new TextSpan(fieldIdx, 6), "A", "B", "C", "D");
            wrongToken.Should().BeEmpty();

            // 3. Out-of-bounds / invalid LinePositionSpan resolves to null
            var oob = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
                provider,
                source,
                _ => new[]
                {
                    Diagnostic.Create(
                        Desc(provider.FixableDiagnosticIds[0], "Cannot convert from 'Src' to 'Dst' for member 'P'"),
                        Location.Create("Test.cs", default(TextSpan), new LinePositionSpan(new LinePosition(200, 0), new LinePosition(200, 1))))
                },
                filePath: "Test.cs");
            oob.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task CodeFixHelpers_BoundariesNullableAndInterfaceHierarchy_BehavesCorrectly()
    {
        string source = "namespace TestNamespace;\npublic interface IBase { int BaseProp { get; } }\npublic interface ISrc : IBase { int DerivedProp { get; } }\npublic class Dst { public int BaseProp { get; set; } public int Unmapped { get; set; } }\npublic partial class MyMapper { public partial Dst Map(ISrc s); }";
        var provider = new MapIgnoreCodeFixProvider();
        string[] lines = source.Split('\n');
        int lastLine = lines.Length - 1;
        int mapCol = lines[lastLine].IndexOf("Map(ISrc", StringComparison.Ordinal);

        // 1. LinePositionSpan boundary checks: out-of-range Start.Line / End.Line / Start.Character / End.Character -> 0 actions
        var invalidSpans = new[]
        {
            new LinePositionSpan(new LinePosition(lastLine + 1, 0), new LinePosition(lastLine + 1, 1)),
            new LinePositionSpan(new LinePosition(lastLine, 0), new LinePosition(lastLine + 1, 1)),
            new LinePositionSpan(new LinePosition(lastLine, lines[lastLine].Length + 5), new LinePosition(lastLine, lines[lastLine].Length + 6)),
            new LinePositionSpan(new LinePosition(lastLine, mapCol), new LinePosition(lastLine, lines[lastLine].Length + 5))
        };

        foreach (var badSpan in invalidSpans)
        {
            var badActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
                provider,
                source,
                _ => new[] { Diagnostic.Create(Desc("ELM001", "Destination member '{0}' is unmapped"), Location.Create("Test.cs", default(TextSpan), badSpan), "Unmapped") },
                filePath: "Test.cs");
            badActions.Should().BeEmpty();
        }

        // 2. Valid empty TextSpan with exact LinePositionSpan resolves cleanly
        var goodActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            provider,
            source,
            _ => new[]
            {
                Diagnostic.Create(
                    Desc("ELM001", "Destination member '{0}' is unmapped"),
                    Location.Create("Test.cs", default(TextSpan), new LinePositionSpan(new LinePosition(lastLine, mapCol), new LinePosition(lastLine, mapCol + 3))),
                    "Unmapped")
            },
            filePath: "Test.cs");
        goodActions.Should().ContainSingle();

        // 3. Dictionary<int, int> (2 type args) is NOT unwrapped by UnwrapNullable, unlike int?
        string dictFallbackSrc = @"
using System.Collections.Generic;
namespace TestNamespace;
public class Src { public Dictionary<int, int>? DictProp { get; set; } public int? IntProp { get; set; } }
public class Dst { public Dictionary<int, int> DictProp { get; set; } = new(); public int IntProp { get; set; } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        int dictMapIdx = dictFallbackSrc.IndexOf("Map(Src", StringComparison.Ordinal);
        var nfProvider = new MapNullFallbackCodeFixProvider();
        var dictActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            nfProvider, dictFallbackSrc, Desc("ELM004", "Nullability mismatch for '{0}': '{1}' to '{2}'"),
            new TextSpan(dictMapIdx, 3), "DictProp", "Dictionary<int, int>?", "Dictionary<int, int>");
        dictActions.Should().ContainSingle();
        dictActions[0].Title.Should().Be("Add [MapNullFallback(\"DictProp\", \"new global::System.Collections.Generic.Dictionary<int, int>()\")]");

        var intActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            nfProvider, dictFallbackSrc, Desc("ELM004", "Nullability mismatch for '{0}': '{1}' to '{2}'"),
            new TextSpan(dictMapIdx, 3), "IntProp", "int?", "int");
        intActions.Should().ContainSingle();
        intActions[0].Title.Should().Be("Add [MapNullFallback(\"IntProp\", \"0\")]");

        // 4. Required field on destination class blocks MapNullFallback unless [SetsRequiredMembers] present
        string reqFieldSrc = @"
namespace TestNamespace;
public class ChildWithReqField { public required int _reqField; }
public class Src { public ChildWithReqField? Child { get; set; } }
public class Dst { public ChildWithReqField Child { get; set; } = default!; }
public partial class MyMapper { public partial Dst Map(Src s); }";
        var reqFieldActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            nfProvider, reqFieldSrc, Desc("ELM004", "Nullability mismatch for '{0}': '{1}' to '{2}'"),
            new TextSpan(reqFieldSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Child", "ChildWithReqField?", "ChildWithReqField");
        reqFieldActions.Should().BeEmpty();
    }

    [Fact]
    public async Task CodeFixProviders_ExistingAndUnrelatedAttributes_FiltersCorrectly()
    {
        // MapFactory: unrelated [MapIgnore] does NOT block; [MapFactory] DOES block
        string factorySrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src {}
public class Dst { public static Dst Create() => new Dst(); }
public partial class MyMapper
{
    [MapIgnore(""X"")]
    public partial Dst MapAllow(Src s);

    [MapFactory(""Other"")]
    public partial Dst MapBlock(Src s);
}";
        var factoryProvider = new MapFactoryCodeFixProvider();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            factoryProvider, factorySrc, Desc("ELM007", "Ambiguous '{0}'"),
            new TextSpan(factorySrc.IndexOf("MapAllow(", StringComparison.Ordinal), 8), "Dst"))
            .Should().ContainSingle();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            factoryProvider, factorySrc, Desc("ELM007", "Ambiguous '{0}'"),
            new TextSpan(factorySrc.IndexOf("MapBlock(", StringComparison.Ordinal), 8), "Dst"))
            .Should().BeEmpty();

        // MapIgnore: [MapFactory] allows required property; explicit parameterless ctor without [SetsRequiredMembers] blocks required property
        string ignoreReqSrc = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src {}
public class DstNoSets { public required int Req { get; set; } public DstNoSets() { } }
public class DstWithPrivateSets { public required int Req { get; set; } [SetsRequiredMembers] private DstWithPrivateSets() { Req = 1; } public DstWithPrivateSets() { } }
public partial class MyMapper
{
    [MapIgnore(""Other"")]
    public partial DstNoSets MapNoSets(Src s);
    public partial DstWithPrivateSets MapPrivateSets(Src s);
}";
        var ignoreProvider = new MapIgnoreCodeFixProvider();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, ignoreReqSrc, Desc("ELM001", "Unmapped '{0}'"),
            new TextSpan(ignoreReqSrc.IndexOf("MapNoSets(", StringComparison.Ordinal), 9), "Req"))
            .Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, ignoreReqSrc, Desc("ELM001", "Unmapped '{0}'"),
            new TextSpan(ignoreReqSrc.IndexOf("MapPrivateSets(", StringComparison.Ordinal), 14), "Req"))
            .Should().BeEmpty();

        // MapProperty: [MapIgnoreSource("Other")] does NOT block "Target"; [MapIgnore("X")] does NOT block
        string propFilterSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Target { get; set; } }
public class Dst { public int Target { get; set; } }
public partial class MyMapper
{
    [MapIgnore(""X"")]
    [MapIgnoreSource(""Other"")]
    public partial Dst Map(Src s);
}";
        var propActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapPropertyCodeFixProvider(), propFilterSrc, Desc("ELM001", "Unmapped '{0}'"),
            new TextSpan(propFilterSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Target");
        propActions.Should().ContainSingle();
        propActions[0].Title.Should().Be("Add [MapProperty(\"Target\", \"Target\")]");
        propActions[0].EquivalenceKey.Should().Be("MapProperty_Target_Target");
    }

    [Fact]
    public async Task MapPropertyCodeFixProvider_TierOrderingAndTokenBoundaries_RanksCandidatesAccurately()
    {
        // Side-by-side flat vs flattened pairs in EVERY tier (0 vs 1, 3 vs 4, 5 vs 6, 7 vs 8)
        string source = @"
namespace TestNamespace;
public class TierNode
{
    public string Email { get; set; } = """";
    public string AlphaTag { get; set; } = """";
    public string node_token { get; set; } = """";
    public string Cutsomer { get; set; } = """";
}
public class Src
{
    public string TierNodeEmail { get; set; } = """";
    public string TagBox { get; set; } = """";
    public string id2_label { get; set; } = """";
    public string Cutsomer { get; set; } = """";
    public TierNode TierNode { get; set; } = new();
    public string IdValue { get; set; } = """";
    public string a__b_ { get; set; } = """";
    public string Abcd { get; set; } = """";
}
public class Dst
{
    public string TierNodeEmail { get; set; } = """";
    public string Tag { get; set; } = """";
    public string Token { get; set; } = """";
    public string Customer { get; set; } = """";
    public string Id { get; set; } = """";
    public string Abce { get; set; } = """";
    public string B { get; set; } = """";
}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();

        // Tier 0 (TierNodeEmail) strictly before Tier 1 (TierNode.Email)
        var t01 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM001", "'{0}'"), new TextSpan(mapIdx, 3), "TierNodeEmail");
        t01.Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_TierNodeEmail_TierNodeEmail", "MapProperty_TierNode.Email_TierNodeEmail");

        // Tier 3 (TagBox: substring at IndexOf == 0) strictly before Tier 4 (TierNode.AlphaTag)
        var t34 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM001", "'{0}'"), new TextSpan(mapIdx, 3), "Tag");
        t34.Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_TagBox_Tag", "MapProperty_TierNode.AlphaTag_Tag");

        // Tier 5/6 token overlap: flat vs flattened
        string tokSource = @"
namespace TestNamespace;
public class Inner { public string shared_flat { get; set; } = """"; }
public class Src { public string shared_value { get; set; } = """"; public Inner Inner { get; set; } = new(); }
public class Dst { public string shared_label { get; set; } = """"; }
public partial class MyMapper { public partial Dst Map(Src s); }";
        var t56 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, tokSource, Desc("ELM001", "'{0}'"),
            new TextSpan(tokSource.IndexOf("Map(Src", StringComparison.Ordinal), 3), "shared_label");
        t56.Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_shared_value_shared_label", "MapProperty_Inner.shared_flat_shared_label");

        // Tier 7 (Cutsomer) strictly before Tier 8 (TierNode.Cutsomer)
        var t78 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM001", "'{0}'"), new TextSpan(mapIdx, 3), "Customer");
        t78.Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_Cutsomer_Customer", "MapProperty_TierNode.Cutsomer_Customer");

        // minLen == 2 ("Id" inside "IdValue" at IndexOf == 0) matches
        var minLen2 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM001", "'{0}'"), new TextSpan(mapIdx, 3), "Id");
        minLen2.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_IdValue_Id");

        // maxLen == 4 ("Abcd" vs "Abce", Levenshtein == 1) matches
        var maxLen4 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM001", "'{0}'"), new TextSpan(mapIdx, 3), "Abce");
        maxLen4.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Abcd_Abce");
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_InvalidSidesBfsAndPointers_HandlesAllBoundaries()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string source = @"
using System.Collections.Generic;
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class L2 { private class L2Secret {} private L2Secret Hit { get; set; } = new(); public L3 Deep { get; set; } = new(); }
public class L3 { private class L3Secret {} private L3Secret TooDeep { get; set; } = new(); }
public class L1 { public L2 Mid = new(); }
public class Src { public L1 Top { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);

        // Single-side void / Error rejection (kills || -> &&)
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), "void", "SubDst", "P")).Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), "SubSrc", "void", "P")).Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), "NoSuchType", "SubDst", "P")).Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), "SubSrc", "NoSuchType", "P")).Should().BeEmpty();

        // BFS depth 2 member inspection + speculative lookup resolve nested types cleanly
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), "TestNamespace.L2.L2Secret", "SubDst", "P")).Should().ContainSingle();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"), new TextSpan(mapIdx, 3), ")((", "SubDst", "P")).Should().BeEmpty();

        // Dictionary<int, string> (2-arg generic) + int* (pointer)
        var dictActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(mapIdx, 3), "SubSrc", "Dictionary<int, string>", "P");
        dictActions.Should().ContainSingle();
        var dictOps = await dictActions[0].GetOperationsAsync(CancellationToken.None);
        var dictDoc = dictOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await dictDoc.GetTextAsync()).ToString().Should().Contain("MapDictionaryOfIntAndString");

        var ptrActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(mapIdx, 3), "SubSrc", "int*", "P");
        ptrActions.Should().ContainSingle();
        var ptrOps = await ptrActions[0].GetOperationsAsync(CancellationToken.None);
        var ptrDoc = ptrOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await ptrDoc.GetTextAsync()).ToString().Should().Contain("MapIntPtr");

        // ExtractTypes adjacent quotes boundary checks (kills +1 / -1 off-by-one mutants)
        var extracted = AddPartialMappingMethodCodeFixProvider.ExtractTypes("from 'A'to 'B'for member 'C'");
        extracted.Should().NotBeNull();
        extracted!.Value.sourceType.Should().Be("A");
        extracted.Value.destType.Should().Be("B");
        extracted.Value.memberName.Should().Be("C");
    }

    [Fact]
    public async Task MakePartialCodeFixProvider_WhenOuterAlreadyPartial_FixesInnerDeclarationOnly()
    {
        // Outer IS already partial, Inner is NOT partial -> Any(!partial) == true, All(!partial) == false!
        string source = @"
namespace TestNamespace;
public partial class AlreadyPartialOuter
{
    public class NonPartialInner { }
}";
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MakePartialCodeFixProvider(),
            source,
            MapperAnalyzer.MustBePartial,
            new TextSpan(source.IndexOf("NonPartialInner", StringComparison.Ordinal), 15),
            "NonPartialInner");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Make class partial");
        actions[0].EquivalenceKey.Should().Be("Make class partial");
        var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
        var doc = ops.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await doc.GetTextAsync()).ToString().Should().Contain("public partial class NonPartialInner");
    }

    [Fact]
    public async Task MapperAnalyzer_SafeTypeMembersAndFormatterServices_DistinguishesAllowedVsForbidden()
    {
        // 1. Safe System.Type methods/properties & non-[Mapper] class with reflection/dynamic -> 0 diagnostics!
        string safeAndNonMapper = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
using System;

[EricksonLopez.Mapper.Mapper]
public partial class SafeTypeMapper
{
    public bool InspectType()
    {
        Type t = typeof(int);
        _ = t.ToString();
        _ = t.Equals(typeof(long));
        _ = Type.GetTypeCode(t);
        _ = t.GetHashCode();
        _ = t.FullName;
        return t.IsPublic;
    }
}

public class NonMapperAllowed
{
    private dynamic _d = 1;
    public object Run() => Activator.CreateInstance<object>();
}";
        var safeTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = safeAndNonMapper.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        await safeTest.RunAsync();

        // 2. FormatterServices + [UnsafeAccessor] on class method + MemberInfo.FullName + dynamic local member/indexer access
        string forbiddenCode = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

public class Target { private int _x; }
public class DynSource { public static dynamic GetDyn() => new object(); }

[EricksonLopez.Mapper.Mapper]
public partial class AuditMapper
{
    [{|#0:UnsafeAccessor(UnsafeAccessorKind.Field, Name = ""_x"")|}]
    private static extern ref int AccessX(Target t);

    public void Check()
    {
        _ = {|#1:FormatterServices.GetUninitializedObject(typeof(Target))|};
        {|#2:dynamic|} d = 1;
        _ = d.Foo;
        _ = d[0];
        _ = {|#3:DynSource.GetDyn().Prop|};
        _ = {|#4:DynSource.GetDyn()[0]|};
        _ = {|#5:typeof(int).Name|};
    }
}";
        var forbiddenTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = forbiddenCode.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesReflection).WithLocation(0));
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesReflection).WithLocation(1));
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(2));
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(3));
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(4));
        forbiddenTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesReflection).WithLocation(5));
        await forbiddenTest.RunAsync();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_ShadowedNamespaceAndSpecialTypes_ResolvesCorrectly()
    {
        // Shadow 'Outer' inside TestNamespace so GetSpeculativeTypeInfo fails AND nested '+' prevents GetTypeByMetadataName,
        // forcing ONLY BFS traversal (arrays, generics, tuples, fields, properties, constructors) to resolve Outer.Container.Item!
        string bfsOnlySrc = @"
using System.Collections.Generic;
public class Outer
{
    public class Container
    {
        public class ArrItem {}
        public class GenItem {}
        public class TupleItem {}
        public class CtorItem {}
    }
}

namespace TestNamespace
{
    public class Outer {}
    public class DstItem {}
    public class Src
    {
        public global::Outer.Container.ArrItem[] Arr { get; set; } = System.Array.Empty<global::Outer.Container.ArrItem>();
        public List<global::Outer.Container.GenItem> Gen { get; set; } = new();
        public (global::Outer.Container.TupleItem, int) Tup { get; set; }
        public Src(global::Outer.Container.CtorItem ctorItem) { }
    }
    public class Dst { public DstItem Item { get; set; } = new(); }
    public partial class MyMapper { public partial Dst Map(Src s); }
}";
        var provider = new AddPartialMappingMethodCodeFixProvider();
        int mapIdx = bfsOnlySrc.IndexOf("Map(Src", StringComparison.Ordinal);

        foreach (string item in new[] { "ArrItem", "GenItem", "TupleItem", "CtorItem" })
        {
            var fullName = $"Outer.Container.{item}";
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, bfsOnlySrc, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
                new TextSpan(mapIdx, 3), fullName, "DstItem", "Item");
            actions.Should().ContainSingle($"Shadowed namespace must be resolved via BFS for {fullName}");
            actions[0].Title.Should().Be($"Add partial mapping method for global::{fullName} → DstItem");
        }

        // Single-Fact verification of all SpecialType mappings + SanitizeIdentifier dot/whitespace + struct container rejection
        string specialSrc = @"
namespace TestNamespace;
public class Src {}
public class Dst {}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int sIdx = specialSrc.IndexOf("Map(Src", StringComparison.Ordinal);

        var specialPairs = new (string TypeExpr, string ExpectedMethod)[]
        {
            ("bool", "MapBool"),
            ("byte", "MapByte"),
            ("sbyte", "MapSByte"),
            ("short", "MapShort"),
            ("ushort", "MapUShort"),
            ("int", "MapInt"),
            ("uint", "MapUInt"),
            ("long", "MapLong"),
            ("ulong", "MapULong"),
            ("float", "MapFloat"),
            ("double", "MapDouble"),
            ("decimal", "MapDecimal"),
            ("char", "MapChar"),
            ("string", "MapString"),
            ("object", "MapObject"),
            ("int[]", "MapIntArray"),
            ("int*", "MapIntPtr")
        };

        foreach (var (typeExpr, expectedMethod) in specialPairs)
        {
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, specialSrc, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
                new TextSpan(sIdx, 3), "Src", typeExpr, "P");
            actions.Should().ContainSingle($"Expected method for {typeExpr}");
            var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
            var doc = ops.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
            var docText = (await doc.GetTextAsync()).ToString();
            docText.Should().Contain($"public partial {typeExpr} {expectedMethod}(Src source);");
        }

        AddPartialMappingMethodCodeFixProvider.ExtractTypes("from 'A' to '   ' for member 'C'").Should().BeNull();
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("My.Ns.CustomType").Should().Be("MyNsCustomType");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("List<System.Int32>").Should().Be("ListOfSystemInt32");

        // Plain struct container rejected
        string plainStruct = "namespace TestNamespace; public class SubSrc {} public class SubDst {} public struct MyStruct { public void Map() {} }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, plainStruct, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(plainStruct.IndexOf("Map(", StringComparison.Ordinal), 3), "SubSrc", "SubDst", "P"))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task MapNullFallback_AllTypesAndEdgeCasesInSingleFact_KillsTheoryAndBranchMutants()
    {
        var provider = new MapNullFallbackCodeFixProvider();

        var cases = new (string TargetType, string ExpectedFallback)[]
        {
            ("bool", "false"),
            ("byte", "0"),
            ("sbyte", "0"),
            ("short", "0"),
            ("ushort", "0"),
            ("int", "0"),
            ("uint", "0"),
            ("long", "0L"),
            ("ulong", "0UL"),
            ("float", "0f"),
            ("double", "0d"),
            ("decimal", "0m"),
            ("char", "(char)0"),
            ("string", "string.Empty"),
            ("int[]", "global::System.Array.Empty<int>()"),
            ("System.Guid", "global::System.Guid.Empty"),
            ("System.DateTime", "global::System.DateTime.MinValue"),
            ("System.DateTimeOffset", "global::System.DateTimeOffset.MinValue"),
            ("System.TimeSpan", "global::System.TimeSpan.Zero"),
            ("System.DateOnly", "global::System.DateOnly.MinValue"),
            ("System.TimeOnly", "global::System.TimeOnly.MinValue"),
            ("System.Collections.Generic.IList<int>", "new global::System.Collections.Generic.List<int>()"),
            ("System.Collections.Immutable.ImmutableArray<int>", "global::System.Collections.Immutable.ImmutableArray<int>.Empty"),
            ("System.Collections.Immutable.ImmutableList<int>", "global::System.Collections.Immutable.ImmutableList<int>.Empty"),
            ("System.Collections.Immutable.ImmutableHashSet<int>", "global::System.Collections.Immutable.ImmutableHashSet<int>.Empty")
        };

        foreach (var (targetType, expectedFallback) in cases)
        {
            string src = $@"
using System;
namespace TestNamespace;
public class Source {{ public object? Prop {{ get; set; }} }}
public class Dest {{ public {targetType} Prop {{ get; set; }} = default!; }}
public partial class MyMapper
{{
    [Obsolete(""Prop"")]
    public partial Dest Map(Source s);
}}";
            int mapIdx = src.IndexOf("Map(Source", StringComparison.Ordinal);
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, src, Desc("ELM004", "Nullability mismatch for '{0}': '{1}' to '{2}'"),
                new TextSpan(mapIdx, 3), "Prop", "object?", targetType);
            actions.Should().ContainSingle($"Fallback missing for {targetType}");
            actions[0].Title.Should().Be($"Add [MapNullFallback(\"Prop\", \"{expectedFallback}\")]");
            actions[0].EquivalenceKey.Should().Be("MapNullFallback_Prop");
            var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
            var doc = ops.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
            (await doc.GetTextAsync()).ToString().Should().Contain($"[EricksonLopez.Mapper.MapNullFallback(\"Prop\", \"{expectedFallback}\")]");
        }

        // Delegate destination unfixable; global::GlobalStruct uses global:: without namespace; Zero enum byte/sbyte/short/ushort
        string delegateSrc = @"
using System;
namespace TestNamespace;
public class Source { public Action? Callback { get; set; } }
public class Dest { public Action Callback { get; set; } = () => {}; }
public partial class MyMapper { public partial Dest Map(Source s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, delegateSrc, Desc("ELM004", "'{0}' '{1}' '{2}'"),
            new TextSpan(delegateSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3), "Callback", "Action?", "Action"))
            .Should().BeEmpty();

        string globalStructSrc = @"
public struct GlobalStruct { public int A; }
public class Source { public GlobalStruct? Item { get; set; } }
public class Dest { public GlobalStruct Item { get; set; } }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var gsActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, globalStructSrc, Desc("ELM004", "'{0}' '{1}' '{2}'"),
            new TextSpan(globalStructSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3), "Item", "GlobalStruct?", "GlobalStruct");
        gsActions.Should().ContainSingle();
        gsActions[0].Title.Should().Be("Add [MapNullFallback(\"Item\", \"default(global::GlobalStruct)\")]");

        foreach (string underlying in new[] { "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong" })
        {
            string enumSrc = $@"
namespace TestNamespace;
public enum E : {underlying} {{ Zero = 0, One = 1 }}
public class Source {{ public E? S {{ get; set; }} }}
public class Dest {{ public E S {{ get; set; }} }}
public partial class MyMapper {{ public partial Dest Map(Source s); }}";
            var ea = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, enumSrc, Desc("ELM004", "'{0}' '{1}' '{2}'"),
                new TextSpan(enumSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3), "S", "E?", "E");
            ea.Should().ContainSingle();
            ea[0].Title.Should().Be("Add [MapNullFallback(\"S\", \"global::TestNamespace.E.Zero\")]");
        }
    }

    [Fact]
    public async Task MapPropertyAndMapIgnore_FilterOrderAndTokenizerEdges_BehavesCorrectly()
    {
        // 1. MapProperty: [Obsolete("Target")] on method must NOT trigger MapIgnoreSource filter!
        string ignoreFilterSrc = @"
using System;
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Target { get; set; } }
public class Dst { public int Target { get; set; } }
public partial class MyMapper
{
    [Obsolete(""Target"")]
    [MapIgnoreSource]
    public partial Dst Map(Src s);
}";
        var propProvider = new MapPropertyCodeFixProvider();
        var obsActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            propProvider, ignoreFilterSrc, Desc("ELM001", "'{0}'"),
            new TextSpan(ignoreFilterSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Target");
        obsActions.Should().ContainSingle();

        // 2. MapProperty: Address.City (Tier 2 flattened leaf) strictly beats CitySuffix (Tier 3 substring)
        // AND MyVeryLongTagProperty (Tier 3, len 21) strictly beats A.TagX (Tier 4, len 6)
        // AND MyVeryLongSharedTokenProperty (Tier 5, len 29) strictly beats A.shared_b (Tier 6, len 10)
        // AND IndexOf == 0 for both destName.IndexOf(target) and fullOrCombinedName.IndexOf(destName)
        string orderSrc = @"
namespace TestNamespace;
public class A { public string TagX { get; set; } = """"; public string shared_b { get; set; } = """"; }
public class Address { public string City { get; set; } = """"; public string Street { get; set; } = """"; }
public class Src
{
    public Address Address { get; set; } = new();
    public string CitySuffix { get; set; } = """";
    public A A { get; set; } = new();
    public string MyVeryLongTagProperty { get; set; } = """";
    public string MyVeryLongSharedTokenProperty { get; set; } = """";
    public string Email { get; set; } = """";
    public string __lead { get; set; } = """";
    public string trail_ { get; set; } = """";
    public string A1B { get; set; } = """";
    public string Ab_Cd { get; set; } = """";
    public string Abcd { get; set; } = """";
    public string MnoPqrStu { get; set; } = """";
}
public class Dst
{
    public string City { get; set; } = """";
    public string Tag { get; set; } = """";
    public string SharedValue { get; set; } = """";
    public string EmailAddress { get; set; } = """";
    public string AddressStr { get; set; } = """";
    public string lead { get; set; } = """";
    public string trail { get; set; } = """";
    public string B { get; set; } = """";
    public string Ab_Ef { get; set; } = """";
    public string Abef { get; set; } = """";
    public string VwxKlmNoz { get; set; } = """";
}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int oIdx = orderSrc.IndexOf("Map(Src", StringComparison.Ordinal);

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "City"))
            .Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_Address.City_City", "MapProperty_CitySuffix_City");

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "Tag"))
            .Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_MyVeryLongTagProperty_Tag", "MapProperty_A.TagX_Tag");

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "SharedValue"))
            .Select(a => a.EquivalenceKey).Should().ContainInOrder("MapProperty_MyVeryLongSharedTokenProperty_SharedValue", "MapProperty_A.shared_b_SharedValue");

        // destName.IndexOf(targetForSubstring) == 0 ("EmailAddress".IndexOf("Email") == 0)
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "EmailAddress"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Email_EmailAddress");

        // fullOrCombinedName.IndexOf("Address") == 0 ("AddressStreet".IndexOf("Address") == 0)
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "Address"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Address.Street_Address");

        // 2-char token "Ab" in Ab_Cd matches Ab_Ef
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "Ab_Ef"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Ab_Cd_Ab_Ef");

        // Levenshtein dist=2 on 4-char ("Abcd" vs "Abef") rejected (maxDist == 1); dist=9 on 9-char ("MnoPqrStu" vs "VwxKlmNoz") rejected (maxDist == 2)
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "Abef"))
            .Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "VwxKlmNoz"))
            .Should().BeEmpty();

        // Tokenizer edges (__lead, trail_, A1B)
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "lead"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty___lead_lead");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, orderSrc, Desc("ELM001", "'{0}'"), new TextSpan(oIdx, 3), "trail"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_trail__trail");

        // 3. MapIgnore: [Obsolete("Create")] must NOT pretend to be [MapFactory] on required property!
        string ignoreObsSrc = @"
using System;
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } }
public partial class MyMapper
{
    [Obsolete(""Create"")]
    public partial Dst Map(Src s);
}";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapIgnoreCodeFixProvider(), ignoreObsSrc, Desc("ELM001", "'{0}'"),
            new TextSpan(ignoreObsSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().BeEmpty();

        // MapIgnore on [Obsolete("Extra")] when Extra is optional STILL registers and does not treat Obsolete as MapIgnore
        string ignoreOptSrc = @"
using System;
namespace TestNamespace;
public class Src {}
public class Dst { public int Extra { get; set; } }
public partial class MyMapper
{
    [Obsolete(""Extra"")]
    public partial Dst Map(Src s);
}";
        var optIgnore = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapIgnoreCodeFixProvider(), ignoreOptSrc, Desc("ELM001", "'{0}'"),
            new TextSpan(ignoreOptSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Extra");
        optIgnore.Should().ContainSingle();
        optIgnore[0].Title.Should().Be("Add [MapIgnore(\"Extra\")]");
        optIgnore[0].EquivalenceKey.Should().Be("MapIgnore_Extra");
    }

    [Fact]
    public async Task MapperAnalyzer_PartialOuterRecordAndSafeOperations_ReportsExpectedDiagnostics()
    {
        string safeAndPartialNested = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
using System;

public record DummyRecord(int X);
public class CustomObj { public int Value { get; set; } }

public partial class PartialOuter
{
    [EricksonLopez.Mapper.Mapper]
    public partial class ValidInnerMapper
    {
        public string SafeOps(CustomObj obj)
        {
            var r = new DummyRecord(1);
            _ = new CustomObj().Value;
            _ = string.Empty;
            Func<int, string> conv = Convert.ToString;
            _ = typeof(int).IsValueType;
            _ = typeof(int).Namespace;
            return conv(r.X) + obj.Value;
        }
    }
}";
        var test = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = safeAndPartialNested.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        await test.RunAsync();

        // Exception-free non-duplicate ELM009 check: local dynamic parameter emits ONLY 1 diagnostic on declaration, NOT on d.Bar()!
        string singleDynParam = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
[EricksonLopez.Mapper.Mapper]
public partial class SingleDynMapper
{
    public void Call({|#0:dynamic|} d)
    {
        {|#1:d.Bar()|};
        _ = d.Prop;
        _ = d[0];
    }
}";
        var dynTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = singleDynParam.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        dynTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(0));
        dynTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(1));
        await dynTest.RunAsync();

        // System.Reflection.AssemblyName object creation emits ELM008; System.TypeLoadException does NOT
        string objCreation = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
[EricksonLopez.Mapper.Mapper]
public partial class ObjCreationMapper
{
    public void Run()
    {
        _ = new System.TypeLoadException(""ok"");
        _ = {|#0:new System.Reflection.AssemblyName(""bad"")|};
    }
}";
        var objTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = objCreation.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        objTest.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesReflection).WithLocation(0));
        await objTest.RunAsync();
    }

    [Fact]
    public async Task Round4_CodeFixHelpers_InterfaceGetAllPropertiesAndLineZeroExactLengthBoundaries()
    {
        // 1. GetAllProperties on IDerived : IBase discovers BaseProp on IBase (kills L133/L134 Concat() -> Except())
        string ifaceDstSrc = @"
namespace TestNamespace;
public interface IBaseDst { string BaseProp { get; } }
public interface IDerivedDst : IBaseDst { string DerivedProp { get; } }
public class Src { public string? BaseProp { get; set; } }
public partial class MyMapper { public partial IDerivedDst Map(Src s); }";
        int mapIdx = ifaceDstSrc.IndexOf("Map(Src", StringComparison.Ordinal);
        var nfActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            ifaceDstSrc,
            Desc("ELM004", "Nullability mismatch for '{0}': '{1}' to '{2}'"),
            new TextSpan(mapIdx, 3),
            "BaseProp", "string?", "string");
        nfActions.Should().ContainSingle();
        nfActions[0].Title.Should().Be("Add [MapNullFallback(\"BaseProp\", \"string.Empty\")]");

        // 2. Single-line source with Start.Line == 0, End.Line == 0, and exact SpanIncludingLineBreak.Length boundary (kills L33-36)
        string singleLine = "namespace T; public class S {} public class D { public int X { get; set; } } public partial class M { public partial D Map(S s); }";
        int col = singleLine.IndexOf("Map(S", StringComparison.Ordinal);
        var lineZeroActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            new MapIgnoreCodeFixProvider(),
            singleLine,
            _ => new[]
            {
                Diagnostic.Create(
                    Desc("ELM001", "Destination member '{0}' is unmapped"),
                    Location.Create("Test.cs", default(TextSpan), new LinePositionSpan(new LinePosition(0, col), new LinePosition(0, col + 3))),
                    "X")
            },
            filePath: "Test.cs");
        lineZeroActions.Should().ContainSingle();

        // Exact line length boundary (End.Character == singleLine.Length -> valid; singleLine.Length + 1 -> invalid)
        var exactEndActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            new MapIgnoreCodeFixProvider(),
            singleLine,
            _ => new[]
            {
                Diagnostic.Create(
                    Desc("ELM001", "Destination member '{0}' is unmapped"),
                    Location.Create("Test.cs", default(TextSpan), new LinePositionSpan(new LinePosition(0, col), new LinePosition(0, singleLine.Length))),
                    "X")
            },
            filePath: "Test.cs");
        exactEndActions.Should().ContainSingle();

        var pastEndActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            new MapIgnoreCodeFixProvider(),
            singleLine,
            _ => new[]
            {
                Diagnostic.Create(
                    Desc("ELM001", "Destination member '{0}' is unmapped"),
                    Location.Create("Test.cs", default(TextSpan), new LinePositionSpan(new LinePosition(0, col), new LinePosition(0, singleLine.Length + 1))),
                    "X")
            },
            filePath: "Test.cs");
        pastEndActions.Should().BeEmpty();
    }

    [Fact]
    public async Task Round4_MapperAnalyzer_FullDescriptorContractsAndDynamicReceiverMutants()
    {
        // Assert every DiagnosticDescriptor property so string/bool mutators on descriptors are killed
        MapperAnalyzer.UsesReflection.MessageFormat.ToString().Should().Be("Mapper uses reflection which violates AOT-First principles");
        MapperAnalyzer.UsesReflection.IsEnabledByDefault.Should().BeTrue();
        MapperAnalyzer.UsesReflection.Category.Should().Be("EricksonLopez.Mapper");

        MapperAnalyzer.UsesDynamic.MessageFormat.ToString().Should().Be("Mapper uses dynamic which violates AOT-First principles");
        MapperAnalyzer.UsesDynamic.IsEnabledByDefault.Should().BeTrue();
        MapperAnalyzer.UsesDynamic.Category.Should().Be("EricksonLopez.Mapper");

        MapperAnalyzer.MustBePartial.MessageFormat.ToString().Should().Be("Mapper class '{0}' must be declared as partial");
        MapperAnalyzer.MustBePartial.IsEnabledByDefault.Should().BeTrue();
        MapperAnalyzer.MustBePartial.Category.Should().Be("EricksonLopez.Mapper");

        // Dynamic member access & invocation on external dynamic source
        string dynCases = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
public class DynProvider { public static dynamic Get() => 1; }

[EricksonLopez.Mapper.Mapper]
public partial class DynEdgeMapper
{
    public void Run()
    {
        _ = {|#0:DynProvider.Get().Value|};
    }
}";
        var test = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = dynCases.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        test.ExpectedDiagnostics.Add(new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(0));
        await test.RunAsync();
    }

    [Fact]
    public async Task Round4_MapIgnoreAndMapNullFallback_KillsConstructorFirstOrDefaultAnyToAllAndRequiredMutants()
    {
        var ignoreProvider = new MapIgnoreCodeFixProvider();

        // 1. ELM001 for constructor-only parameter (GetAllProperties.FirstOrDefault returns null, NOT First() exception) -> still registers
        string ctorOnlySrc = @"
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public Dst(int ctorOnly) { } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        var ctorOnlyActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, ctorOnlySrc, Desc("ELM001", "Destination member '{0}' is unmapped"),
            new TextSpan(ctorOnlySrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "ctorOnly");
        ctorOnlyActions.Should().ContainSingle();
        ctorOnlyActions[0].Title.Should().Be("Add [MapIgnore(\"ctorOnly\")]");

        // 2. [MapFactory("Create")] alongside [Obsolete] on method -> Any() == true, All() == false -> MUST allow ignoring required prop!
        string factoryPlusObsolete = @"
using System;
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } public static Dst Create() => new Dst { Req = 1 }; }
public partial class MyMapper
{
    [Obsolete]
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}";
        var factoryObsActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, factoryPlusObsolete, Desc("ELM001", "'{0}'"),
            new TextSpan(factoryPlusObsolete.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req");
        factoryObsActions.Should().ContainSingle();

        // 3. Required prop with ONLY parameterized ctor (no paramless) WITHOUT [SetsRequiredMembers] -> blocked, no First() crash
        string paramOnlyNoSets = @"
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } public Dst(int x) { Req = x; } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, paramOnlyNoSets, Desc("ELM001", "'{0}'"),
            new TextSpan(paramOnlyNoSets.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().BeEmpty();

        // 4. Required prop with explicit non-SetsRequiredMembers paramless ctor + [SetsRequiredMembers] paramless? No, explicit paramless without attribute blocks even if parameterized has attribute
        string explicitParamlessNoSets = @"
using System.Diagnostics.CodeAnalysis;
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } public Dst() { } [SetsRequiredMembers] public Dst(int x) { Req = x; } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            ignoreProvider, explicitParamlessNoSets, Desc("ELM001", "'{0}'"),
            new TextSpan(explicitParamlessNoSets.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().BeEmpty();

        // 5. MapNullFallback: [Obsolete] (0 args) + [MapNullFallback("Other", "\"x\"")] alongside target "Prop";
        // plus ctor with non-matching param before missing param name (kills FirstOrDefault -> First)
        var nfProvider = new MapNullFallbackCodeFixProvider();
        string nfMultiAttr = @"
using System;
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public string? Prop { get; set; } }
public class Dst { public Dst(int unrelated) {} public string Prop { get; set; } = string.Empty; }
public partial class MyMapper
{
    [Obsolete]
    [MapNullFallback(""Other"", ""\""x\"""")]
    public partial Dst Map(Src s);
}";
        int nfIdx = nfMultiAttr.IndexOf("Map(Src", StringComparison.Ordinal);
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            nfProvider, nfMultiAttr, Desc("ELM004", "'{0}' '{1}' '{2}'"),
            new TextSpan(nfIdx, 3), "Prop", "string?", "string"))
            .Should().ContainSingle();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            nfProvider, nfMultiAttr, Desc("ELM004", "'{0}' '{1}' '{2}'"),
            new TextSpan(nfIdx, 3), "MissingParam", "string?", "string"))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task Round4_MapPropertyAndAddPartialMappingMethod_KillsSpecialTypeFlattenMinLenAndDynamicMutants()
    {
        // 1. MapProperty: string Name does NOT flatten into Name.Length (L129);
        // "Acid" vs "Id" (pure 2-char substring without token overlap, L183);
        // "Ema" vs "EmailAddress" (destName.IndexOf("Ema") == 0 without token overlap, L185);
        // "Xyz" vs "Xyaz" (Math.Max(3, 4) == 4 vs Math.Min(3, 4) == 3, L202);
        // isolated middle/end tokenizers (alpha_beta_gamma -> beta_delta_omega, PascalCamelToken -> CamelOther, EndOnly -> OtherEnd)
        string propSrc = @"
namespace TestNamespace;
public class Src
{
    public string Name { get; set; } = """";
    public string Id { get; set; } = """";
    public string Ema { get; set; } = """";
    public string Xyz { get; set; } = """";
    public string alpha_beta_gamma { get; set; } = """";
    public string PascalCamelToken { get; set; } = """";
    public string EndOnly { get; set; } = """";
}
public class Dst
{
    public int Length { get; set; }
    public string Acid { get; set; } = """";
    public string EmailAddress { get; set; } = """";
    public string Xyaz { get; set; } = """";
    public string beta_delta_omega { get; set; } = """";
    public string CamelOther { get; set; } = """";
    public string OtherEnd { get; set; } = """";
}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int pIdx = propSrc.IndexOf("Map(Src", StringComparison.Ordinal);
        var propProvider = new MapPropertyCodeFixProvider();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "Length"))
            .Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "Acid"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Id_Acid");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "EmailAddress"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Ema_EmailAddress");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "Xyaz"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Xyz_Xyaz");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "beta_delta_omega"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_alpha_beta_gamma_beta_delta_omega");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "CamelOther"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_PascalCamelToken_CamelOther");
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(propProvider, propSrc, Desc("ELM001", "'{0}'"), new TextSpan(pIdx, 3), "OtherEnd"))
            .Select(a => a.EquivalenceKey).Should().Contain("MapProperty_EndOnly_OtherEnd");

        // 2. AddPartialMappingMethod: partial record (without 'class') succeeds, single-side 'dynamic' rejected
        var addProvider = new AddPartialMappingMethodCodeFixProvider();
        string recSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src {}
public class Dst {}
public partial record PlainRecordMapper { public partial Dst Map(Src s); }";
        int rIdx = recSrc.IndexOf("Map(Src", StringComparison.Ordinal);

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            addProvider, recSrc, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(rIdx, 3), "SubSrc", "SubDst", "P"))
            .Should().ContainSingle();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            addProvider, recSrc, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(rIdx, 3), "dynamic", "SubDst", "P"))
            .Should().BeEmpty();

        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            addProvider, recSrc, Desc("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(rIdx, 3), "SubSrc", "dynamic", "P"))
            .Should().BeEmpty();
    }
}
