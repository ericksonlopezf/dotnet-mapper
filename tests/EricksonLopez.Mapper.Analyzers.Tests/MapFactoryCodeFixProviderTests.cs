// Copyright © Erickson Lopez. MIT License.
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

public class MapFactoryCodeFixProviderTests
{
    private static DiagnosticDescriptor CreateDescriptor()
        => CodeFixTestHelper.CreateDescriptor("ELM007", "Type '{0}' has multiple ambiguous constructors");

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenRealGeneratorEmitsELM007_ShouldAddMapFactoryAttributeAndCompileCleanly()
    {
        var source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public class Source { public int Id { get; set; } public string Name { get; set; } = string.Empty; }
public class Dest
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Dest(int id, string name) { Id = id; Name = name; }
    public Dest(string name, int id) { Id = id; Name = name; }
    public static Dest Create(int id, string name) => new Dest(id, name);
}

[Mapper]
public partial class MyMapper
{
    public partial Dest Map(Source source);
}
";
        var (actions, updatedText, postFixErrors) = await CodeFixTestHelper.RunRealGeneratorCodeFixAsync(
            new MapFactoryCodeFixProvider(),
            source,
            "ELM007");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapFactory(\"Create\")]");
        actions[0].EquivalenceKey.Should().Be("MapFactory_Create");
        updatedText.Should().Contain("[MapFactory(\"Create\")]");
        postFixErrors.Should().BeEmpty();
    }

    [Fact]
    public void FixableDiagnosticIds_WhenQueried_ShouldContainELM007()
    {
        var provider = new MapFactoryCodeFixProvider();
        provider.FixableDiagnosticIds.Should().ContainSingle().Which.Should().Be("ELM007");
        provider.GetFixAllProvider().Should().Be(WellKnownFixAllProviders.BatchFixer);
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenNodeNotMethod_DoesNotRegisterCodeFix()
    {
        var provider = new MapFactoryCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public class MyClass { }",
            descriptor: CreateDescriptor(),
            span: new TextSpan(25, 7),
            messageArgs: "Dest");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenValidDiagnostic_RegistersExpectedCodeAction()
    {
        var provider = new MapFactoryCodeFixProvider();
        string source = "namespace TestNamespace; public class Source {} public class Dest { public static Dest Create() => new Dest(); } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", System.StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "Dest");

        actions.Should().ContainSingle();
        actions[0].Title.Should().Be("Add [MapFactory(\"Create\")]");
        actions[0].EquivalenceKey.Should().Be("MapFactory_Create");
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenTargetHasNoFactoryMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapFactoryCodeFixProvider();
        string source = "namespace TestNamespace; public class Source {} public class Dest { } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = source.IndexOf("Map(Source", System.StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: source,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "Dest");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task RegisterCodeFixesAsync_WhenDiagnosticNotOnMethod_ShouldNotRegisterCodeFix()
    {
        var provider = new MapFactoryCodeFixProvider();
        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: "namespace TestNamespace; public partial class MyMapper { private int _field; }",
            descriptor: CreateDescriptor(),
            span: new TextSpan(68, 6),
            messageArgs: "Dest");

        actions.Should().BeEmpty();
    }

    [Fact]
    public async Task CodeAction_WhenInvoked_ShouldAddMapFactoryAttributeWithCorrectArguments()
    {
        var provider = new MapFactoryCodeFixProvider();
        string sourceText = "namespace TestNamespace; public class Source {} public class Dest { public static Dest Create() => new Dest(); } public partial class MyMapper { public partial Dest Map(Source s); }";
        int mapIndex = sourceText.IndexOf("Map(Source", System.StringComparison.Ordinal);

        var actions = await CodeFixTestHelper.GetRegisteredCodeActionsAsync(
            provider,
            sourceText: sourceText,
            descriptor: CreateDescriptor(),
            span: new TextSpan(mapIndex, 3),
            messageArgs: "Dest");

        actions.Should().ContainSingle();
        var action = actions[0];
        action.Title.Should().Be("Add [MapFactory(\"Create\")]");
        action.EquivalenceKey.Should().Be("MapFactory_Create");

        var operations = await action.GetOperationsAsync(CancellationToken.None);
        var applyChanges = operations.OfType<ApplyChangesOperation>().FirstOrDefault();
        applyChanges.Should().NotBeNull();

        var changedDoc = applyChanges!.ChangedSolution.Projects.SelectMany(p => p.Documents).First();
        var text = await changedDoc.GetTextAsync();
        text.ToString().Should().Contain("[EricksonLopez.Mapper.MapFactory(\"Create\")]");
    }
}
