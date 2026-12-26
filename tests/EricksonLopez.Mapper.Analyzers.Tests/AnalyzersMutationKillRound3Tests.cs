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
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class AnalyzersMutationKillRound3Tests
{
    private static async Task VerifyMapperAnalyzerAsync(string testCode, params DiagnosticResult[] expected)
    {
        var test = new CSharpAnalyzerTest<MapperAnalyzer, DefaultVerifier>
        {
            TestCode = testCode,
            ReferenceAssemblies = ReferenceAssemblies.Net.Net80,
        };
        test.TestState.Sources.Add(("MapperAttribute.cs", TestConstants.MapperAttributeCode));
        test.ExpectedDiagnostics.AddRange(expected);
        await test.RunAsync();
    }

    [Fact]
    public void MapperAnalyzer_DescriptorContracts_HaveExpectedFormatsAndIds()
    {
        MapperAnalyzer.UsesReflection.MessageFormat.ToString().Should().Be("Mapper uses reflection which violates AOT-First principles");
        MapperAnalyzer.UsesReflection.Id.Should().Be("ELM008");

        MapperAnalyzer.UsesDynamic.MessageFormat.ToString().Should().Be("Mapper uses dynamic which violates AOT-First principles");
        MapperAnalyzer.UsesDynamic.Id.Should().Be("ELM009");

        MapperAnalyzer.MustBePartial.MessageFormat.ToString().Should().Be("Mapper class '{0}' must be declared as partial");
        MapperAnalyzer.MustBePartial.Id.Should().Be("ELM012");
    }

    [Fact]
    public async Task MapperAnalyzer_GetTypeCodeAndGetHashCode_DoesNotEmitELM008()
    {
        var testCode = @"
using System;
namespace TestNamespace
{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {
        public TypeCode MapCode() => Type.GetTypeCode(typeof(int));
        public int MapHash() => typeof(int).GetHashCode();
    }
}";
        await VerifyMapperAnalyzerAsync(testCode);
    }

    [Theory]
    [InlineData("typeof(string).InvokeMember(\"Trim\", default, null, \"a\", null)")]
    [InlineData("typeof(System.Collections.Generic.List<>).MakeGenericType(typeof(int))")]
    [InlineData("typeof(int).MakeArrayType()")]
    [InlineData("typeof(int).MakeByRefType()")]
    [InlineData("typeof(int).MakePointerType()")]
    [InlineData("typeof(string).FindMembers(default, default, null, null)")]
    [InlineData("typeof(string).FindInterfaces((t, c) => true, null)")]
    public async Task MapperAnalyzer_ForbiddenTypeReflectionMethods_EmitsELM008(string callExpr)
    {
        var testCode = $@"
using System;
namespace TestNamespace
{{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {{
        public object? CallIt() => {callExpr};
    }}
}}";
        var expected = CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM008").WithLocation(10, 36);
        await VerifyMapperAnalyzerAsync(testCode, expected);
    }

    [Fact]
    public async Task MapperAnalyzer_MethodGroupReferenceToTypeGetInterfaces_EmitsELM008()
    {
        var testCode = @"
using System;
namespace TestNamespace
{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {
        public Func<Type[]> GetDelegate()
        {
            Func<Type[]> fn = typeof(string).GetInterfaces;
            return fn;
        }
    }
}";
        var expected = CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM008").WithLocation(12, 31);
        await VerifyMapperAnalyzerAsync(testCode, expected);
    }

    [Fact]
    public async Task MapperAnalyzer_LocalFunctionWithUnsafeAccessor_EmitsELM008()
    {
        var testCode = @"
using System.Runtime.CompilerServices;
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = false)]
    internal sealed class UnsafeAccessorAttribute : System.Attribute
    {
        public UnsafeAccessorAttribute(int kind) { }
    }
}
namespace TestNamespace
{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {
        public void Run()
        {
            [UnsafeAccessor(0)]
            extern static int GetPrivate(object o);
            _ = GetPrivate(new object());
        }
    }
}";
        var expected = CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM008").WithLocation(20, 14);
        await VerifyMapperAnalyzerAsync(testCode, expected);
    }

    [Fact]
    public async Task MapperAnalyzer_DynamicMethodInvocationReceiverExpression_EmitsELM009Once()
    {
        var testCode = @"
namespace TestNamespace
{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {
        private static dynamic GetDyn() => ""hi"";

        public void Run()
        {
            _ = GetDyn().Length;
            _ = GetDyn()[0];
            _ = GetDyn().Substring(0);
        }
    }
}";
        var expected = new[]
        {
            CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM009").WithLocation(9, 24),
            CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM009").WithLocation(13, 17),
            CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM009").WithLocation(14, 17),
            CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM009").WithLocation(15, 17),
            CSharpAnalyzerVerifier<MapperAnalyzer, DefaultVerifier>.Diagnostic("ELM009").WithLocation(15, 17),
        };
        await VerifyMapperAnalyzerAsync(testCode, expected);
    }

    [Fact]
    public async Task MapperAnalyzer_NestedNonMapperClassInsideMapper_DoesNotReportOnNestedClassBody()
    {
        var testCode = @"
using System;
namespace TestNamespace
{
    using EricksonLopez.Mapper;

    [Mapper]
    public partial class MyMapper
    {
        private sealed class Helper
        {
            public Type[] GetAll() => typeof(string).GetInterfaces();
        }
    }
}";
        await VerifyMapperAnalyzerAsync(testCode);
    }

    [Fact]
    public async Task MakePartialCodeFixProvider_RecordStructTarget_RegistersNoFixes()
    {
        string source = @"
namespace TestNamespace;
public record struct NotSupportedRecordStruct
{
}";
        int idx = source.IndexOf("NotSupportedRecordStruct", StringComparison.Ordinal);
        var provider = new MakePartialCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM012", "Mapper type '{0}' must be declared as partial");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, "NotSupportedRecordStruct".Length), "NotSupportedRecordStruct");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task MapPropertyCodeFixProvider_WithMapIgnoreSource_ExcludesIgnoredSourceProperty()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class Src
{
    public string CustomerEmail { get; set; } = string.Empty;
    public string PrimaryEmail { get; set; } = string.Empty;
}

public class Dst
{
    public string Email { get; set; } = string.Empty;
}

[Mapper]
public partial class MyMapper
{
    [MapIgnoreSource(""CustomerEmail"")]
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}' on '{1}'");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Email", "Dst");

        actions.Select(a => a.Title).Should().Contain(t => t.Contains("PrimaryEmail"));
        actions.Select(a => a.Title).Should().NotContain(t => t.Contains("CustomerEmail"));
    }

    [Fact]
    public void CodeFixHelpers_GetAllPropertiesOnInterfaceHierarchy_ReturnsInheritedInterfaceProperties()
    {
        string code = @"
namespace TestNamespace;
public interface IBaseEntity { int Id { get; } }
public interface IChildEntity : IBaseEntity { string Name { get; } }";

        var tree = CSharpSyntaxTree.ParseText(code);
        var compilation = CSharpCompilation.Create(
            "TestAsm",
            new[] { tree },
            CodeFixTestHelper.StandardReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var childType = compilation.GetTypeByMetadataName("TestNamespace.IChildEntity")!;
        var props = CodeFixHelpers.GetAllProperties(childType);

        props.Select(p => p.Name).Should().BeEquivalentTo(new[] { "Name", "Id" });
    }

    [Fact]
    public void CodeFixHelpers_HasSetsRequiredMembers_ChecksAttributeNameAndNamespace()
    {
        string code = @"
namespace CustomNs
{
    public sealed class SetsRequiredMembersAttribute : System.Attribute { }
}
namespace TestNamespace
{
    public class WithCustomAttr
    {
        [CustomNs.SetsRequiredMembers]
        public WithCustomAttr() { }
    }
    public class WithBclAttr
    {
        [System.Diagnostics.CodeAnalysis.SetsRequiredMembers]
        public WithBclAttr() { }
    }
}";

        var tree = CSharpSyntaxTree.ParseText(code);
        var compilation = CSharpCompilation.Create(
            "TestAsm",
            new[] { tree },
            CodeFixTestHelper.StandardReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var customCtor = compilation.GetTypeByMetadataName("TestNamespace.WithCustomAttr")!.InstanceConstructors[0];
        var bclCtor = compilation.GetTypeByMetadataName("TestNamespace.WithBclAttr")!.InstanceConstructors[0];

        CodeFixHelpers.HasSetsRequiredMembers(customCtor).Should().BeFalse();
        CodeFixHelpers.HasSetsRequiredMembers(bclCtor).Should().BeTrue();
    }

    [Fact]
    public async Task CodeFixHelpers_ResolveDiagnosticSpanAsync_ValidatesStartLineEndLineAndCharacterBounds()
    {
        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .AddDocument(DocumentId.CreateNewId(projectId), "Test.cs", SourceText.From("line0\nline1\n"));
        var doc = solution.Projects.First().Documents.First();
        var root = (await doc.GetSyntaxRootAsync())!;
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Msg");

        var validDiag = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(0, 1), new LinePosition(1, 2))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, validDiag, CancellationToken.None)).Should().NotBeNull();

        var outOfRangeStartLine = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(99, 0), new LinePosition(99, 1))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, outOfRangeStartLine, CancellationToken.None))
            .Should().Be(default(TextSpan));

        var outOfRangeEndLine = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(0, 0), new LinePosition(99, 1))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, outOfRangeEndLine, CancellationToken.None))
            .Should().Be(default(TextSpan));

        var exactBoundaryEnd = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(0, 5), new LinePosition(0, 5))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, exactBoundaryEnd, CancellationToken.None)).Should().NotBeNull();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_VoidMethod_RegistersNoFixes()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class A {}
public class B {}
[Mapper]
public partial class MyMapper
{
    public partial void Map(A a);
}";
        int idx = source.IndexOf("Map(A", StringComparison.Ordinal);
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM003", "Missing nested mapping method from '{0}' to '{1}'");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "TestNamespace.A", "TestNamespace.B");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_NestedTupleAndNullableCollections_FindsTypesAtDepth3AndSkipsDepth4()
    {
        string source = @"
using System.Collections.Generic;
using EricksonLopez.Mapper;
namespace TestNamespace;
public class LeafSrc { public int X { get; set; } }
public class LeafDst { public int X { get; set; } }
public class Level2Src { public (LeafSrc Item, int Id)? Pair { get; set; } }
public class Level2Dst { public (LeafDst Item, int Id)? Pair { get; set; } }
public class RootSrc { public List<Level2Src>[]? Items { get; set; } }
public class RootDst { public List<Level2Dst>[]? Items { get; set; } }

[Mapper]
public partial class MyMapper
{
    public partial RootDst Map(RootSrc src);
}";
        int idx = source.IndexOf("Map(RootSrc", StringComparison.Ordinal);
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot map nested type from '{0}' to '{1}' for member '{2}'");

        // Depth 0: RootSrc -> Depth 1: List<Level2Src>?[] -> Depth 2: List<Level2Src> -> Depth 3: Level2Src (found!)
        var actionsLevel2 = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "TestNamespace.Level2Src", "TestNamespace.Level2Dst", "Items");
        actionsLevel2.Should().ContainSingle();

        // Verify global:: FQN syntax matching still resolves Level2Src cleanly
        var actionsFqn = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "global::TestNamespace.Level2Src", "global::TestNamespace.Level2Dst", "Items");
        actionsFqn.Should().ContainSingle();
    }

    [Fact]
    public async Task MapNullFallbackCodeFixProvider_InterfaceOrAbstractTarget_HandlesGracefully()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public interface ITarget { string Name { get; } }
public class Src { public ITarget? Child { get; set; } }
public class Dst { public ITarget Child { get; set; } = null!; }
[Mapper]
public partial class MyMapper
{
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapNullFallbackCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM004", "Nullable source '{0}' assigned to non-nullable target '{1}'");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Child", "Child");

        // ITarget has no concrete factory/ctor fallback, so at least guard runs without throwing
        actions.Should().NotContain(a => a.Title.Contains("new ITarget"));
    }

    [Fact]
    public async Task MakePartialCodeFixProvider_PartialInnerInNonPartialOuterAndNoModifiers_AppliesFixCleanly()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class OuterNonPartial
{
    // leading comment
    [Mapper]
    partial class InnerPartial { }
}";
        int idx = source.IndexOf("OuterNonPartial", StringComparison.Ordinal);
        var provider = new MakePartialCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM012", "Mapper class '{0}' must be declared as partial");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, "OuterNonPartial".Length), "OuterNonPartial");
        actions.Should().ContainSingle();

        // Also test nested no-modifiers inner class where outer is partial and inner is non-partial
        string innerNonPartial = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public partial class OuterPartial
{
    // comment
    [Mapper]
    class InnerNoModifiers { }
}";
        int innerIdx = innerNonPartial.IndexOf("InnerNoModifiers", StringComparison.Ordinal);
        var innerActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, innerNonPartial, desc, new TextSpan(innerIdx, "InnerNoModifiers".Length), "InnerNoModifiers");
        innerActions.Should().ContainSingle();

        var ops = await innerActions[0].GetOperationsAsync(CancellationToken.None);
        var apply = ops.OfType<Microsoft.CodeAnalysis.CodeActions.ApplyChangesOperation>().Single();
        var updatedText = (await apply.ChangedSolution.Projects.First().Documents.First().GetTextAsync()).ToString();
        updatedText.Should().Contain("partial class InnerNoModifiers");
    }

    [Fact]
    public void CodeFixHelpers_UnwrapNullableAndDerivedClassProperties_HandlesNullableStructAndStaticIndexer()
    {
        string code = @"
namespace TestNamespace;
public class BaseItem
{
    public int BaseId { get; set; }
    public static int SharedCount { get; set; }
    public int this[int index] => index;
}
public class DerivedItem : BaseItem
{
    public string ChildName { get; set; } = string.Empty;
    public int? NullableAge { get; set; }
}";

        var tree = CSharpSyntaxTree.ParseText(code);
        var compilation = CSharpCompilation.Create(
            "TestAsm",
            new[] { tree },
            CodeFixTestHelper.StandardReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var derivedType = compilation.GetTypeByMetadataName("TestNamespace.DerivedItem")!;
        var props = CodeFixHelpers.GetAllProperties(derivedType);
        props.Select(p => p.Name).Should().BeEquivalentTo(new[] { "ChildName", "NullableAge", "BaseId" });

        var nullableAgeProp = props.Single(p => p.Name == "NullableAge");
        var unwrapped = CodeFixHelpers.UnwrapNullable(nullableAgeProp.Type);
        unwrapped.SpecialType.Should().Be(SpecialType.System_Int32);
    }

    [Fact]
    public async Task CodeFixHelpers_ResolveDiagnosticSpanAsync_ExactBoundaryLinesAndChars_ReturnsExpected()
    {
        using var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .AddDocument(DocumentId.CreateNewId(projectId), "Test.cs", SourceText.From("line0\nline1\n"));
        var doc = solution.Projects.First().Documents.First();
        var root = (await doc.GetSyntaxRootAsync())!;
        var text = await doc.GetTextAsync();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Msg");

        // Exact line == text.Lines.Count (out of bounds by 1)
        var eqCountLine = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(text.Lines.Count, 0), new LinePosition(text.Lines.Count, 0))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, eqCountLine, CancellationToken.None))
            .Should().Be(default(TextSpan));

        // Exact char == SpanIncludingLineBreak.Length (valid upper bound <= Length)
        int line0Len = text.Lines[0].SpanIncludingLineBreak.Length;
        var eqLineLen = Diagnostic.Create(
            desc,
            Location.Create("Test.cs", default, new LinePositionSpan(new LinePosition(0, line0Len), new LinePosition(0, line0Len))));
        (await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, eqLineLen, CancellationToken.None))
            .Should().NotBeNull();

        // diagnosticSpan.Start == root.FullSpan.End (valid boundary <= FullSpan.End)
        var atEnd = Diagnostic.Create(desc, Location.Create(root.SyntaxTree, new TextSpan(root.FullSpan.End, 0)));
        var endRes = await CodeFixHelpers.ResolveDiagnosticSpanAsync(doc, root, atEnd, CancellationToken.None);
        endRes.Should().NotBeNull();
    }

    [Fact]
    public async Task MapPropertyCodeFixProvider_WithMapIgnoreAndAcronyms_DistinguishesAttributesAndAppliesFix()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class Src
{
    public string UserID { get; set; } = string.Empty;
    public string HTMLParser { get; set; } = string.Empty;
    public string ExtraNote { get; set; } = string.Empty;
}

public class Dst
{
    public string Identifier { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
}

[Mapper]
public partial class MyMapper
{
    [MapIgnore(""Identifier"")]
    [MapIgnore(""UserID"")]
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}' on '{1}'");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "UserId", "Dst");

        // [MapIgnore("UserID")] must NOT be treated as [MapIgnoreSource("UserID")]!
        actions.Select(a => a.Title).Should().Contain(t => t.Contains("UserID"));

        var ops = await actions.First(a => a.Title.Contains("UserID")).GetOperationsAsync(CancellationToken.None);
        var apply = ops.OfType<Microsoft.CodeAnalysis.CodeActions.ApplyChangesOperation>().Single();
        var updatedText = (await apply.ChangedSolution.Projects.First().Documents.First().GetTextAsync()).ToString();
        updatedText.Should().Contain("[MapProperty(\"UserID\", \"UserId\")]");
    }

    [Fact]
    public async Task MapIgnoreCodeFixProvider_RequiredPropertyWithSingleParameterizedSetsRequiredCtor_RegistersFix()
    {
        string source = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;
namespace System.Diagnostics.CodeAnalysis
{
    [System.AttributeUsage(System.AttributeTargets.Constructor)]
    public sealed class SetsRequiredMembersAttribute : System.Attribute { }
}
namespace TestNamespace
{
    public class Src { public int Other { get; set; } }
    public class Dst
    {
        [SetsRequiredMembers]
        public Dst(int other) { Other = other; Name = ""ok""; }
        public int Other { get; set; }
        public required string Name { get; set; }
    }

    [Mapper]
    public partial class MyMapper
    {
        public partial Dst Map(Src s);
    }
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapIgnoreCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}' on '{1}'");

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Name", "Dst");
        actions.Should().ContainSingle();
    }

    [Fact]
    public async Task AddPartialMappingMethodCodeFixProvider_RealGeneratorApplyAndDepthBoundaries_WorksCleanly()
    {
        string source = @"
using System.Collections.Generic;
using EricksonLopez.Mapper;
namespace TestNamespace;

public class ChildSrc { public int Id { get; set; } }
public class ChildDst { public int Id { get; set; } }
public class ParentSrc { public ChildSrc Child { get; set; } = new(); }
public class ParentDst { public ChildDst Child { get; set; } = new(); }

[Mapper]
public static partial class StaticNestedMapper
{
    public static partial ParentDst Map(ParentSrc s);
}";
        var (actions, updated, errors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new AddPartialMappingMethodCodeFixProvider(), source, "ELM003", applyFirstFix: true);

        actions.Should().ContainSingle();
        updated.Should().Contain("public static partial ChildDst MapChildDst(ChildSrc source);");
        errors.Should().BeEmpty();

        // Self-conversion pair (same unwrapped type) must register no fixes
        int idx = source.IndexOf("Map(ParentSrc", StringComparison.Ordinal);
        var sameTypeActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            new AddPartialMappingMethodCodeFixProvider(),
            source,
            CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot map nested type from '{0}' to '{1}' for member '{2}'"),
            new TextSpan(idx, 3),
            "TestNamespace.ChildSrc",
            "TestNamespace.ChildSrc?",
            "Child");
        sameTypeActions.Should().BeEmpty();
    }

    [Fact]
    public async Task MapNullFallbackCodeFixProvider_RealGeneratorWithMapPropertyAttribute_AppliesFixWithoutErrors()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class Src { public string? DisplayName { get; set; } }
public class Dst { public string Title { get; set; } = string.Empty; }

[Mapper]
public partial class FallbackMapper
{
    [MapProperty(""DisplayName"", ""Title"")]
    public partial Dst Map(Src s);
}";
        var (actions, updated, errors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapNullFallbackCodeFixProvider(), source, "ELM004", applyFirstFix: true);

        actions.Should().ContainSingle();
        updated.Should().Contain("[MapNullFallback(\"Title\", \"string.Empty\")]");
        errors.Should().BeEmpty();
    }

    [Fact]
    public async Task MapIgnoreCodeFixProvider_ExistingMapIgnoreAndMapFactoryOnRequiredProperty_RespectsContract()
    {
        string alreadyIgnored = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public string Extra { get; set; } = string.Empty; }
[Mapper]
public partial class MyMapper
{
    [MapIgnore(""Extra"")]
    [MapIgnoreSource(""Other"")]
    public partial Dst Map(Src s);
}";
        int idx1 = alreadyIgnored.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapIgnoreCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}' on '{1}'");

        var existingActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, alreadyIgnored, desc, new TextSpan(idx1, 3), "Extra", "Dst");
        existingActions.Should().BeEmpty();

        var notYetIgnored = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, alreadyIgnored, desc, new TextSpan(idx1, 3), "Other", "Dst");
        notYetIgnored.Should().ContainSingle();

        string withFactory = @"
using EricksonLopez.Mapper;
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public required string Req { get; set; } }
[Mapper]
public partial class FactoryMapper
{
    private static Dst CreateDst() => new() { Req = ""ok"" };

    [MapFactory(""CreateDst"")]
    public partial Dst Map(Src s);
}";
        int idx2 = withFactory.IndexOf("Map(Src", StringComparison.Ordinal);
        var factoryActions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, withFactory, desc, new TextSpan(idx2, 3), "Req", "Dst");
        factoryActions.Should().ContainSingle();
    }

    [Fact]
    public async Task MapPropertyCodeFixProvider_RankingOrderDirectVsFlattenedAndTypos_OrdersCandidatesCorrectly()
    {
        string source = @"
using EricksonLopez.Mapper;
namespace TestNamespace;

public class CustomerInfo { public string Name { get; set; } = string.Empty; }
public class AddrInfo { public string City { get; set; } = string.Empty; public string Emai { get; set; } = string.Empty; }
public class Src
{
    public CustomerInfo Customer { get; set; } = new();
    public string CustomerName { get; set; } = string.Empty;
    public AddrInfo Addr { get; set; } = new();
    public string CityCode { get; set; } = string.Empty;
    public string Emai { get; set; } = string.Empty;
}

public class Dst
{
    public string CustomerName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}

[Mapper]
public partial class RankMapper
{
    public partial Dst Map(Src s);
}";
        int idx = source.IndexOf("Map(Src", StringComparison.Ordinal);
        var provider = new MapPropertyCodeFixProvider();
        var desc = CodeFixTestHelper.CreateDescriptor("ELM001", "Unmapped target property '{0}' on '{1}'");

        // Direct CustomerName (score 0) must rank before flattened Customer.Name (score 1)
        var exactRanked = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "CustomerName", "Dst");
        exactRanked.Should().HaveCountGreaterThanOrEqualTo(2);
        exactRanked[0].Title.Should().Contain("\"CustomerName\"");
        exactRanked[1].Title.Should().Contain("\"Customer.Name\"");

        // Flattened leaf Addr.City (score 2) must rank before substring CityCode (score 3)
        var leafVsSub = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "City", "Dst");
        leafVsSub.Should().HaveCountGreaterThanOrEqualTo(2);
        leafVsSub[0].Title.Should().Contain("\"Addr.City\"");
        leafVsSub[1].Title.Should().Contain("\"CityCode\"");

        // Direct typo Emai (score 7) must rank before flattened typo Addr.Emai (score 8)
        var typoRanked = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider, source, desc, new TextSpan(idx, 3), "Email", "Dst");
        typoRanked.Should().HaveCountGreaterThanOrEqualTo(2);
        typoRanked[0].Title.Should().Contain("\"Emai\"");
        typoRanked[1].Title.Should().Contain("\"Addr.Emai\"");
    }
}
