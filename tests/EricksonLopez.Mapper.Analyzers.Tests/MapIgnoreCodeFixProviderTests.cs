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
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace EricksonLopez.Mapper.Analyzers.Tests;

public class MapIgnoreCodeFixProviderTests
{
    private static DiagnosticDescriptor CreateUnmappedDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member '{0}' is unmapped");

    private static DiagnosticDescriptor CreateMalformedDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member is unmapped without quotes");

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenRealGeneratorEmitsELM001_ShouldAddMapIgnoreAttributeAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public class Source { public int Id { get; set; } }
public class Dest { public int Id { get; set; } public int UnmappedProperty { get; set; } }

[Mapper]
public partial class MyMapper
{
    public partial Dest Map(Source source);
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapIgnoreCodeFixProvider(),
            source,
            "ELM001");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapIgnore(\"UnmappedProperty\")]");
        actions[0].EquivalenceKey.Should().Be("MapIgnore_UnmappedProperty");
        updatedText.Should().Contain("[MapIgnore(\"UnmappedProperty\")]");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public void FixableDiagnosticIds_WhenQueried_ShouldContainELM001()
    {
        var provider = new MapIgnoreCodeFixProvider();
        provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be("ELM001");
        provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenNodeIsNotMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapIgnoreCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public class MyClass { }",
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(25, 7),
            messageArgs: "UnmappedProperty");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticMessageIsMalformed_ShouldNotRegisterCodeFix()
    {
        var provider = new MapIgnoreCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { public partial void Map(); }",
            descriptor: CreateMalformedDescriptor(),
            span: new TextSpan(77, 3));

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenValidDiagnostic_RegistersExpectedCodeAction()
    {
        var provider = new MapIgnoreCodeFixProvider();
        string source = "namespace TestNamespace; public class Source {} public class Dest { public int UnmappedProperty { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "UnmappedProperty");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapIgnore(\"UnmappedProperty\")]");
        actions[0].EquivalenceKey.Should().Be("MapIgnore_UnmappedProperty");
    }

    [Theory]
    [InlineData("No quotes in message")]
    [InlineData("Unmapped property 'OnlyOneQuote")]
    [InlineData("'LeadingQuoteOnly")]
    [InlineData("a'QuoteAtOneOnly")]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticMessageHasMalformedQuotes_ShouldNotRegisterCodeFix(string message)
    {
        var provider = new MapIgnoreCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM001", "Title", message, "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source {} public class Dest { public int Prop { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: customDescriptor,
            span: new TextSpan(mapIndex, 3));

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenQuoteIsAtIndexOne_ShouldExtractPropertyNameAndRegisterCodeFix()
    {
        var provider = new MapIgnoreCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM001", "Title", "a'Prop'b", "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source {} public class Dest { public int Prop { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: customDescriptor,
            span: new TextSpan(mapIndex, 3));

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapIgnore(\"Prop\")]");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticNotOnMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapIgnoreCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { private int _field; }",
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(68, 6),
            messageArgs: "UnmappedProperty");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task CodeAction_WhenInvoked_ShouldAddMapIgnoreAttributeWithCorrectArguments()
    {
        var provider = new MapIgnoreCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class Source {} public class Dest { public int IgnoreMe { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = sourceText.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "IgnoreMe");

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add [MapIgnore(\"IgnoreMe\")]");
        action.EquivalenceKey.Should().Be("MapIgnore_IgnoreMe");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        text.ToString().Should().Contain("[EricksonLopez.Mapper.MapIgnore(\"IgnoreMe\")]");
    }
}
