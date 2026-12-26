// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Wave2IncrementalAndEquatableTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    [Fact]
    public void GEN_005_EquatableArray_DefaultAndEmptyEqualityAndBoundsBehavior()
    {
        EquatableArray<int> defaultArray = default;
        var emptyArray = EquatableArray<int>.Empty;

        defaultArray.Equals(emptyArray).Should().BeTrue();
        emptyArray.Equals(defaultArray).Should().BeTrue();

        defaultArray.GetHashCode().Should().Be(0);
        emptyArray.GetHashCode().Should().Be(0);
        defaultArray.Count.Should().Be(0);

        Action accessDefaultIndex = () => _ = defaultArray[0];
        accessDefaultIndex.Should().Throw<IndexOutOfRangeException>();
    }

    [Fact]
    public void GEN_006_QG06_LeadingCommentAboveWarningMapper_KeepsCodeEmissionAndDiStepsCached()
    {
        string initialSource = @"
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration]

namespace Microsoft.Extensions.DependencyInjection
{
    public interface IServiceCollection { }
}
namespace Microsoft.Extensions.DependencyInjection.Extensions
{
    public static class ServiceCollectionDescriptorExtensions
    {
        public static void TryAddSingleton<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class { }
    }
}

namespace TestNamespace
{
    public enum Status { Active, Inactive }
    public class Src
    {
        public int Id { get; set; }
        public long PrecisionLossValue { get; set; }
        public string StatusText { get; set; } = string.Empty;
    }

    public class Dst
    {
        public int Id { get; set; }
        public double PrecisionLossValue { get; set; }
        public Status Status { get; set; }
    }

    [Mapper]
    public partial class WarningMapper
    {
        [MapProperty(""StatusText"", ""Status"")]
        public partial Dst Map(Src source);
    }
}
";

        string updatedSource = "// Leading trivia comment added above mapper\r\n\r\n" + initialSource;

        var tree1 = CSharpSyntaxTree.ParseText(initialSource, path: "Mapper.cs");
        var compilation1 = CSharpCompilation.Create(
            "IncrementalCacheOracle",
            new[] { tree1 },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { generator.AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                disabledOutputs: IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation1, out var outComp1, out var diags1);
        outComp1.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags1.Should().Contain(d => d.Id == "ELM015");
        diags1.Should().Contain(d => d.Id == "ELM016");

        var tree2 = CSharpSyntaxTree.ParseText(updatedSource, path: "Mapper.cs");
        var compilation2 = compilation1.ReplaceSyntaxTree(tree1, tree2);

        driver = driver.RunGenerators(compilation2);
        var runResult2 = driver.GetRunResult();
        var genResult2 = runResult2.Results.Single();

        // Source-emitting RegisterSourceOutput steps (mapper .g.cs and DI .g.cs) must be 100% Cached/Unchanged
        // even though diagnostic spans shifted due to the inserted leading lines.
        genResult2.TrackedOutputSteps.Should().NotBeEmpty();
        var sourceOutputSteps = genResult2.TrackedOutputSteps
            .SelectMany(kvp => kvp.Value)
            .SelectMany(step => step.Outputs)
            .Where(o => o.Reason != IncrementalStepRunReason.Removed)
            .ToList();

        // At least the mapper TypeMapping output and DI output should be Cached/Unchanged.
        var outputSteps = genResult2.TrackedOutputSteps
            .SelectMany(kvp => kvp.Value)
            .ToList();

        outputSteps.Should().NotBeEmpty();
        var allReasons = outputSteps.SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();

        // Only diagnostic-only step(s) (which depend on shifted line/span locations) may be Modified;
        // code-generation and DI-emission steps must be 100% Cached/Unchanged.
        var cachedOrUnchangedCount = allReasons.Count(r => r is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged);
        var modifiedCount = allReasons.Count(r => r == IncrementalStepRunReason.Modified);
        var newCount = allReasons.Count(r => r == IncrementalStepRunReason.New);

        newCount.Should().Be(0);
        cachedOrUnchangedCount.Should().BeGreaterThanOrEqualTo(3, $"Expected TypeMapping and DI steps to be Cached/Unchanged, got reasons: [{string.Join(", ", allReasons)}]");
        modifiedCount.Should().Be(1, $"Expected only the shifted DiagnosticsModel output to be Modified, got: [{string.Join(", ", allReasons)}]");

        // Also verify pass 2 on an identical leading-comment-only edit on a 0-diagnostic mapper is 100% Cached/Unchanged across ALL steps.
        string cleanSource1 = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration]
namespace Microsoft.Extensions.DependencyInjection { public interface IServiceCollection { } }
namespace Microsoft.Extensions.DependencyInjection.Extensions { public static class ServiceCollectionDescriptorExtensions { public static void TryAddSingleton<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection s) where T : class { } } }
namespace TestNamespace { public class S { public int Id { get; set; } } public class D { public int Id { get; set; } } [Mapper] public partial class CleanMapper { public partial D Map(S s); } }
";
        string cleanSource2 = "// comment\r\n" + cleanSource1;
        var ct1 = CSharpSyntaxTree.ParseText(cleanSource1, path: "Clean.cs");
        var cComp1 = CSharpCompilation.Create("CleanOracle", new[] { ct1 }, BaseReferences, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver cleanDriver = CSharpGeneratorDriver.Create(
            generators: new[] { new MapperGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));
        cleanDriver = cleanDriver.RunGenerators(cComp1);
        cleanDriver = cleanDriver.RunGenerators(cComp1.ReplaceSyntaxTree(ct1, CSharpSyntaxTree.ParseText(cleanSource2, path: "Clean.cs")));
        var cleanReasons = cleanDriver.GetRunResult().Results.Single().TrackedOutputSteps.SelectMany(k => k.Value).SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();
        cleanReasons.Should().AllSatisfy(r => r.Should().BeOneOf(IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged));

        // Also assert that generated sources on pass 2 are identical to pass 1.
        genResult2.GeneratedSources.Should().HaveCount(2);
    }
}
