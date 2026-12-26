// Copyright © Erickson Lopez. MIT License.
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Gate2ChallengerShard1RegressionTests
{
    [Theory]
    [InlineData("[MapValue(\"Name\", \"throw new System.InvalidOperationException()\")]")]
    [InlineData("[MapNullFallback(\"Name\", \"throw new System.InvalidOperationException()\")]")]
    public void SEC_002_ThrowExpressionInMapValueOrMapNullFallback_EmitsELM026AndBlocksEmission(string attributeSyntax)
    {
        string source = $@"
namespace TestNamespace;

public class Src {{ public string? Name {{ get; set; }} }}
public class Dst {{ public string Name {{ get; set; }} = string.Empty; }}

[Mapper(StrictMapping = false)]
public partial class ThrowExprMapper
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

    [Fact]
    public void CYC_002_ThreeHopCrossMapperCycleViaUseConverterChain_EmitsELM010()
    {
        string source = @"
namespace TestNamespace;

public class Node { public int Value { get; set; } }
public class Dto { public int Value { get; set; } }

[Mapper]
public partial class MapperA : IConverter<Node, Dto>
{
    [UseConverter(typeof(MapperB))]
    public partial Dto MapA(Node source);
    public Dto Convert(Node source) => MapA(source);
}

[Mapper]
public partial class MapperB : IConverter<Node, Dto>
{
    [UseConverter(typeof(MapperC))]
    public partial Dto MapB(Node source);
    public Dto Convert(Node source) => MapB(source);
}

[Mapper]
public partial class MapperC : IConverter<Node, Dto>
{
    [UseConverter(typeof(MapperA))]
    public partial Dto MapC(Node source);
    public Dto Convert(Node source) => MapC(source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM010" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void CYC_002_ThreeHopCrossMapperCycleViaPartialImplementationHelpers_EmitsELM010()
    {
        string source = @"
namespace TestNamespace;

public class NodeA { public NodeB? Next { get; set; } }
public class NodeB { public NodeC? Next { get; set; } }
public class NodeC { public NodeA? Next { get; set; } }
public class DtoA { public DtoB? Next { get; set; } }
public class DtoB { public DtoC? Next { get; set; } }
public class DtoC { public DtoA? Next { get; set; } }

[Mapper]
public partial class MapperA
{
    private readonly MapperB _b = new();
    public partial DtoA MapA(NodeA source);
    private partial DtoB? MapB(NodeB? source);
    private partial DtoB? MapB(NodeB? source) => source is null ? null : _b.MapB(source);
}

[Mapper]
public partial class MapperB
{
    private readonly MapperC _c = new();
    public partial DtoB MapB(NodeB source);
    private partial DtoC? MapC(NodeC? source);
    private partial DtoC? MapC(NodeC? source) => source is null ? null : _c.MapC(source);
}

[Mapper]
public partial class MapperC
{
    private readonly MapperA _a = new();
    public partial DtoC MapC(NodeC source);
    private partial DtoA? MapA(NodeA? source);
    private partial DtoA? MapA(NodeA? source) => source is null ? null : _a.MapA(source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM010" && d.Severity == DiagnosticSeverity.Error);
    }
}
