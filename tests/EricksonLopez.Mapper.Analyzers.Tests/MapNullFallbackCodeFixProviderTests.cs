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

public class MapNullFallbackCodeFixProviderTests
{
    private static DiagnosticDescriptor CreateNullabilityDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch for '{0}': cannot assign '{1}' to '{2}'");

    private static DiagnosticDescriptor CreateMalformedDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM004", "Nullability mismatch without quotes");

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenRealGeneratorEmitsELM004_ShouldAddSafeFallbackAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public class Source { public string? NullableProp { get; set; } }
public class Dest { public string NullableProp { get; set; } = string.Empty; }

[Mapper]
public partial class MyMapper
{
    public partial Dest Map(Source source);
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapNullFallbackCodeFixProvider(),
            source,
            "ELM004");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"NullableProp\", \"string.Empty\")]");
        actions[0].EquivalenceKey.Should().Be("MapNullFallback_NullableProp");
        updatedText.Should().Contain("[MapNullFallback(\"NullableProp\", \"string.Empty\")]");
        updatedText.Should().NotContain("default!");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public void FixableDiagnosticIds_WhenQueried_ShouldContainELM004()
    {
        var provider = new MapNullFallbackCodeFixProvider();
        provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be("ELM004");
        provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenNodeIsNotMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapNullFallbackCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public class MyClass { }",
            descriptor: CreateNullabilityDescriptor(),
            span: new TextSpan(25, 7),
            messageArgs: new object[] { "NullableProp", "string?", "string" });

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticMessageIsMalformed_ShouldNotRegisterCodeFix()
    {
        var provider = new MapNullFallbackCodeFixProvider();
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
        var provider = new MapNullFallbackCodeFixProvider();
        string source = "namespace TestNamespace; public class Source { public string? NullableProp { get; set; } } public class Dest { public string NullableProp { get; set; } = string.Empty; } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateNullabilityDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "NullableProp", "string?", "string" });

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"NullableProp\", \"string.Empty\")]");
        actions[0].EquivalenceKey.Should().Be("MapNullFallback_NullableProp");
    }

    [Theory]
    [InlineData("No quotes in message")]
    [InlineData("Nullability mismatch for 'OnlyOneQuote")]
    [InlineData("'LeadingQuoteOnly")]
    [InlineData("a'QuoteAtOneOnly")]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticMessageHasMalformedQuotes_ShouldNotRegisterCodeFix(string message)
    {
        var provider = new MapNullFallbackCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM004", "Title", message, "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source {} public class Dest { public string Prop { get; set; } = string.Empty; } public partial class MyMapper { public partial Dest Map(Source s); }";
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
        var provider = new MapNullFallbackCodeFixProvider();
        var customDescriptor = new DiagnosticDescriptor("ELM004", "Title", "a'Prop'b", "Category", DiagnosticSeverity.Error, true);
        string source = "namespace TestNamespace; public class Source {} public class Dest { public string Prop { get; set; } = string.Empty; } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: customDescriptor,
            span: new TextSpan(mapIndex, 3));

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapNullFallback(\"Prop\", \"string.Empty\")]");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticNotOnMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapNullFallbackCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { private int _field; }",
            descriptor: CreateNullabilityDescriptor(),
            span: new TextSpan(68, 6),
            messageArgs: "NullableProperty");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task CodeAction_WhenInvoked_ShouldAddMapNullFallbackAttributeWithTypeAppropriateFallback()
    {
        var provider = new MapNullFallbackCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class Source { public string? Name { get; set; } } public class Dest { public string Name { get; set; } = string.Empty; } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = sourceText.IndexOf("Map(Source", StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateNullabilityDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: new object[] { "Name", "string?", "string" });

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add [MapNullFallback(\"Name\", \"string.Empty\")]");
        action.EquivalenceKey.Should().Be("MapNullFallback_Name");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        text.ToString().Should().Contain("[EricksonLopez.Mapper.MapNullFallback(\"Name\", \"string.Empty\")]");
    }
}
