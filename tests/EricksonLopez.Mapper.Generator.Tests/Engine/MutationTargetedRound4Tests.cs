// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

public class MutationTargetedRound4Tests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    private static (ImmutableArray<Diagnostic> Diagnostics, List<SyntaxTree> GeneratedTrees, Compilation OutputCompilation) RunGenerator(
        string code,
        string assemblyName = "Round4TestAsm")
    {
        var tree = CSharpSyntaxTree.ParseText(code, path: "Round4.cs");
        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diagnostics);
        var generatedTrees = outputCompilation.SyntaxTrees.Skip(compilation.SyntaxTrees.Length).ToList();
        return (diagnostics, generatedTrees, outputCompilation);
    }

    [Fact]
    public void SymbolTypeHelpers_NestedMappersInStaticStructRecordStructRecordAndInterface_EmitExactOuterDeclarations()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }

public static partial class StaticOuter
{
    [Mapper]
    public partial class MapperInStatic { public partial Dst Map(Src s); }
}

public partial struct StructOuter
{
    [Mapper]
    public partial class MapperInStruct { public partial Dst Map(Src s); }
}

public partial record struct RecordStructOuter
{
    [Mapper]
    public partial class MapperInRecordStruct { public partial Dst Map(Src s); }
}

public partial record RecordOuter
{
    [Mapper]
    public partial class MapperInRecord { public partial Dst Map(Src s); }
}

public partial interface IInterfaceOuter
{
    [Mapper]
    public partial class MapperInInterface { public partial Dst Map(Src s); }
}
";
        var (diags, trees, outputComp) = RunGenerator(code);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        var allText = string.Join("\n", trees.Select(t => t.ToString()));

        allText.Should().Contain("public static partial class StaticOuter");
        allText.Should().Contain("public partial struct StructOuter");
        allText.Should().Contain("public partial record struct RecordStructOuter");
        allText.Should().Contain("public partial record RecordOuter");
        allText.Should().Contain("public partial interface IInterfaceOuter");
        outputComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void PolymorphismResolver_MultiLevelClassHierarchyRegisteredOutOfOrder_SortsDerivedTypesBeforeBaseTypes()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public abstract class Animal { public string Name { get; set; } = string.Empty; }
public class Mammal : Animal { public int Legs { get; set; } }
public class Dog : Mammal { public string Breed { get; set; } = string.Empty; }
public class Cat : Mammal { public bool Indoor { get; set; } }

public abstract class AnimalDto { public string Name { get; set; } = string.Empty; }
public class MammalDto : AnimalDto { public int Legs { get; set; } }
public class DogDto : MammalDto { public string Breed { get; set; } = string.Empty; }
public class CatDto : MammalDto { public bool Indoor { get; set; } }

[Mapper]
public partial class PetMapper
{
    [MapDerivedType(typeof(Mammal), typeof(MammalDto))]
    [MapDerivedType(typeof(Cat), typeof(CatDto))]
    [MapDerivedType(typeof(Dog), typeof(DogDto))]
    public partial AnimalDto Map(Animal source);

    public partial MammalDto MapMammal(Mammal source);
    public partial DogDto MapDog(Dog source);
    public partial CatDto MapCat(Cat source);
}
";
        var (diags, trees, outputComp) = RunGenerator(code);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outputComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        string mapperText = trees.First(t => t.FilePath.Contains("PetMapper")).ToString();
        int catIdx = mapperText.IndexOf("global::App.Cat ", StringComparison.Ordinal);
        int dogIdx = mapperText.IndexOf("global::App.Dog ", StringComparison.Ordinal);
        int mammalIdx = mapperText.IndexOf("global::App.Mammal ", StringComparison.Ordinal);

        catIdx.Should().BeGreaterThan(0);
        dogIdx.Should().BeGreaterThan(0);
        mammalIdx.Should().BeGreaterThan(catIdx);
        mammalIdx.Should().BeGreaterThan(dogIdx);
    }

    [Fact]
    public void MethodSignatureCollector_UnsupportedGenericTwoParamVoidAndClassEnumStrategy_BehavesPredictably()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public enum SrcColor { Red = 1, Blue = 2 }
public enum DstColor { red = 10, blue = 20 }

[Mapper]
[EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
public partial class EnumCaseMapper
{
    public partial DstColor MapColor(SrcColor c);
}

[Mapper]
public partial class BadSignaturesMapper
{
    public partial void Update(SrcColor a, DstColor b);
    public partial T MapGeneric<T>(T input);
    public partial int ZeroParam();
}
";
        var (diags, trees, _) = RunGenerator(code);
        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("Two-parameter void"));
        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("Generic mapping method"));
        diags.Should().Contain(d => d.Id == "ELM028" && d.GetMessage().Contains("exactly one parameter"));

        string enumText = trees.First(t => t.FilePath.Contains("EnumCaseMapper")).ToString();
        enumText.Should().Contain("DstColor.red");
        enumText.Should().Contain("DstColor.blue");
    }

    [Fact]
    public void ParameterMappingResolver_IgnoredDefaultCtorParamsAndDotPath_WorksEndToEnd()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public class Inner { public string Title { get; set; } = string.Empty; }
public class Src
{
    public Inner Nested { get; set; } = new();
    public string Code { get; set; } = string.Empty;
}

public class DstCtor
{
    public DstCtor(string title, int skipped = 42, string code = """")
    {
        Title = title;
        Skipped = skipped;
        Code = code;
    }

    public string Title { get; }
    public int Skipped { get; }
    public string Code { get; }
}

[Mapper]
public partial class CtorMapper
{
    [MapProperty(""Nested.Title"", ""title"")]
    [MapIgnore(""skipped"")]
    public partial DstCtor Map(Src src);
}
";
        var (diags, trees, outputComp) = RunGenerator(code);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        string mapperText = trees.First(t => t.FilePath.Contains("CtorMapper")).ToString();
        mapperText.Should().Contain("code: ");
        mapperText.Should().NotContain("skipped:");
        outputComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void ParameterMappingResolver_NullableDotPathToNonNullableCtorParam_EmitsELM004()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public class Inner { public string Title { get; set; } = string.Empty; }
public class Src { public Inner? Nested { get; set; } }
public class DstCtor
{
    public DstCtor(string title) { Title = title; }
    public string Title { get; }
}

[Mapper]
public partial class NullablePathCtorMapper
{
    [MapProperty(""Nested.Title"", ""title"")]
    public partial DstCtor Map(Src src);
}
";
        var (diags, _, _) = RunGenerator(code);
        diags.Should().Contain(d => d.Id == "ELM004");
    }

    [Fact]
    public void CodeEmitter_ParamCollisionNamesNullableStructAndJaggedArrays_CompilesCleanly()
    {
        const string code = @"
using EricksonLopez.Mapper;
namespace App;

public struct PointSrc { public int X { get; set; } public int Y { get; set; } }
public struct PointDst { public int X { get; set; } public int Y { get; set; } }

public class ArraySrc { public int[][] Matrix { get; set; } = System.Array.Empty<int[]>(); }
public class ArrayDst { public int[][] Matrix { get; set; } = System.Array.Empty<int[]>(); }

[Mapper]
public interface InconsistentNameInterface
{
    ArrayDst MapMatrix(ArraySrc s);
}

[Mapper]
public partial class CollisionMapper
{
    public partial PointDst? MapNullablePoint(PointSrc? target);
    public partial PointDst MapNonNullPoint(PointSrc? derivedSource);
    public partial PointDst MapThird(PointSrc? __srcVal);
}
";
        var (diags, trees, outputComp) = RunGenerator(code);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outputComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        string collisionText = trees.First(t => t.FilePath.Contains("CollisionMapper")).ToString();
        collisionText.Should().Contain("if (!target.HasValue) return null;");
        collisionText.Should().Contain("if (!derivedSource.HasValue) throw new global::System.ArgumentNullException(nameof(derivedSource));");
        collisionText.Should().Contain("var ___srcVal = __srcVal.Value;");

        string ifaceText = trees.First(t => t.FilePath.Contains("InconsistentNameInterface")).ToString();
        ifaceText.Should().Contain("InconsistentNameInterfaceImpl : InconsistentNameInterface");
        ifaceText.Should().Contain("new int[");
    }

    [Fact]
    public void ConversionStrategyFactory_ImmutableFrozenAndComparer_EmitsExpectedStrategies()
    {
        const string code = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using EricksonLopez.Mapper;
namespace App;

public class CollSrc
{
    public Dictionary<string, int> Dict { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Set { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public FrozenDictionary<string, int> FrozenDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public FrozenSet<string> FrozenSet { get; set; } = FrozenSet<string>.Empty;
    public Dictionary<string, int> DictToFrozen { get; set; } = new();
    public HashSet<string> SetToFrozen { get; set; } = new();
    public List<int> Items { get; set; } = new();
    public List<int> ImmList { get; set; } = new();
}

public class CollDst
{
    public Dictionary<string, int> Dict { get; set; } = new();
    public HashSet<string> Set { get; set; } = new();
    public FrozenDictionary<string, int> FrozenDict { get; set; } = FrozenDictionary<string, int>.Empty;
    public FrozenSet<string> FrozenSet { get; set; } = FrozenSet<string>.Empty;
    public FrozenDictionary<string, int> DictToFrozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public FrozenSet<string> SetToFrozen { get; set; } = FrozenSet<string>.Empty;
    public ImmutableArray<int> Items { get; set; }
    public ImmutableList<int> ImmList { get; set; } = ImmutableList<int>.Empty;
}

public class CollAltDst
{
    public IImmutableList<int> Items { get; set; } = ImmutableList<int>.Empty;
    public ImmutableHashSet<string> Set { get; set; } = ImmutableHashSet<string>.Empty;
    public IImmutableSet<string> FrozenSet { get; set; } = ImmutableHashSet<string>.Empty;
    public ImmutableDictionary<string, int> Dict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public IImmutableDictionary<string, int> FrozenDict { get; set; } = ImmutableDictionary<string, int>.Empty;
}

[Mapper]
public partial class CollectionStrategiesMapper
{
    public partial CollDst Map(CollSrc s);
    public partial CollAltDst MapAlt(CollSrc s);
}
";
        var (diags, trees, outputComp) = RunGenerator(code);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outputComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        string mapperText = trees.First(t => t.FilePath.Contains("CollectionStrategiesMapper")).ToString();
        mapperText.Should().Contain("Comparer");
        mapperText.Should().Contain("ImmutableArray.CreateBuilder");
        mapperText.Should().Contain("ImmutableList.CreateBuilder");
        mapperText.Should().Contain("ToImmutableHashSet");
        mapperText.Should().Contain("ToImmutableDictionary");
        mapperText.Should().Contain("ToFrozenDictionary");
        mapperText.Should().Contain("ToFrozenSet");
    }

    [Fact]
    public void DependencyInjectionEmitter_WhenMethodNameInvalidAndOuterTypePrivate_SanitizesAndSkips()
    {
        const string diStubs = @"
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
}";
        const string code = @"
using EricksonLopez.Mapper;
[assembly: GenerateMapperRegistration(MethodName = ""class"")]

namespace App;

public class Src { public int X { get; set; } }
public class Dst { public int X { get; set; } }

public partial class PublicOuter
{
    private partial class HiddenOuter
    {
        [Mapper]
        public partial class HiddenMapper { public partial Dst Map(Src s); }
    }
}

[Mapper]
public partial class VisibleMapper { public partial Dst Map(Src s); }
";
        var stubTree = CSharpSyntaxTree.ParseText(diStubs, path: "DiStubs.cs");
        var tree = CSharpSyntaxTree.ParseText(code, path: "Round4Di.cs");
        var compilation = CSharpCompilation.Create(
            "123-My!Asm",
            new[] { stubTree, tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var generator = new MapperGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var diags);
        var trees = outputCompilation.SyntaxTrees.Skip(compilation.SyntaxTrees.Length).ToList();

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        var diTree = trees.FirstOrDefault(t => t.ToString().Contains("IServiceCollection"));
        diTree.Should().NotBeNull();
        string diText = diTree!.ToString();
        diText.Should().Contain("_class(");
        diText.Should().Contain("VisibleMapper");
        diText.Should().NotContain("HiddenMapper");
    }
}
