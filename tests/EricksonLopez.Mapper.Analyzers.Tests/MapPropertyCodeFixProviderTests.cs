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

public class MapPropertyCodeFixProviderTests
{
    private static DiagnosticDescriptor CreateUnmappedDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member '{0}' is unmapped");

    private static DiagnosticDescriptor CreateMalformedDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM001", "Destination member is unmapped without quotes");

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenRealGeneratorEmitsELM001_ShouldAddMapPropertyForActualSourcePropertyAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public class Source { public int SourceUnmappedProperty { get; set; } }
public class Dest { public int UnmappedProperty { get; set; } }

[Mapper]
public partial class MyMapper
{
    public partial Dest Map(Source source);
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapPropertyCodeFixProvider(),
            source,
            "ELM001");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapProperty(\"SourceUnmappedProperty\", \"UnmappedProperty\")]");
        actions[0].EquivalenceKey.Should().Be("MapProperty_SourceUnmappedProperty_UnmappedProperty");
        updatedText.Should().Contain("[MapProperty(\"SourceUnmappedProperty\", \"UnmappedProperty\")]");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public void FixableDiagnosticIds_WhenQueried_ShouldContainELM001()
    {
        var provider = new MapPropertyCodeFixProvider();
        provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be("ELM001");
        provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenNodeIsNotMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapPropertyCodeFixProvider();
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
        var provider = new MapPropertyCodeFixProvider();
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
        var provider = new MapPropertyCodeFixProvider();
        string source = "namespace TestNamespace; public class Source { public int SourceUnmappedProperty { get; set; } } public class Dest { public int UnmappedProperty { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "UnmappedProperty");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapProperty(\"SourceUnmappedProperty\", \"UnmappedProperty\")]");
        actions[0].EquivalenceKey.Should().Be("MapProperty_SourceUnmappedProperty_UnmappedProperty");
    }

    [Theory]
    [InlineData("No quotes in message")]
    [InlineData("Unmapped property 'OnlyOneQuote")]
    [InlineData("'LeadingQuoteOnly")]
    [InlineData("a'QuoteAtOneOnly")]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticMessageHasMalformedQuotes_ShouldNotRegisterCodeFix(string message)
    {
        var provider = new MapPropertyCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM001", "Title", message, "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source { public int SourceProp { get; set; } } public class Dest { public int Prop { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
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
        var provider = new MapPropertyCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM001", "Title", "a'Prop'b", "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source { public int SourceProp { get; set; } } public class Dest { public int Prop { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: customDescriptor,
            span: new TextSpan(mapIndex, 3));

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapProperty(\"SourceProp\", \"Prop\")]");
    }

    [Fact]
    public async Task CodeAction_WhenInvoked_ShouldAddMapPropertyAttributeWithCorrectArguments()
    {
        var provider = new MapPropertyCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class Source { public int SourceAge { get; set; } } public class Dest { public int Age { get; set; } } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = sourceText.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "Age");

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add [MapProperty(\"SourceAge\", \"Age\")]");
        action.EquivalenceKey.Should().Be("MapProperty_SourceAge_Age");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        text.ToString().Should().Contain("[EricksonLopez.Mapper.MapProperty(\"SourceAge\", \"Age\")]");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticNotOnMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapPropertyCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { private int _field; }",
            descriptor: CreateUnmappedDescriptor(),
            span: new TextSpan(68, 6),
            messageArgs: "UnmappedProperty");

        actions.Should().BeEmpty();
    }
}
