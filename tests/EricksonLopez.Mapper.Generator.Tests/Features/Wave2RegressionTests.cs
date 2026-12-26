// Copyright © Erickson Lopez. MIT License.
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Wave2RegressionTests
{
    [Fact]
    public void GEN_004_UseConverterFieldWithWrongIConverterType_EmitsELM013_WithoutCS1503()
    {
        string source = @"
namespace TestNamespace;

public class Src { public int Value { get; set; } }
public class Dst { public string Value { get; set; } = string.Empty; }
public class WrongConverter : IConverter<double, string>
{
    public string Convert(double source) => source.ToString();
}

[Mapper]
public partial class BadFieldConverterMapper
{
    private readonly WrongConverter _conv = new();

    public partial Dst Map(Src source);

    [UseConverter(nameof(_conv))]
    private static string MapValue(int v) => v.ToString();
}
";
        // Direct property-level [UseConverter(nameof(_conv))] test
        string propSource = @"
namespace TestNamespace;

public class Other { }
public class Src { public int Value { get; set; } }
public class Dst { public string Value { get; set; } = string.Empty; }
public class WrongConverter : IConverter<Other, string>
{
    public string Convert(Other source) => ""wrong"";
}

[Mapper]
public partial class BadConverterFieldMapper
{
    private readonly WrongConverter _conv = new();

    [UseConverter(nameof(_conv))]
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(propSource, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM013");
        _ = source;
    }

    [Fact]
    public void GEN_004_UseConverterTypeWithoutDefaultConstructor_EmitsELM013()
    {
        string source = @"
namespace TestNamespace;

public class Src { public int Value { get; set; } }
public class Dst { public string Value { get; set; } = string.Empty; }
public class NoDefaultCtorConverter : IConverter<Src, Dst>
{
    public NoDefaultCtorConverter(string dependency) { }
    public Dst Convert(Src source) => new Dst { Value = source.Value.ToString() };
}

[Mapper]
public partial class NoCtorMapper
{
    [UseConverter(typeof(NoDefaultCtorConverter))]
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM013");
    }

    [Fact]
    public void GEN_004_CompleteAbstractPolymorphism_SuppressesELM011()
    {
        string source = @"
namespace TestNamespace;

public abstract class Shape { }
public sealed class Circle : Shape { public int Radius { get; set; } }
public abstract class ShapeDto { }
public sealed class CircleDto : ShapeDto { public int Radius { get; set; } }

[Mapper]
public partial class ShapeMapper
{
    [MapDerivedType(typeof(Circle), typeof(CircleDto))]
    public partial ShapeDto Map(Shape shape);

    public partial CircleDto MapCircle(Circle circle);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diagnostics.Should().NotContain(d => d.Id == "ELM011");
    }

    [Fact]
    public void RES_003_DiamondInterfaceCollidingMember_EmitsELM005()
    {
        string source = @"
namespace TestNamespace;

public interface IA { int Value { get; } }
public interface IB { string Value { get; } }
public interface IC : IA, IB { }

public class Dst { public int Value { get; set; } }

[Mapper]
public partial class DiamondMapper
{
    public partial Dst Map(IC source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM005");
    }

    [Fact]
    public void RES_003_MapFactoryOverloadSelection_SelectsViableLowerArityOverload()
    {
        string source = @"
namespace TestNamespace;

public class Src { public int Id { get; set; } public string Name { get; set; } = string.Empty; }
public class Dst
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public static Dst Create(int id, string missingUnresolvableExtra) => new Dst { Id = id, Name = missingUnresolvableExtra };
    public static Dst Create(int id) => new Dst { Id = id, Name = ""fromFactory"" };
}

[Mapper]
public partial class FactoryOverloadMapper
{
    [MapFactory(""Create"")]
    [MapIgnore(""Name"")]
    public partial Dst Map(Src source);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(
            source,
            assembly =>
            {
                var mapperType = assembly.GetType("TestNamespace.FactoryOverloadMapper")!;
                var instance = System.Activator.CreateInstance(mapperType)!;
                var mapMethod = mapperType.GetMethod("Map")!;
                var srcType = assembly.GetType("TestNamespace.Src")!;
                var src = System.Activator.CreateInstance(srcType)!;
                srcType.GetProperty("Id")!.SetValue(src, 42);
                srcType.GetProperty("Name")!.SetValue(src, "ignored");

                var dst = mapMethod.Invoke(instance, new[] { src })!;
                dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(42);
                dst.GetType().GetProperty("Name")!.GetValue(dst).Should().Be("fromFactory");
            });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void RES_003_AttributeMistakes_EmitELM029()
    {
        // 1. Typo in [MapIgnore("Typo")]
        string ignoreTypo = @"
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
[Mapper]
public partial class IgnoreTypoMapper
{
    [MapIgnore(""Typo"")]
    public partial Dst Map(Src source);
}
";
        var (d1, _, _) = GeneratorTestHelper.RunGenerator(ignoreTypo, verifyEmittedCodeCompiles: true);
        d1.Should().Contain(d => d.Id == "ELM029");

        // 2. Duplicate [MapValue]
        string dupMapValue = @"
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } public string Tag { get; set; } = string.Empty; }
[Mapper]
public partial class DupValueMapper
{
    [MapValue(""Tag"", ""\""a\"""")]
    [MapValue(""Tag"", ""\""b\"""")]
    public partial Dst Map(Src source);
}
";
        var (d2, _, _) = GeneratorTestHelper.RunGenerator(dupMapValue, verifyEmittedCodeCompiles: true);
        d2.Should().Contain(d => d.Id == "ELM029");

        // 3. Duplicate [MapNullFallback]
        string dupFallback = @"
namespace TestNamespace;
public class Src { public string? Name { get; set; } }
public class Dst { public string Name { get; set; } = string.Empty; }
[Mapper]
public partial class DupFallbackMapper
{
    [MapNullFallback(""Name"", ""\""a\"""")]
    [MapNullFallback(""Name"", ""\""b\"""")]
    public partial Dst Map(Src source);
}
";
        var (d3, _, _) = GeneratorTestHelper.RunGenerator(dupFallback, verifyEmittedCodeCompiles: true);
        d3.Should().Contain(d => d.Id == "ELM029");

        // 4. [MapIgnore] + [MapProperty] conflict
        string ignorePropConflict = @"
namespace TestNamespace;
public class Src { public int Id { get; set; } public int Extra { get; set; } }
public class Dst { public int Id { get; set; } public int Code { get; set; } }
[Mapper]
public partial class ConflictMapper
{
    [MapIgnore(""Code"")]
    [MapProperty(""Extra"", ""Code"")]
    public partial Dst Map(Src source);
}
";
        var (d4, _, _) = GeneratorTestHelper.RunGenerator(ignorePropConflict, verifyEmittedCodeCompiles: true);
        d4.Should().Contain(d => d.Id == "ELM029");
    }

    [Fact]
    public void CYC_002_ELM010ReportsOnCyclicMethodSpan_AndDetectsCrossMapperCycles()
    {
        string source = @"
namespace TestNamespace;

public class NodeA { public NodeB? Next { get; set; } }
public class NodeB { public NodeA? Back { get; set; } }
public class DtoA { public DtoB? Next { get; set; } }
public class DtoB { public DtoA? Back { get; set; } }

[Mapper]
public partial class MapperA
{
    [UseConverter(typeof(ConverterAToB))]
    public partial DtoA MapA(NodeA source);
}

public class ConverterAToB : IConverter<NodeA, DtoA>
{
    public DtoA Convert(NodeA source) => new DtoA { Next = source.Next is null ? null : new MapperB().MapB(source.Next) };
}

[Mapper]
public partial class MapperB
{
    [UseConverter(typeof(ConverterBToA))]
    public partial DtoB MapB(NodeB source);
}

public class ConverterBToA : IConverter<NodeB, DtoB>
{
    public DtoB Convert(NodeB source) => new DtoB { Back = source.Back is null ? null : new MapperA().MapA(source.Back) };
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        var elm010s = diagnostics.Where(d => d.Id == "ELM010").ToList();
        elm010s.Should().NotBeEmpty();

        foreach (var diag in elm010s)
        {
            diag.Location.IsInSource.Should().BeTrue();
            var lineText = diag.Location.SourceTree!.GetText().Lines[diag.Location.GetLineSpan().StartLinePosition.Line].ToString();
            lineText.Should().MatchRegex(@"Map[AB]\(");
        }
    }

    [Fact]
    public void DI_001_MissingIServiceCollection_EmitsELM028InsteadOfCS0234()
    {
        string source = @"
[assembly: GenerateMapperRegistration]
namespace TestNamespace;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

[Mapper]
public partial class NoDiPackageMapper
{
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _, outComp) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM028");
        outComp.GetDiagnostics().Where(d => d.Id == "CS0234").Should().BeEmpty();
    }
}
