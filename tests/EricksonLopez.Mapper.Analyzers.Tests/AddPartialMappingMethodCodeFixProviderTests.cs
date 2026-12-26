// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Mapper.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class AddPartialMappingMethodCodeFixProviderTests
{
    private static DiagnosticDescriptor CreateDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM003", "Cannot convert from '{0}' to '{1}' for member '{2}'");

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenRealGeneratorEmitsELM003_ShouldAddPartialMappingMethodAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public class SubSrc { public int Value { get; set; } }
public class SubDst { public int Value { get; set; } }
public class Src { public SubSrc Sub { get; set; } = new(); }
public class Dst { public SubDst Sub { get; set; } = new(); }

[Mapper]
public partial class MyMapper
{
    public partial Dst Map(Src source);
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new AddPartialMappingMethodCodeFixProvider(),
            source,
            "ELM003");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add partial mapping method for SubSrc → SubDst");
        updatedText.Should().Contain("public partial SubDst MapSubDst(SubSrc source);");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenTypesAreNamespaceQualified_ShouldUseMinimalDisplayStringAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace MyNamespace { public class SpecialSource { public int Value { get; set; } } }
namespace OtherNamespace { public class SpecialDest { public int Value { get; set; } } }

namespace TestNamespace
{
    public class Src { public MyNamespace.SpecialSource Sub { get; set; } = new(); }
    public class Dst { public OtherNamespace.SpecialDest Sub { get; set; } = new(); }

    [Mapper]
    public partial class MyMapper
    {
        public partial Dst MapQualified(Src source);
    }
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new AddPartialMappingMethodCodeFixProvider(),
            source,
            "ELM003");

        actions.Should().ContainSingle();
        updatedText.Should().Contain("public partial OtherNamespace.SpecialDest MapSpecialDest(MyNamespace.SpecialSource source);");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenMessageIsMalformed_ShouldNotRegisterCodeFix()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var malformedDescriptor = new DiagnosticDescriptor("ELM003", "Title", "Malformed", "Category", DiagnosticSeverity.Error, true);
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { public partial void Map(); }",
            descriptor: malformedDescriptor,
            span: new TextSpan(77, 3));

        actions.Should().BeEmpty();
    }

    [Fact]
    public void FixableDiagnosticIds_WhenQueried_ShouldContainELM003()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be("ELM003");
        provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenValidDiagnostic_RegistersExpectedCodeAction()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string source = "namespace TestNamespace; public class SpecialSource {} public class SpecialDest {} public class Src {} public class Dst {} public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIndex = source.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "SpecialSource", "SpecialDest", "Value" });

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add partial mapping method for SpecialSource → SpecialDest");
        actions[0].EquivalenceKey.Should().Be("AddPartialMapping_TestNamespace.SpecialSource_TestNamespace.SpecialDest");
    }

    [Theory]
    [InlineData("Cannot convert to 'Dest' for member 'Prop'")]
    [InlineData("Cannot convert from 'Source' for member 'Prop'")]
    [InlineData("Cannot convert from 'Source' to 'Dest'")]
    [InlineData("Cannot convert from 'Source")]
    [InlineData("Cannot convert from 'Source' to 'Dest")]
    [InlineData("Cannot convert from 'Source' to 'Dest' for member 'Prop")]
    [InlineData("to 'Dest' for member 'Prop' from 'SourceNoClosingQuote")]
    [InlineData("from 'Source' for member 'Prop' to 'DestNoClosingQuote")]
    [InlineData("from 'Source' to 'Dest' for member 'PropNoClosingQuote")]
    [InlineData("Some arbitrary message")]
    public async Task RegisterCodeFixesAsync_WhenMessageHasMalformedSections_ShouldNotRegisterCodeFix(string malformedMessage)
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM003", "Title", malformedMessage, "Category", DiagnosticSeverity.Error, true);
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { public partial void Map(); }",
            descriptor: customDescriptor,
            span: new TextSpan(77, 3));

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticNotOnMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { private int _field; }",
            descriptor: CreateDescriptor(),
            span: new TextSpan(68, 6),
            messageArgs: new object[] { "SpecialSource", "SpecialDest", "Value" });

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenMethodInsideStruct_ShouldNotRegisterCodeFix()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public struct MyStruct { public void Map() {} }",
            descriptor: CreateDescriptor(),
            span: new TextSpan(62, 3),
            messageArgs: new object[] { "SpecialSource", "SpecialDest", "Value" });

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task CodeAction_WhenInvoked_ShouldGeneratePartialMethodWithExactSignatureAndParameters()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class SpecialSource {} public class SpecialDest {} public class Src {} public class Dst {} public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIndex = sourceText.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "SpecialSource", "SpecialDest", "Value" });

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add partial mapping method for SpecialSource → SpecialDest");
        action.EquivalenceKey.Should().Be("AddPartialMapping_TestNamespace.SpecialSource_TestNamespace.SpecialDest");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        var code = text.ToString();
        code.Should().Contain("public partial SpecialDest MapSpecialDest(SpecialSource source);");

        var root = await changedDoc.GetSyntaxRootAsync();
        var generatedMethod = root!.DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text == "MapSpecialDest");
        generatedMethod.ReturnType.ToString().Should().Be("SpecialDest");
        generatedMethod.Identifier.Text.Should().Be("MapSpecialDest");
        generatedMethod.ParameterList.Parameters.Should().ContainSingle();
        generatedMethod.ParameterList.Parameters[0].Identifier.Text.Should().Be("source");
        generatedMethod.ParameterList.Parameters[0].Type!.ToString().Should().Be("SpecialSource");
    }

    [Fact]
    public async Task CodeAction_WhenInvokedWithNamespaceQualifiedTypes_ShouldGenerateValidSignature()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string sourceText = @"
namespace My { public class SpecialSource {} }
namespace Other { public class SpecialDest {} }
namespace TestNamespace
{
    public class Src {}
    public class Dst {}
    public partial class MyMapper
    {
        public partial Dst Map(Src source);
    }
}";
        int mapIndex = sourceText.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "My.SpecialSource", "Other.SpecialDest", "Value" });

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add partial mapping method for My.SpecialSource → Other.SpecialDest");
        action.EquivalenceKey.Should().Be("AddPartialMapping_My.SpecialSource_Other.SpecialDest");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        var code = text.ToString();
        code.Should().Contain("public partial Other.SpecialDest MapSpecialDest(My.SpecialSource source);");
    }

    [Fact]
    public void ExtractTypes_WhenValidMessageProvided_ShouldReturnExtractedComponents()
    {
        var message = "Cannot convert from 'Full.Namespace.SourceType' to 'Target.Namespace.DestType' for member 'MemberProp'";
        var result = AddPartialMappingMethodCodeFixProvider.ExtractTypes(message);

        result.Should().NotBeNull();
        result!.Value.sourceType.Should().Be("Full.Namespace.SourceType");
        result.Value.destType.Should().Be("Target.Namespace.DestType");
        result.Value.memberName.Should().Be("MemberProp");
    }

    [Fact]
    public void ExtractTypes_WhenSimpleTypesProvided_ShouldReturnExactTypeNames()
    {
        var message = "Cannot convert from 'Src' to 'Dst' for member 'Prop'";
        var result = AddPartialMappingMethodCodeFixProvider.ExtractTypes(message);

        result.Should().NotBeNull();
        result!.Value.sourceType.Should().Be("Src");
        result.Value.destType.Should().Be("Dst");
        result.Value.memberName.Should().Be("Prop");
    }

    [Theory]
    [InlineData("(int, string)", "TupleOfIntAndString")]
    [InlineData("(int Age, string Name)", "TupleOfIntAgeAndStringName")]
    [InlineData("(int, (string, bool))", "TupleOfIntAndTupleOfStringAndBool")]
    [InlineData("Dictionary<string, (int, string)>", "DictionaryOfStringAndTupleOfIntAndString")]
    public void SanitizeIdentifier_WhenTupleTypesProvided_ShouldProduceValidIdentifiers(string input, string expected)
    {
        var sanitized = AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier(input);
        sanitized.Should().Be(expected);

        var methodName = $"Map{sanitized}";
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(methodName).Should().BeTrue();
    }

    [Theory]
    [InlineData("List<int>", "ListOfInt")]
    [InlineData("Dictionary<string, int>", "DictionaryOfStringAndInt")]
    [InlineData("Dictionary<string, List<int>>", "DictionaryOfStringAndListOfInt")]
    [InlineData("Tuple<int, string>", "TupleOfIntAndString")]
    [InlineData("ValueTuple<int, string>", "ValueTupleOfIntAndString")]
    [InlineData("int[]", "IntArray")]
    [InlineData("int?", "Int")]
    [InlineData("int*", "IntPtr")]
    [InlineData("KeyValuePair<string, int>", "KeyValuePairOfStringAndInt")]
    public void SanitizeIdentifier_WhenGenericAndCollectionTypesProvided_ShouldProduceValidIdentifiers(string input, string expected)
    {
        var sanitized = AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier(input);
        sanitized.Should().Be(expected);

        var methodName = $"Map{sanitized}";
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(methodName).Should().BeTrue();
    }

    [Fact]
    public async Task CodeAction_WhenInvokedWithTupleDestination_ShouldGenerateValidMethodIdentifier()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class SpecialSource {} public class Src {} public class Dst {} public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIndex = sourceText.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "SpecialSource", "(int, string)", "Value" });

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add partial mapping method for SpecialSource → (int, string)");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        var code = text.ToString();
        code.Should().Contain("public partial (int, string) MapTupleOfIntAndString(SpecialSource source);");

        var root = await changedDoc.GetSyntaxRootAsync();
        var generatedMethod = root!.DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text == "MapTupleOfIntAndString");
        generatedMethod.ReturnType.ToString().Should().Be("(int, string)");
        generatedMethod.Identifier.Text.Should().Be("MapTupleOfIntAndString");
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(generatedMethod.Identifier.Text).Should().BeTrue();
    }

    [Fact]
    public async Task CodeAction_WhenInvokedWithFiveLevelNestedTupleDestination_ShouldGenerateValidMethodIdentifier()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string nestedTuple = "(int, (string, (bool, (long, (double, char)))))";
        string sourceText = "namespace TestNamespace; public class SpecialSource {} public class Src {} public class Dst {} public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIndex = sourceText.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "SpecialSource", nestedTuple, "Value" });

        actions.Should().ContainSingle();
        var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
        var applyChanges = ops.OfType<ApplyChangesOperation>().Single();
        var changedDoc = applyChanges.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var root = await changedDoc.GetSyntaxRootAsync();
        var generatedMethod = root!.DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text != "Map");

        generatedMethod.ReturnType.ToString().Should().Be(nestedTuple);
        generatedMethod.Identifier.Text.Should().Be("MapTupleOfIntAndTupleOfStringAndTupleOfBoolAndTupleOfLongAndTupleOfDoubleAndChar");
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(generatedMethod.Identifier.Text).Should().BeTrue();

        var sanitized = AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier(nestedTuple);
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier($"Map{sanitized}").Should().BeTrue();
    }

    [Fact]
    public async Task CodeAction_WhenInvokedWithTwelveArityTupleDestination_ShouldGenerateValidMethodIdentifier()
    {
        var provider = new AddPartialMappingMethodCodeFixProvider();
        string twelveTuple = "(int, int, int, int, int, int, int, int, int, int, int, int)";
        string sourceText = "namespace TestNamespace; public class SpecialSource {} public class Src {} public class Dst {} public partial class MyMapper { public partial Dst Map(Src s); }";
        int mapIndex = sourceText.IndexOf("Map(Src", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "SpecialSource", twelveTuple, "Value" });

        actions.Should().ContainSingle();
        var ops = await actions[0].GetOperationsAsync(CancellationToken.None);
        var applyChanges = ops.OfType<ApplyChangesOperation>().Single();
        var changedDoc = applyChanges.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var root = await changedDoc.GetSyntaxRootAsync();
        var generatedMethod = root!.DescendantNodes().OfType<MethodDeclarationSyntax>().First(m => m.Identifier.Text != "Map");

        generatedMethod.ReturnType.ToString().Should().Be(twelveTuple);
        string expectedName = "MapTupleOf" + string.Join("And", Enumerable.Repeat("Int", 12));
        generatedMethod.Identifier.Text.Should().Be(expectedName);
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier(generatedMethod.Identifier.Text).Should().BeTrue();

        var sanitized = AddPartialMappingMethodCodeFixProvider.SanitizeIdentifier(twelveTuple);
        Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier($"Map{sanitized}").Should().BeTrue();
    }
}
