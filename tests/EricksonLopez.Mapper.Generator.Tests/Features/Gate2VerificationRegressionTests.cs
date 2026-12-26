// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Gate2VerificationRegressionTests
{
    [Fact]
    public void GetConversionStrategy_WhenInternalValueObjectInSameAssembly_ResolvesAndMapsAtRuntime()
    {
        string source = @"
namespace TestNamespace;

[ValueObject]
internal sealed class InternalCtorId
{
    public string Value { get; }
    internal InternalCtorId(string value) { Value = value; }
}

[ValueObject]
internal sealed class InternalFactoryId
{
    public int Value { get; }
    private InternalFactoryId(int value) { Value = value; }
    internal static InternalFactoryId Create(int value) => new InternalFactoryId(value);
}

internal sealed class Src
{
    public string CtorId { get; set; } = string.Empty;
    public int FactoryId { get; set; }
}

internal sealed class Dst
{
    public InternalCtorId CtorId { get; set; } = null!;
    public InternalFactoryId FactoryId { get; set; } = null!;
}

[Mapper]
internal partial class InternalVoMapper
{
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.InternalVoMapper")!;
            var srcType = assembly.GetType("TestNamespace.Src")!;
            var dstType = assembly.GetType("TestNamespace.Dst")!;
            var ctorVoType = assembly.GetType("TestNamespace.InternalCtorId")!;
            var factoryVoType = assembly.GetType("TestNamespace.InternalFactoryId")!;

            object mapper = Activator.CreateInstance(mapperType)!;
            object src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("CtorId")!.SetValue(src, "abc-123");
            srcType.GetProperty("FactoryId")!.SetValue(src, 42);

            object dst = mapperType.GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            object ctorVo = dstType.GetProperty("CtorId")!.GetValue(dst)!;
            object factoryVo = dstType.GetProperty("FactoryId")!.GetValue(dst)!;

            ((string)ctorVoType.GetProperty("Value")!.GetValue(ctorVo)!).Should().Be("abc-123");
            ((int)factoryVoType.GetProperty("Value")!.GetValue(factoryVo)!).Should().Be(42);
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void GetConversionStrategy_WhenInternalValueObjectInExternalAssemblyWithoutFriendAccess_EmitsELM003()
    {
        string externalSource = @"
using EricksonLopez.Mapper;

namespace ExternalAsm;

[ValueObject]
public sealed class ExternalSecretId
{
    public string Value { get; }
    internal ExternalSecretId(string value) { Value = value; }
}
";
        var baseRefs = new List<MetadataReference>(GeneratorTestHelper.DefaultReferences);

        var externalTree = CSharpSyntaxTree.ParseText(externalSource);
        var externalComp = CSharpCompilation.Create(
            "ExternalVoAssembly",
            new[] { externalTree },
            baseRefs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        using var ms = new MemoryStream();
        var emitResult = externalComp.Emit(ms);
        emitResult.Success.Should().BeTrue();
        ms.Position = 0;

        var consumerRefs = new List<MetadataReference>(baseRefs)
        {
            MetadataReference.CreateFromImage(ms.ToArray())
        };

        string consumerSource = @"
using EricksonLopez.Mapper;
using ExternalAsm;

namespace ConsumerNs;

public sealed class Src { public string Id { get; set; } = string.Empty; }
public sealed class Dst { public ExternalSecretId Id { get; set; } = null!; }

[Mapper]
public partial class ConsumerMapper
{
    public partial Dst Map(Src source);
}
";
        var consumerTree = CSharpSyntaxTree.ParseText(consumerSource);
        var consumerComp = CSharpCompilation.Create(
            "ConsumerAssembly",
            new[] { consumerTree },
            consumerRefs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver.RunGeneratorsAndUpdateCompilation(consumerComp, out _, out var diagnostics);

        diagnostics.Should().Contain(d => d.Id == "ELM003" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void ParseUseConverter_WhenConverterTypeInvalid_EmitsOnlyELM013WithoutCascadingErrors()
    {
        string source = @"
namespace TestNamespace;

public sealed class Src { public int X { get; set; } }
public sealed class Dst
{
    public required string UnmappedRequired { get; set; }
    private Dst() { }
}
public sealed class NotAConverter { }

[Mapper]
public partial class BadConverterMapper
{
    [UseConverter(typeof(NotAConverter))]
    public partial Dst Map(Src source);
}
";
        var (diagnostics, generatedSource, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().ContainSingle(d => d.Id == "ELM013" && d.Severity == DiagnosticSeverity.Error);
        diagnostics.Should().NotContain(d => d.Id == "ELM001" || d.Id == "ELM002" || d.Id == "ELM003" || d.Id == "ELM028");
        generatedSource.Should().BeEmpty();
    }

    [Theory]
    [InlineData("[MapValue(\"Name\", \"(throw new System.InvalidOperationException())\")]")]
    [InlineData("[MapNullFallback(\"Name\", \"(throw new System.InvalidOperationException())\")]")]
    public void IsValidExpression_WhenParenthesizedThrowExpressionUsed_EmitsELM026AndBlocksEmission(string attributeSyntax)
    {
        string source = $@"
namespace TestNamespace;

public class Src {{ public string? Name {{ get; set; }} }}
public class Dst {{ public string Name {{ get; set; }} = string.Empty; }}

[Mapper(StrictMapping = false)]
public partial class ParenthesizedThrowExprMapper
{{
    {attributeSyntax}
    public partial Dst Map(Src source);
}}
";
        var (diagnostics, generatedSource, outputCompilation) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM026" && d.Severity == DiagnosticSeverity.Error);
        generatedSource.Should().BeEmpty();
        outputCompilation.GetDiagnostics().Where(d => d.Id == "CS8115").Should().BeEmpty();
    }
}
