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
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class MapNullFallbackCodeFixProviderMutationTests
{
    private static DiagnosticDescriptor CreateEl004Descriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch for '{0}': cannot assign '{1}' to '{2}'");

    [Theory]
    [InlineData("string", "string.Empty")]
    [InlineData("bool", "false")]
    [InlineData("byte", "0")]
    [InlineData("sbyte", "0")]
    [InlineData("short", "0")]
    [InlineData("ushort", "0")]
    [InlineData("int", "0")]
    [InlineData("uint", "0")]
    [InlineData("nint", "0")]
    [InlineData("nuint", "0")]
    [InlineData("long", "0L")]
    [InlineData("ulong", "0UL")]
    [InlineData("float", "0f")]
    [InlineData("double", "0d")]
    [InlineData("decimal", "0m")]
    [InlineData("char", "(char)0")]
    [InlineData("System.Guid", "global::System.Guid.Empty")]
    [InlineData("System.DateTime", "global::System.DateTime.MinValue")]
    [InlineData("System.DateTimeOffset", "global::System.DateTimeOffset.MinValue")]
    [InlineData("System.TimeSpan", "global::System.TimeSpan.Zero")]
    [InlineData("System.DateOnly", "global::System.DateOnly.MinValue")]
    [InlineData("System.TimeOnly", "global::System.TimeOnly.MinValue")]
    [InlineData("System.Half", "0")]
    [InlineData("System.Int128", "0")]
    [InlineData("System.UInt128", "0")]
    [InlineData("int[]", "global::System.Array.Empty<int>()")]
    [InlineData("System.Collections.Generic.IEnumerable<int>", "global::System.Array.Empty<int>()")]
    [InlineData("System.Collections.Generic.IReadOnlyCollection<int>", "global::System.Array.Empty<int>()")]
    [InlineData("System.Collections.Generic.IReadOnlyList<int>", "global::System.Array.Empty<int>()")]
    [InlineData("System.Collections.Generic.ICollection<int>", "new global::System.Collections.Generic.List<int>()")]
    [InlineData("System.Collections.Generic.IList<int>", "new global::System.Collections.Generic.List<int>()")]
    [InlineData("System.Collections.Generic.ISet<int>", "new global::System.Collections.Generic.HashSet<int>()")]
    [InlineData("System.Collections.Generic.IReadOnlySet<int>", "new global::System.Collections.Generic.HashSet<int>()")]
    [InlineData("System.Collections.Immutable.ImmutableArray<int>", "global::System.Collections.Immutable.ImmutableArray<int>.Empty")]
    [InlineData("System.Collections.Immutable.ImmutableList<int>", "global::System.Collections.Immutable.ImmutableList<int>.Empty")]
    [InlineData("System.Collections.Immutable.ImmutableHashSet<int>", "global::System.Collections.Immutable.ImmutableHashSet<int>.Empty")]
    [InlineData("System.Collections.Generic.IDictionary<string, int>", "new global::System.Collections.Generic.Dictionary<string, int>()")]
    [InlineData("System.Collections.Generic.IReadOnlyDictionary<string, int>", "new global::System.Collections.Generic.Dictionary<string, int>()")]
    [InlineData("System.Collections.Immutable.ImmutableDictionary<string, int>", "global::System.Collections.Immutable.ImmutableDictionary<string, int>.Empty")]
    public async Task InferSafeFallback_ForBuiltinAndCollectionTypes_RegistersExactFallback(string targetType, string expectedFallback)
    {
        string source = $@"
namespace TestNamespace;
public class Source {{ public object? Prop {{ get; set; }} }}
public class Dest {{ public {targetType} Prop {{ get; set; }} = default!; }}
public partial class MyMapper {{ public partial Dest Map(Source s); }}";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            source,
            CreateEl004Descriptor(),
            new TextSpan(mapIndex, 3),
            "Prop", "object?", targetType);

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be($"Add [MapNullFallback(\"Prop\", \"{expectedFallback}\")]");

        var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
        var apply = ops.OfType<ApplyChangesOperation>().Single();
        var doc = apply.ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        var text = (await doc.GetTextAsync()).ToString();
        text.Should().Contain($"[EricksonLopez.Mapper.MapNullFallback(\"Prop\", \"{expectedFallback}\")]");
    }

    [Theory]
    [InlineData("byte")]
    [InlineData("sbyte")]
    [InlineData("short")]
    [InlineData("ushort")]
    [InlineData("int")]
    [InlineData("uint")]
    [InlineData("long")]
    [InlineData("ulong")]
    public async Task InferSafeFallback_EnumWithZeroMember_AcrossAllIntegralTypes_PicksZeroField(string underlying)
    {
        string source = $@"
namespace TestNamespace;
public enum MyEnum : {underlying} {{ ZeroVal = 0, OneVal = 1 }}
public class Source {{ public MyEnum? Status {{ get; set; }} }}
public class Dest {{ public MyEnum Status {{ get; set; }} }}
public partial class MyMapper {{ public partial Dest Map(Source s); }}";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            source,
            CreateEl004Descriptor(),
            new TextSpan(mapIndex, 3),
            "Status", "MyEnum?", "MyEnum");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"Status\", \"global::TestNamespace.MyEnum.ZeroVal\")]");
    }

    [Fact]
    public async Task InferSafeFallback_EnumWithoutZeroMember_FallsBackToDefaultEnum()
    {
        string source = @"
namespace TestNamespace;
public enum NonZeroEnum { First = 1, Second = 2 }
public class Source { public NonZeroEnum? Status { get; set; } }
public class Dest { public NonZeroEnum Status { get; set; } }
public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            source,
            CreateEl004Descriptor(),
            new TextSpan(mapIndex, 3),
            "Status", "NonZeroEnum?", "NonZeroEnum");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"Status\", \"default(global::TestNamespace.NonZeroEnum)\")]");
    }

    [Fact]
    public async Task InferSafeFallback_CustomStructAndClasses_HandlesRequiredAndAccessibility()
    {
        // 1. Plain struct -> default(...)
        string structSrc = @"
namespace TestNamespace;
public struct PlainStruct { public int X; }
public class Source { public PlainStruct? Item { get; set; } }
public class Dest { public PlainStruct Item { get; set; } }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var structActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            structSrc,
            CreateEl004Descriptor(),
            new TextSpan(structSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "Item", "PlainStruct?", "PlainStruct");
        structActions.Should().ContainSingle();
        structActions[0].Title.Should().Be("Add [MapNullFallback(\"Item\", \"default(global::TestNamespace.PlainStruct)\")]");

        // 2. Struct with required property -> null (0 actions)
        string reqStructSrc = @"
namespace TestNamespace;
public struct ReqStruct { public required int X { get; set; } }
public class Source { public ReqStruct? Item { get; set; } }
public class Dest { public ReqStruct Item { get; set; } }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var reqStructActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            reqStructSrc,
            CreateEl004Descriptor(),
            new TextSpan(reqStructSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "Item", "ReqStruct?", "ReqStruct");
        reqStructActions.Should().BeEmpty();

        // 3. Class with public paramless ctor -> new global::...()
        string classSrc = @"
namespace TestNamespace;
public class Child { }
public class Source { public Child? Item { get; set; } }
public class Dest { public Child Item { get; set; } = new(); }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var classActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            classSrc,
            CreateEl004Descriptor(),
            new TextSpan(classSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "Item", "Child?", "Child");
        classActions.Should().ContainSingle();
        classActions[0].Title.Should().Be("Add [MapNullFallback(\"Item\", \"new global::TestNamespace.Child()\")]");

        // 4. Class with required property + [SetsRequiredMembers] ctor -> new global::...()
        string setsReqSrc = @"
using System.Diagnostics.CodeAnalysis;
namespace TestNamespace;
public class ChildSetsReq { public required int X { get; set; } [SetsRequiredMembers] public ChildSetsReq() { X = 1; } }
public class Source { public ChildSetsReq? Item { get; set; } }
public class Dest { public ChildSetsReq Item { get; set; } = default!; }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var setsReqActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            setsReqSrc,
            CreateEl004Descriptor(),
            new TextSpan(setsReqSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "Item", "ChildSetsReq?", "ChildSetsReq");
        setsReqActions.Should().ContainSingle();
        setsReqActions[0].Title.Should().Be("Add [MapNullFallback(\"Item\", \"new global::TestNamespace.ChildSetsReq()\")]");

        // 5. Class with required property WITHOUT [SetsRequiredMembers] -> 0 actions
        string missingSetsReqSrc = @"
namespace TestNamespace;
public class ChildReq { public required int X { get; set; } }
public class Source { public ChildReq? Item { get; set; } }
public class Dest { public ChildReq Item { get; set; } = default!; }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var missingSetsReqActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            missingSetsReqSrc,
            CreateEl004Descriptor(),
            new TextSpan(missingSetsReqSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "Item", "ChildReq?", "ChildReq");
        missingSetsReqActions.Should().BeEmpty();

        // 6. Abstract class, interface, private ctor, parameterized-only ctor -> 0 actions
        foreach (string def in new[]
        {
            "public abstract class Unfixable { }",
            "public interface Unfixable { }",
            "public class Unfixable { private Unfixable() { } }",
            "public class Unfixable { public Unfixable(int x) { } }"
        })
        {
            string unfixableSrc = $@"
namespace TestNamespace;
{def}
public class Source {{ public Unfixable? Item {{ get; set; }} }}
public class Dest {{ public Unfixable Item {{ get; set; }} = default!; }}
public partial class MyMapper {{ public partial Dest Map(Source s); }}";
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                new MapNullFallbackCodeFixProvider(),
                unfixableSrc,
                CreateEl004Descriptor(),
                new TextSpan(unfixableSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
                "Item", "Unfixable?", "Unfixable");
            actions.Should().BeEmpty($"Unfixable definition '{def}' must not offer fallback");
        }
    }

    [Fact]
    public async Task ResolveDestinationMemberType_CtorFactoryRootAndExistingAttributes_ResolvesAndFiltersCorrectly()
    {
        // 1. Constructor parameter (no matching property)
        string ctorSrc = @"
namespace TestNamespace;
public class Source { public string? CtorName { get; set; } }
public class Dest { public Dest(string ctorName) { } }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var ctorActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            ctorSrc,
            CreateEl004Descriptor(),
            new TextSpan(ctorSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "ctorName", "string?", "string");
        ctorActions.Should().ContainSingle();
        ctorActions[0].Title.Should().Be("Add [MapNullFallback(\"ctorName\", \"string.Empty\")]");

        // 2. Static factory parameter
        string factorySrc = @"
namespace TestNamespace;
public class Source { public int? Count { get; set; } }
public class Dest { private Dest() {} public static Dest Create(int count) => new Dest(); }
public partial class MyMapper { public partial Dest Map(Source s); }";
        var factoryActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            factorySrc,
            CreateEl004Descriptor(),
            new TextSpan(factorySrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "count", "int?", "int");
        factoryActions.Should().ContainSingle();
        factoryActions[0].Title.Should().Be("Add [MapNullFallback(\"count\", \"0\")]");

        // 3. Root return type (memberName == methodSymbol.Name) vs unknown member name
        string rootSrc = @"
namespace TestNamespace;
public partial class MyMapper { public partial string MapRoot(string? input); }";
        var rootActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            rootSrc,
            CreateEl004Descriptor(),
            new TextSpan(rootSrc.IndexOf("MapRoot(", StringComparison.Ordinal), 7),
            "MapRoot", "string?", "string");
        rootActions.Should().ContainSingle();

        var unknownActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            rootSrc,
            CreateEl004Descriptor(),
            new TextSpan(rootSrc.IndexOf("MapRoot(", StringComparison.Ordinal), 7),
            "DoesNotExist", "string?", "string");
        unknownActions.Should().BeEmpty();

        // 4. Existing [MapNullFallback("Prop", ...)] suppresses duplicate; different member name does NOT
        string existingSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Source { public string? A { get; set; } public string? B { get; set; } }
public class Dest { public string A { get; set; } = string.Empty; public string B { get; set; } = string.Empty; }
public partial class MyMapper
{
    [MapNullFallback(""A"", ""string.Empty"")]
    public partial Dest Map(Source s);
}";
        var dupActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            existingSrc,
            CreateEl004Descriptor(),
            new TextSpan(existingSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "A", "string?", "string");
        dupActions.Should().BeEmpty();

        var otherActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapNullFallbackCodeFixProvider(),
            existingSrc,
            CreateEl004Descriptor(),
            new TextSpan(existingSrc.IndexOf("Map(Source", StringComparison.Ordinal), 3),
            "B", "string?", "string");
        otherActions.Should().ContainSingle();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenMixedDiagnostics_SkipsNonELM004AndHandlesGlobalNamespaceType()
    {
        string source = @"
public class GlobalChild { }
public class Source { public GlobalChild? Child { get; set; } }
public class Dest { public GlobalChild Child { get; set; } = new(); }
public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            new MapNullFallbackCodeFixProvider(),
            source,
            tree => new[]
            {
                Diagnostic.Create(CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped '{0}'"), Location.Create(tree, new TextSpan(mapIndex, 3)), "Child"),
                Diagnostic.Create(CreateEl004Descriptor(), Location.Create(tree, new TextSpan(mapIndex, 3)), "Child", "GlobalChild?", "GlobalChild")
            });

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"Child\", \"new global::GlobalChild()\")]");
    }
}
