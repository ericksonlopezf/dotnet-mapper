// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class AnalyzerAndRemainingCodeFixMutationTests
{
    private static DiagnosticDescriptor CreateEl001Descriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member '{0}' is unmapped");

    private static DiagnosticDescriptor CreateEl007Descriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM007", "Type '{0}' has multiple ambiguous constructors");

    [Fact]
    public async Task CodeFixHelpers_ResolvesEmptySpanWithLineSpan_AndRejectsOutOfBoundsLineSpan()
    {
        string source = "namespace TestNamespace;\npublic class Src { public int Id { get; set; } }\npublic class Dst { public int Id { get; set; } public int Extra { get; set; } }\npublic partial class MyMapper { public partial Dst Map(Src s); }";
        var provider = new MapIgnoreCodeFixProvider();

        // 1. Empty TextSpan + valid LinePositionSpan resolves exact line/column
        var validActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            provider,
            source,
            tree =>
            {
                int mapPos = source.IndexOf("Map(Src", StringComparison.Ordinal);
                var linePos = tree.GetLineSpan(new TextSpan(mapPos, 3)).Span;
                var loc = Location.Create("Test.cs", default(TextSpan), linePos);
                return new[] { Diagnostic.Create(CreateEl001Descriptor(), loc, "Extra") };
            },
            filePath: "Test.cs");

        validActions.Should().ContainSingle();

        // 2. Out-of-bounds LinePositionSpan returns 0 actions
        var oobActions = await CodeFixTestHelper.GetRegisteredCodeActionsForDiagnosticsAsync(
            provider,
            source,
            _ =>
            {
                var badSpan = new LinePositionSpan(new LinePosition(99, 0), new LinePosition(99, 5));
                var loc = Location.Create("Test.cs", default(TextSpan), badSpan);
                return new[] { Diagnostic.Create(CreateEl001Descriptor(), loc, "Extra") };
            },
            filePath: "Test.cs");

        oobActions.Should().BeEmpty();
    }

    [Fact]
    public async Task MapIgnoreCodeFixProvider_ExistingAndRequiredConstraints_EnforcesSafetyRules()
    {
        var provider = new MapIgnoreCodeFixProvider();

        // 1. Existing [MapIgnore("Extra")] skips duplicate; unrelated [MapIgnore("Other")] still registers
        string dupSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public int Extra { get; set; } public int Missing { get; set; } }
public partial class MyMapper
{
    [MapIgnore(""Extra"")]
    public partial Dst Map(Src s);
}";
        int dupMap = dupSrc.IndexOf("Map(Src", StringComparison.Ordinal);
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, dupSrc, CreateEl001Descriptor(), new TextSpan(dupMap, 3), "Extra"))
            .Should().BeEmpty();
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(provider, dupSrc, CreateEl001Descriptor(), new TextSpan(dupMap, 3), "Missing"))
            .Should().ContainSingle();

        // 2. Required member with [MapFactory("Create")] -> allowed
        string factoryReqSrc = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public required int Req { get; set; } public static Dst Create() => new Dst { Req = 1 }; }
public partial class MyMapper
{
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, factoryReqSrc, CreateEl001Descriptor(),
            new TextSpan(factoryReqSrc.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().ContainSingle();

        // 3. Required member with [SetsRequiredMembers] paramless ctor -> allowed
        string setsReqParamless = @"
using System.Diagnostics.CodeAnalysis;
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } [SetsRequiredMembers] public Dst() { Req = 1; } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, setsReqParamless, CreateEl001Descriptor(),
            new TextSpan(setsReqParamless.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().ContainSingle();

        // 4. Required member with single parameterized [SetsRequiredMembers] ctor -> allowed; two ctors -> blocked
        string singleParamSetsReq = @"
using System.Diagnostics.CodeAnalysis;
namespace TestNamespace;
public class Src {}
public class Dst { public required int Req { get; set; } [SetsRequiredMembers] public Dst(int x) { Req = x; } }
public partial class MyMapper { public partial Dst Map(Src s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, singleParamSetsReq, CreateEl001Descriptor(),
            new TextSpan(singleParamSetsReq.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().ContainSingle();

        string twoParamCtors = @"
using System.Diagnostics.CodeAnalysis;
namespace TestNamespace;
public class Src {}
public class Dst
{
    public required int Req { get; set; }
    [SetsRequiredMembers] public Dst(int x) { Req = x; }
    public Dst(int x, int y) { Req = x + y; }
}";
        twoParamCtors += "\npublic partial class MyMapper { public partial Dst Map(Src s); }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, twoParamCtors, CreateEl001Descriptor(),
            new TextSpan(twoParamCtors.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Req"))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task MakePartialAndMapFactory_NestedTriviaAndExistingAttributes_HandlesAllCases()
    {
        // 1. MakePartial on nested class inside non-partial outer class adds partial to BOTH
        string nestedSrc = @"
namespace TestNamespace;
public class Outer
{
    public class InnerMapper { }
}";
        var makeProvider = new MakePartialCodeFixProvider();
        var nestedActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            makeProvider, nestedSrc, MapperAnalyzer.MustBePartial,
            new TextSpan(nestedSrc.IndexOf("InnerMapper", StringComparison.Ordinal), 11), "InnerMapper");
        nestedActions.Should().ContainSingle();
        var ops = await nestedActions[0].GetOperationsAsync(CancellationToken.None);
        var doc = ops.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        var updated = (await doc.GetTextAsync()).ToString();
        updated.Should().Contain("public partial class Outer");
        updated.Should().Contain("public partial class InnerMapper");

        // 2. Class with 0 modifiers + leading comment preserves comment trivia
        string noModSrc = "namespace TestNamespace;\n// mapper comment\nclass NoModMapper { }";
        var noModActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            makeProvider, noModSrc, MapperAnalyzer.MustBePartial,
            new TextSpan(noModSrc.IndexOf("NoModMapper", StringComparison.Ordinal), 11), "NoModMapper");
        noModActions.Should().ContainSingle();
        var noModOps = await noModActions[0].GetOperationsAsync(CancellationToken.None);
        var noModDoc = noModOps.OfType<ApplyChangesOperation>().Single().ChangedSolution.Projects.SelectMany(p => p.Documents).Single();
        (await noModDoc.GetTextAsync()).ToString().Should().Contain("// mapper comment\npartial class NoModMapper");

        // 3. Already partial -> 0 actions
        string alreadyPartial = "namespace TestNamespace;\npublic partial class PartialMapper { }";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            makeProvider, alreadyPartial, MapperAnalyzer.MustBePartial,
            new TextSpan(alreadyPartial.IndexOf("PartialMapper", StringComparison.Ordinal), 13), "PartialMapper"))
            .Should().BeEmpty();

        // 4. MapFactory skips when [MapFactory] is already present
        string existingFactory = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src {}
public class Dst { public static Dst Create() => new Dst(); }
public partial class MyMapper
{
    [MapFactory(""Create"")]
    public partial Dst Map(Src s);
}";
        (await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new MapFactoryCodeFixProvider(), existingFactory, CreateEl007Descriptor(),
            new TextSpan(existingFactory.IndexOf("Map(Src", StringComparison.Ordinal), 3), "Dst"))
            .Should().BeEmpty();
    }

    [Fact]
    public async Task MapperAnalyzer_ReflectionDynamicAndNestedPartial_ReportsExactDiagnostics()
    {
        // 1. Forbidden reflection APIs: Marshal, RuntimeHelpers, FormatterServices, AssemblyName object creation,
        // Type forbidden methods & properties, method group ref, field ref, [UnsafeAccessor] on local function, safe GetHashCode
        string reflectionCode = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[EricksonLopez.Mapper.Mapper]
public partial class ReflectionAuditMapper
{
    public void CheckApis()
    {
        var ptr = {|#0:Marshal.AllocHGlobal(4)|};
        {|#1:Marshal.FreeHGlobal(ptr)|};
        _ = {|#2:RuntimeHelpers.GetObjectValue(new object())|};
        _ = {|#3:new AssemblyName(""Demo"")|};
        _ = {|#4:typeof(int).Assembly|};
        _ = {|#5:Missing.Value|};
        Func<string, Type?> getTypeRef = {|#6:Type.GetType|};
        _ = {|#7:typeof(int).InvokeMember(""ToString"", {|#15:BindingFlags.Default|}, null, 1, null)|};
        _ = {|#8:typeof(System.Collections.Generic.List<>).MakeGenericType(typeof(int))|};
        _ = {|#9:typeof(int).MakeArrayType()|};
        _ = {|#10:typeof(int).MakeByRefType()|};
        _ = {|#11:typeof(int).MakePointerType()|};
        _ = {|#12:typeof(int).FindMembers({|#16:MemberTypes.All|}, {|#17:BindingFlags.Public|} | {|#18:BindingFlags.Instance|}, null, null)|};
        _ = {|#13:typeof(int).FindInterfaces((t, o) => false, null)|};
        _ = typeof(int).GetHashCode(); // Safe method - must NOT emit ELM008

        [{|#14:UnsafeAccessor(UnsafeAccessorKind.Method, Name = ""ToString"")|}]
        static extern string LocalCall(object o);
    }
}";
        var reflectionTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = reflectionCode.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        for (int i = 0; i <= 18; i++)
        {
            reflectionTest.ExpectedDiagnostics.Add(
                new DiagnosticResult(MapperAnalyzer.UsesReflection).WithLocation(i));
        }
        await reflectionTest.RunAsync();

        // 2. Dynamic parameter, return type, field, and external dynamic call
        string dynamicCode = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
public class DynHost { public static dynamic GetDyn() => 1; }

[EricksonLopez.Mapper.Mapper]
public partial class DynamicAuditMapper
{
    private {|#0:dynamic|} _field = 1;
    public {|#1:dynamic|} Map({|#2:dynamic|} input)
    {
        _ = {|#3:{|#4:DynHost.GetDyn().Foo|}()|};
        return input;
    }
}";
        var dynamicTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = dynamicCode.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        for (int i = 0; i <= 4; i++)
        {
            dynamicTest.ExpectedDiagnostics.Add(
                new DiagnosticResult(MapperAnalyzer.UsesDynamic).WithLocation(i));
        }
        await dynamicTest.RunAsync();

        // 3. Partial nested mapper inside non-partial outer container emits ELM012 on Outer
        string nestedPartialCode = TestConstants.MapperAttributeCode + @"
namespace TestNamespace;
public class {|#0:NonPartialOuter|}
{
    [EricksonLopez.Mapper.Mapper]
    public partial class InnerMapper { }
}";
        var nestedTest = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = nestedPartialCode.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
            CompilerDiagnostics = CompilerDiagnostics.None
        };
        nestedTest.ExpectedDiagnostics.Add(
            new DiagnosticResult(MapperAnalyzer.MustBePartial).WithLocation(0).WithArguments("NonPartialOuter"));
        await nestedTest.RunAsync();
    }
}
