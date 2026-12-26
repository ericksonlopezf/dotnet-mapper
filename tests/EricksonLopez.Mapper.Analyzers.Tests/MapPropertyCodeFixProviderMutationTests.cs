// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class MapPropertyCodeFixProviderMutationTests
{
    private static DiagnosticDescriptor CreateEl001Descriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member '{0}' is unmapped");

    [Fact]
    public async Task FindCandidates_MultipleMatchingTiers_ScoresOrdersAndCapsAtFive()
    {
        // Tests Tier 0 (top exact), Tier 1 (flattened combined), Tier 2 (flattened leaf),
        // Tier 3/4 (substring), Tier 5/6 (token overlap incl. snake_case and digits), Tier 7/8 (Levenshtein),
        // tie-breaking by Path.Length then ordinal, and MaxSuggestedCandidates == 5.
        string source = @"
namespace TestNamespace;
public class Address { public string City { get; set; } = """"; public string StreetLine { get; set; } = """"; public string Emial { get; set; } = """"; public string user_badge { get; set; } = """"; }
public class Src
{
    public string email { get; set; } = """";
    public Address Address { get; set; } = new();
    public string CustomerEmail { get; set; } = """";
    public string Emial { get; set; } = """";
    public string v2Code { get; set; } = """";
    public string Badge_Level { get; set; } = """";
    public string UnrelatedXyz { get; set; } = """";
}
public class Dst
{
    public string Email { get; set; } = """";
    public string City { get; set; } = """";
    public string AddressCity { get; set; } = """";
    public string AddressStreet { get; set; } = """";
    public string Code { get; set; } = """";
    public string Badge { get; set; } = """";
    public string CompletelyDifferent { get; set; } = """";
}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();

        // Tier 0 beats Tier 7
        var emailActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Email");
        emailActions.Select(a => a.EquivalenceKey).First().Should().Be("MapProperty_email_Email");

        // Tier 1 (flattened combined Address.City == AddressCity)
        var addrCityActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "AddressCity");
        addrCityActions.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Address.City_AddressCity");

        // Tier 2 (flattened leaf Address.City == City)
        var cityActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "City");
        cityActions.Select(a => a.EquivalenceKey).First().Should().Be("MapProperty_Address.City_City");

        // Tier 4 flattened combined substring: AddressStreet inside Address.StreetLine ("AddressStreetLine".IndexOf("AddressStreet") >= 0)
        var addrStreetActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "AddressStreet");
        addrStreetActions.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Address.StreetLine_AddressStreet");

        // Tier 5/6 token overlap (digit boundary v2Code -> Code; snake_case user_badge / Badge_Level -> Badge)
        var codeActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Code");
        codeActions.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_v2Code_Code");

        var badgeActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Badge");
        badgeActions.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Badge_Level_Badge");
        badgeActions.Select(a => a.EquivalenceKey).Should().Contain("MapProperty_Address.user_badge_Badge");

        // No match -> 0 actions
        var noneActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "CompletelyDifferent");
        noneActions.Should().BeEmpty();
    }

    [Fact]
    public async Task FindCandidates_CapsAtFive_AndTieBreaksByLengthThenOrdinal()
    {
        string source = @"
namespace TestNamespace;
public class Src
{
    public string PropZLonger { get; set; } = """";
    public string PropB { get; set; } = """";
    public string PropA { get; set; } = """";
    public string PropC { get; set; } = """";
    public string PropD { get; set; } = """";
    public string PropE { get; set; } = """";
    public string PropF { get; set; } = """";
}
public class Dst { public string Prop { get; set; } = """"; }
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapPropertyCodeFixProvider(),
            source,
            CreateEl001Descriptor(),
            new TextSpan(mapIdx, 3),
            "Prop");

        actions.Should().HaveCount(5);
        actions.Select(a => a.EquivalenceKey).Should().Equal(
            "MapProperty_PropA_Prop",
            "MapProperty_PropB_Prop",
            "MapProperty_PropC_Prop",
            "MapProperty_PropD_Prop",
            "MapProperty_PropE_Prop");
    }

    [Fact]
    public async Task FindCandidates_IgnoredInaccessibleStaticAndMultiParam_FiltersOutInvalidCandidates()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Child { public int Secret { get; set; } public int Kept { get; set; } }
public record SrcRec
{
    public int WriteOnly { set { } }
    private int PrivateVal { get; set; }
    public static int StaticVal { get; set; }
    public int this[int i] => i;
    [MapperIgnore] public int MapperIgnored { get; set; }
    public int IgnoredByAttr { get; set; }
    public Child Child { get; set; } = new();
    public int ValidCode { get; set; }
}
public class Dst
{
    public int WriteOnly { get; set; }
    public int PrivateVal { get; set; }
    public int StaticVal { get; set; }
    public int EqualityContract { get; set; }
    public int MapperIgnored { get; set; }
    public int IgnoredByAttr { get; set; }
    public int Secret { get; set; }
    public int Kept { get; set; }
}
public partial class MyMapper
{
    [MapIgnoreSource(""IgnoredByAttr"")]
    [MapIgnoreSource(""Child.Secret"")]
    public partial Dst Map(SrcRec s);

    public partial Dst Multi(SrcRec a, SrcRec b);
}";
        int mapIdx = source.IndexOf("Map(SrcRec", StringComparison.Ordinal);
        int multiIdx = source.IndexOf("Multi(SrcRec", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();

        foreach (string skipped in new[] { "WriteOnly", "PrivateVal", "StaticVal", "EqualityContract", "MapperIgnored", "IgnoredByAttr", "Secret" })
        {
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), skipped);
            actions.Should().BeEmpty($"Property '{skipped}' must be filtered from source candidates");
        }

        // Kept on Child is NOT ignored
        var keptActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Kept");
        keptActions.Should().ContainSingle();
        keptActions[0].EquivalenceKey.Should().Be("MapProperty_Child.Kept_Kept");

        // Multi-param mapping method is skipped
        var multiActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(multiIdx, 5), "ValidCode");
        multiActions.Should().BeEmpty();
    }

    [Fact]
    public async Task FindCandidates_InterfaceHierarchyAndTypos_RespectsLevenshteinThresholds()
    {
        string source = @"
namespace TestNamespace;
public interface IBaseSrc { string CustomerEmail { get; } string CustomerPhone { get; } }
public interface ISrc : IBaseSrc { string Abc { get; } string Emael { get; } string CutsomerPhone { get; } }
public class Dst { public string Email { get; set; } = """"; public string Abd { get; set; } = """"; public string CustomerPhone { get; set; } = """"; }
public partial class MyMapper { public partial Dst Map(ISrc s); }";
        int mapIdx = source.IndexOf("Map(ISrc", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();

        // Substring on inherited interface + Levenshtein (dist=1) on direct interface
        var emailActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Email");
        emailActions.Select(a => a.EquivalenceKey).Should().ContainInOrder(
            "MapProperty_CustomerEmail_Email",
            "MapProperty_Emael_Email");

        // Levenshtein dist=2 on longer string (maxLen >= 6 -> maxDist = 2)
        var phoneActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "CustomerPhone");
        phoneActions.Select(a => a.EquivalenceKey).Should().ContainInOrder(
            "MapProperty_CustomerPhone_CustomerPhone",
            "MapProperty_CutsomerPhone_CustomerPhone");

        // Short length (< 4) Abc vs Abd must NOT trigger Levenshtein false positive
        var shortActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Abd");
        shortActions.Should().BeEmpty();

        // Single-char minLen < 2 guard
        string singleCharSrc = @"
namespace TestNamespace;
public class Src { public string A { get; set; } = """"; }
public class Dst { public string AB { get; set; } = """"; }
public partial class MyMapper { public partial Dst Map(Src s); }";
        var singleActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, singleCharSrc, CreateEl001Descriptor(),
            new TextSpan(singleCharSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "AB");
        singleActions.Should().BeEmpty();
    }

    [Fact]
    public async Task FindCandidates_WhenMapperIgnoreInheritedFromBaseOverrideOrInterface_FiltersIgnoredProperties()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public interface ISrcContract
{
    [MapperIgnore]
    string IgnoredInterfaceProp { get; }
    [MapperIgnore]
    string ExplicitIgnoredProp { get; }
}
public class BaseSrc
{
    [MapperIgnore]
    public virtual string IgnoredBaseProp { get; set; } = """";
    public virtual string IgnoredDerivedProp { get; set; } = """";
    public virtual string VisibleParent { get; set; } = """";
}
public class DerivedSrc : BaseSrc, ISrcContract
{
    public override string IgnoredBaseProp { get; set; } = """";
    [MapperIgnore]
    public override string IgnoredDerivedProp { get; set; } = """";
    public string IgnoredInterfaceProp { get; set; } = """";
    string ISrcContract.ExplicitIgnoredProp => """";
    public string VisibleChild { get; set; } = """";
}
public class Dst
{
    public string IgnoredBaseProp { get; set; } = """";
    public string IgnoredDerivedProp { get; set; } = """";
    public string IgnoredInterfaceProp { get; set; } = """";
    public string ExplicitIgnoredProp { get; set; } = """";
    public string Visible { get; set; } = """";
}
public partial class MyMapper { public partial Dst Map(DerivedSrc s); }";
        int mapIdx = source.IndexOf("Map(DerivedSrc", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();

        foreach (string ignored in new[] { "IgnoredBaseProp", "IgnoredDerivedProp", "IgnoredInterfaceProp", "ExplicitIgnoredProp" })
        {
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), ignored);
            actions.Should().BeEmpty($"Property '{ignored}' inherits [MapperIgnore] and must be filtered");
        }

        // Verify CodeFixHelpers.HasMapperIgnore directly on explicit interface implementation property symbol
        var tree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(source);
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "TestAsm",
            new[] { tree },
            new[]
            {
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(typeof(EricksonLopez.Mapper.MapperIgnoreAttribute).Assembly.Location)
            });
        var derivedSymbol = compilation.GetTypeByMetadataName("TestNamespace.DerivedSrc")!;
        var explicitProp = derivedSymbol.GetMembers().OfType<IPropertySymbol>()
            .Single(p => p.ExplicitInterfaceImplementations.Length == 1);
        CodeFixHelpers.HasMapperIgnore(explicitProp).Should().BeTrue();

        // Non-ignored properties remain discoverable
        var keptActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, CreateEl001Descriptor(), new TextSpan(mapIdx, 3), "Visible");
        keptActions.Select(a => a.EquivalenceKey).Should().ContainInOrder(
            "MapProperty_VisibleChild_Visible",
            "MapProperty_VisibleParent_Visible");
    }
}
