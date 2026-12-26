// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class AddPartialMappingMethodCodeFixProviderMutationTests
{
    private static DiagnosticDescriptor CreateEl003Descriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'");

    [Fact]
    public async Task RegisterCodeFixesAsync_ContainerVariants_HandlesInterfaceStaticRecordClassAndRejectsRecordStruct()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();

        // 1. Interface mapper omits public/partial modifiers
        string ifaceSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src { public SubSrc Sub { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }
public partial interface IMyMapper { Dst Map(Src s); }";
        var ifaceActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, ifaceSrc, CreateEl003Descriptor(),
            new TextSpan(ifaceSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        ifaceActions.Should().ContainSingle();
        var ifaceOps = await ifaceActions[0].GetOperationsAsync(CancellationToken.None);
        var ifaceDoc = ifaceOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        var ifaceText = (await ifaceDoc.GetTextAsync()).ToString();
        ifaceText.Should().Contain("SubDst MapSubDst(SubSrc source);");
        ifaceText.Should().NotContain("partial SubDst MapSubDst");

        // 2. Non-static partial class with static partial method emits static partial helper
        string staticMethodSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src { public SubSrc Sub { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }
public partial class MyMapper { public static partial Dst Map(Src s); }";
        var staticActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, staticMethodSrc, CreateEl003Descriptor(),
            new TextSpan(staticMethodSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        staticActions.Should().ContainSingle();
        var staticOps = await staticActions[0].GetOperationsAsync(CancellationToken.None);
        var staticDoc = staticOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await staticDoc.GetTextAsync()).ToString().Should().Contain("public static partial SubDst MapSubDst(SubSrc source);");

        // 3. partial record class supported; partial record struct rejected
        string recordClassSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src { public SubSrc Sub { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }
public partial record class RecordMapper { public partial Dst Map(Src s); }";
        var recActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, recordClassSrc, CreateEl003Descriptor(),
            new TextSpan(recordClassSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        recActions.Should().ContainSingle();

        string recordStructSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public partial record struct RecordStructMapper { public partial void Map(); }";
        var recStructActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, recordStructSrc, CreateEl003Descriptor(),
            new TextSpan(recordStructSrc.IndexOf("Map(", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        recStructActions.Should().BeEmpty();
    }

    [Fact]
    public async Task IsValidConversionPair_InvalidOrExistingPairs_RejectsDuplicatesAndAllowsDistinctOverloads()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();

        // 1. Same unwrapped type rejected (SubSrc? -> SubSrc)
        string sameTypeSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class Src {}
public class Dst {}
public partial class MyMapper { public partial Dst Map(Src s); }";
        var sameActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, sameTypeSrc, CreateEl003Descriptor(),
            new TextSpan(sameTypeSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc?", "SubSrc", "Sub");
        sameActions.Should().BeEmpty();

        // 2. Void and unresolved error types rejected
        var voidActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, sameTypeSrc, CreateEl003Descriptor(),
            new TextSpan(sameTypeSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "void", "Dst", "Sub");
        voidActions.Should().BeEmpty();

        var errActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, sameTypeSrc, CreateEl003Descriptor(),
            new TextSpan(sameTypeSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "MissingType", "Dst", "Sub");
        errActions.Should().BeEmpty();

        // 3. Existing matching method rejects duplicate; methods with same param OR same return alone do NOT reject
        string existingSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src {}
public class Dst {}
public partial class MyMapper
{
    public partial Dst Map(Src s);
    public partial SubDst Existing(SubSrc s);
}";
        var dupActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, existingSrc, CreateEl003Descriptor(),
            new TextSpan(existingSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        dupActions.Should().BeEmpty();

        string partialMatchSrc = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Other {}
public class Src {}
public class Dst {}
public partial class MyMapper
{
    public partial Dst Map(Src s);
    public partial Other SameParam(SubSrc s);
    public partial SubDst SameReturn(Other o);
    public partial SubDst WrongArity(SubSrc s, Other o);
}";
        var partialMatchActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, partialMatchSrc, CreateEl003Descriptor(),
            new TextSpan(partialMatchSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3),
            "SubSrc", "SubDst", "Sub");
        partialMatchActions.Should().ContainSingle();
    }

    [Fact]
    public async Task ResolveTypeSymbol_ComplexReachableGraphs_ResolvesArraysGenericsTuplesCtorsAndSpecialTypes()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();

        // Reachable through array, generic, tuple, ctor param within depth < 3
        string reachableSrc = @"
using System.Collections.Generic;
namespace TestNamespace;
public class ArrItem {}
public class GenItem {}
public class TupleItem {}
public class CtorItem {}
public class DstItem {}
public class Src
{
    public ArrItem[] Arr { get; set; } = System.Array.Empty<ArrItem>();
    public List<GenItem> List { get; set; } = new();
    public (TupleItem, int) Pair { get; set; }
    public Src(CtorItem item) { }
}
public class Dst
{
    public DstItem Item { get; set; } = new();
}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = reachableSrc.IndexOf("Map(Src", StringComparison.Ordinal);

        foreach (string itemName in new[] { "ArrItem", "GenItem", "TupleItem", "CtorItem" })
        {
            var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
                provider, reachableSrc, CreateEl003Descriptor(),
                new TextSpan(mapIdx, 3), itemName, "DstItem", "Item");
            actions.Should().ContainSingle($"BFS must discover '{itemName}'");
        }

        // Depth cap + metadata lookup + nullable value type + named tuple + all SpecialTypes + pointer/array
        string specialSrc = @"
using System.Collections.Generic;
namespace TestNamespace;
public class Src {}
public class Dst {}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int specialIdx = specialSrc.IndexOf("Map(Src", StringComparison.Ordinal);

        var tupleAllSpecials = "(bool, byte, sbyte, short, ushort, uint, long, ulong, float, double, decimal, char, string, object)";
        var specialActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, specialSrc, CreateEl003Descriptor(),
            new TextSpan(specialIdx, 3), "Src", tupleAllSpecials, "P");
        specialActions.Should().ContainSingle();
        var ops = await specialActions[0].GetOperationsAsync(CancellationToken.None);
        var doc = ops.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        var root = await doc.GetSyntaxRootAsync();
        var method = root!.DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text != "Map");
        method.Identifier.Text.Should().Be(
            "MapTupleOfBoolAndByteAndSByteAndShortAndUShortAndUIntAndLongAndULongAndFloatAndDoubleAndDecimalAndCharAndStringAndObject");

        // Named tuple + array + pointer + generic List<int>
        var namedTupleActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, specialSrc, CreateEl003Descriptor(),
            new TextSpan(specialIdx, 3), "Src", "(int Age, List<int[]> Items)", "P");
        namedTupleActions.Should().ContainSingle();
        var namedOps = await namedTupleActions[0].GetOperationsAsync(CancellationToken.None);
        var namedDoc = namedOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await namedDoc.GetTextAsync()).ToString().Should().Contain("MapTupleOfIntAgeAndListOfIntArrayItems");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_MixedDiagnosticsAndSanitizeInputs_SkipsInvalidAndSanitizesIdentifiers()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string source = @"
namespace TestNamespace;
public class SubSrc {}
public class SubDst {}
public class Src {}
public class Dst {}
public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIdx = source.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            provider,
            source,
            tree => new[]
            {
                Diagnostic.Create(CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped '{0}'"), Location.Create(tree, new TextSpan(mapIdx, 3)), "X"),
                Diagnostic.Create(CreateEl003Descriptor(), Location.Create(tree, new TextSpan(mapIdx, 3)), " ", "SubDst", "X"),
                Diagnostic.Create(CreateEl003Descriptor(), Location.Create(tree, new TextSpan(mapIdx, 3)), "SubSrc", "SubDst", "X")
            });

        actions.Should().ContainSingle();
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("").Should().Be("Value");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("my_custom_type").Should().Be("My_custom_type");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("List<my_custom_type>").Should().Be("ListOfMy_custom_type");
        AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier("   ").Should().Be("");
        AddPartialMappingMethodCodeFixProvider.ExtractTypes("Cannot convert from ' ' to 'B' for member 'C'").Should().BeNull();
    }
}
