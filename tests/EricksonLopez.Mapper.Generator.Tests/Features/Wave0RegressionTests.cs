// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

using EricksonLopez.Mapper.Generator.Tests.Infrastructure;

public class Wave0RegressionTests
{
    [Theory]
    [InlineData("[MapValue(\"Status\", \"1; System.Environment.Exit(1)\")]")]
    [InlineData("[MapNullFallback(\"Name\", \"\\\"x\\\"; throw new System.Exception()\")]")]
    [InlineData("[MapFactory(\"Create(); System.Console.WriteLine()\")]")]
    [InlineData("[UseConverter(\"conv; System.GC.Collect()\")]")]
    public void ELM_AUDIT_SEC_002_AstInjectionPayloads_EmitELM026AndBlockEmission(string attributeSyntax)
    {
        string source = $@"
namespace TestNamespace;

public class Source
{{
    public string? Name {{ get; set; }}
    public int Status {{ get; set; }}
}}

public class Dest
{{
    public string Name {{ get; set; }} = string.Empty;
    public int Status {{ get; set; }}
    public static Dest Create() => new Dest();
}}

[Mapper(StrictMapping = false)]
public partial class InjectionMapper
{{
    private readonly object conv = new object();

    {attributeSyntax}
    public partial Dest Map(Source source);
}}
";
        var (diagnostics, output, outputCompilation) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM026" && d.Severity == DiagnosticSeverity.Error);
        outputCompilation.SyntaxTrees.Skip(1).Should().BeEmpty("ELM026 must block emission of injected payload");
        output.Should().BeEmpty();
    }

    [Fact]
    public void ELM_AUDIT_CONV_001_SelfReferentialValueObject_EmitsELM003WithoutStackOverflow()
    {
        string source = @"
namespace TestNamespace;

[ValueObject]
public sealed class RecursiveVo
{
    public RecursiveVo Value { get; }
    public RecursiveVo(RecursiveVo value) { Value = value; }
}

public class Source { public int Id { get; set; } }
public class Dest { public RecursiveVo Id { get; set; } = null!; }

[Mapper]
public partial class RecursiveVoMapper
{
    public partial Dest Map(Source source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM003" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void ELM_AUDIT_CONV_002_SameTypeMutableContainers_DeepCloneAndIsolateMutationsAtRuntime()
    {
        string source = @"
using System.Collections.Generic;

namespace TestNamespace;

public class ContainerSource
{
    public List<int> Numbers { get; set; } = new();
    public int[] ArrayNumbers { get; set; } = System.Array.Empty<int>();
    public HashSet<string> Tags { get; set; } = new();
    public Dictionary<string, int> Scores { get; set; } = new();
}

public class ContainerTarget
{
    public List<int> Numbers { get; set; } = new();
    public int[] ArrayNumbers { get; set; } = System.Array.Empty<int>();
    public HashSet<string> Tags { get; set; } = new();
    public Dictionary<string, int> Scores { get; set; } = new();
}

[Mapper]
public partial class ContainerCloneMapper
{
    public partial ContainerTarget Map(ContainerSource source);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.ContainerSource")!;
            var dstType = assembly.GetType("TestNamespace.ContainerTarget")!;
            var mapperType = assembly.GetType("TestNamespace.ContainerCloneMapper")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic src = Activator.CreateInstance(srcType)!;

            var srcList = new List<int> { 1, 2, 3 };
            var srcArray = new[] { 10, 20, 30 };
            var srcSet = new HashSet<string> { "alpha", "beta" };
            var srcDict = new Dictionary<string, int> { ["one"] = 1, ["two"] = 2 };

            src.Numbers = srcList;
            src.ArrayNumbers = srcArray;
            src.Tags = srcSet;
            src.Scores = srcDict;

            dynamic dst = mapper.Map(src);

            List<int> dstList = dst.Numbers;
            int[] dstArray = dst.ArrayNumbers;
            HashSet<string> dstSet = dst.Tags;
            Dictionary<string, int> dstDict = dst.Scores;

            ReferenceEquals(srcList, dstList).Should().BeFalse();
            ReferenceEquals(srcArray, dstArray).Should().BeFalse();
            ReferenceEquals(srcSet, dstSet).Should().BeFalse();
            ReferenceEquals(srcDict, dstDict).Should().BeFalse();

            dstList.Should().Equal(1, 2, 3);
            dstArray.Should().Equal(10, 20, 30);
            dstSet.Should().BeEquivalentTo(new[] { "alpha", "beta" });
            dstDict.Should().Contain(new KeyValuePair<string, int>("one", 1));
            dstDict.Should().Contain(new KeyValuePair<string, int>("two", 2));

            // Mutating destination containers must never corrupt source containers
            dstList.Add(99);
            dstArray[0] = 999;
            dstSet.Add("mutated");
            dstDict["mutated"] = 999;

            srcList.Should().Equal(1, 2, 3);
            srcArray[0].Should().Be(10);
            srcSet.Should().NotContain("mutated");
            srcDict.Should().NotContainKey("mutated");
        }, treatWarningsAsErrors: true);

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void ELM_AUDIT_CONV_003_MultiPropertyClassWithValuePropertyWithoutAttribute_EmitsELM003()
    {
        string source = @"
namespace TestNamespace;

public class MultiPropEntity
{
    public string Value { get; set; } = string.Empty;
    public string SecretMetadata { get; set; } = string.Empty;
    public MultiPropEntity(string value) { Value = value; }
}

public class Source { public MultiPropEntity Item { get; set; } = new(""x""); }
public class Dest { public string Item { get; set; } = string.Empty; }

[Mapper]
public partial class StrictVoMapper
{
    public partial Dest Map(Source source);
}
";
        var (diagnostics, output, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM003" && d.Severity == DiagnosticSeverity.Error);
        output.Should().NotContain("source.Item.Value");
    }

    [Fact]
    public void ELM_AUDIT_CONV_004_FlagsEnumByNameAndByValue_PreserveCompositeFlags_AndNonFlagsRejectUndefined()
    {
        string source = @"
using System;

namespace TestNamespace;

[Flags]
public enum SourcePerms { None = 0, Read = 1, Write = 2, Execute = 4 }

[Flags]
public enum TargetPerms { None = 0, Read = 10, Write = 20, Execute = 40 }

[Flags]
public enum TargetSameValPerms { None = 0, Read = 1, Write = 2, Execute = 4 }

public enum SourceColor { Red = 1, Green = 2, Blue = 3 }
public enum TargetColorName { Red = 10, Green = 20 }
public enum TargetColorVal { Red = 1, Green = 2 }

public class FlagsSource { public SourcePerms Perms { get; set; } }
public class FlagsTarget { public TargetPerms Perms { get; set; } }
public class FlagsTargetVal { public TargetSameValPerms Perms { get; set; } }

public class NonFlagsSource { public SourceColor Color { get; set; } }
public class NonFlagsTargetName { public TargetColorName Color { get; set; } }
public class NonFlagsTargetVal { public TargetColorVal Color { get; set; } }

[Mapper(StrictMapping = false)]
public partial class EnumAuditMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName)]
    public partial FlagsTarget MapFlagsByName(FlagsSource source);

    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial FlagsTargetVal MapFlagsByValue(FlagsSource source);

    [EnumMappingStrategy(EnumMappingStrategy.ByName)]
    public partial NonFlagsTargetName MapNonFlagsByName(NonFlagsSource source);

    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial NonFlagsTargetVal MapNonFlagsByValue(NonFlagsSource source);
}
";
        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.EnumAuditMapper")!;
            var flagsSrcType = assembly.GetType("TestNamespace.FlagsSource")!;
            var srcPermsType = assembly.GetType("TestNamespace.SourcePerms")!;
            var dstPermsType = assembly.GetType("TestNamespace.TargetPerms")!;
            var dstValPermsType = assembly.GetType("TestNamespace.TargetSameValPerms")!;
            var nonFlagsSrcType = assembly.GetType("TestNamespace.NonFlagsSource")!;
            var srcColorType = assembly.GetType("TestNamespace.SourceColor")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // Composite flags preserved by ByName
            dynamic fs = Activator.CreateInstance(flagsSrcType)!;
            fs.Perms = (dynamic)Enum.ToObject(srcPermsType, 1 | 4); // Read | Execute
            dynamic byNameResult = mapper.MapFlagsByName(fs);
            int expectedName = (int)Enum.Parse(dstPermsType, "Read") | (int)Enum.Parse(dstPermsType, "Execute");
            ((int)byNameResult.Perms).Should().Be(expectedName);

            // Composite flags preserved by ByValue
            dynamic byValResult = mapper.MapFlagsByValue(fs);
            int expectedVal = (int)Enum.Parse(dstValPermsType, "Read") | (int)Enum.Parse(dstValPermsType, "Execute");
            ((int)byValResult.Perms).Should().Be(expectedVal);

            // Undefined non-Flags value rejected with ArgumentOutOfRangeException (ByName) & InvalidOperationException (ByValue)
            dynamic nfs = Activator.CreateInstance(nonFlagsSrcType)!;
            nfs.Color = (dynamic)Enum.ToObject(srcColorType, 3); // Blue (unmapped)
            Action callByName = () => { _ = mapper.MapNonFlagsByName(nfs); };
            callByName.Should().Throw<ArgumentOutOfRangeException>();

            Action callByValue = () => { _ = mapper.MapNonFlagsByValue(nfs); };
            callByValue.Should().Throw<InvalidOperationException>();
        });
    }

    [Fact]
    public void ELM_AUDIT_EMIT_001_CustomNamedValueObjectProperty_EmitsExactPropertyNameAndCompiles()
    {
        string source = @"
namespace TestNamespace;

[ValueObject]
public readonly record struct Money(decimal Amount);

public class AccountSource { public Money CreditLimit { get; set; } }
public class AccountDest { public decimal CreditLimit { get; set; } }

[Mapper]
public partial class AccountMapper
{
    public partial AccountDest Map(AccountSource source);
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.AccountSource")!;
            var moneyType = assembly.GetType("TestNamespace.Money")!;
            var mapperType = assembly.GetType("TestNamespace.AccountMapper")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic src = Activator.CreateInstance(srcType)!;
            src.CreditLimit = (dynamic)Activator.CreateInstance(moneyType, 1234.56m)!;

            dynamic dst = mapper.Map(src);
            ((decimal)dst.CreditLimit).Should().Be(1234.56m);
        }, treatWarningsAsErrors: true);

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generatedSource.Should().Contain("source.CreditLimit.Amount");
    }

    [Fact]
    public void ELM_AUDIT_GEN_001_ThreeLevelPolymorphicHierarchy_SortsMostDerivedFirstWithZeroCS8120()
    {
        string source = @"
namespace TestNamespace;

public class Animal { public string Name { get; set; } = string.Empty; }
public class Dog : Animal { public string Breed { get; set; } = string.Empty; }
public class ServiceDog : Dog { public string CertificationId { get; set; } = string.Empty; }

public class AnimalDto { public string Name { get; set; } = string.Empty; }
public class DogDto : AnimalDto { public string Breed { get; set; } = string.Empty; }
public class ServiceDogDto : DogDto { public string CertificationId { get; set; } = string.Empty; }

[Mapper]
public partial class ZooMapper
{
    // Intentionally declare Dog before ServiceDog in attribute order
    [MapDerivedType(typeof(Dog), typeof(DogDto))]
    [MapDerivedType(typeof(ServiceDog), typeof(ServiceDogDto))]
    public partial AnimalDto Map(Animal animal);

    public partial DogDto MapDog(Dog dog);
    public partial ServiceDogDto MapServiceDog(ServiceDog dog);
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.ZooMapper")!;
            var serviceDogType = assembly.GetType("TestNamespace.ServiceDog")!;
            var serviceDogDtoType = assembly.GetType("TestNamespace.ServiceDogDto")!;
            var dogType = assembly.GetType("TestNamespace.Dog")!;
            var dogDtoType = assembly.GetType("TestNamespace.DogDto")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;

            dynamic sd = Activator.CreateInstance(serviceDogType)!;
            sd.Name = "Rex";
            sd.Breed = "Labrador";
            sd.CertificationId = "CERT-99";
            object mappedSd = mapper.Map(sd);
            mappedSd.GetType().Should().Be(serviceDogDtoType);

            dynamic d = Activator.CreateInstance(dogType)!;
            d.Name = "Buddy";
            d.Breed = "Beagle";
            object mappedD = mapper.Map(d);
            mappedD.GetType().Should().Be(dogDtoType);
        }, treatWarningsAsErrors: true);

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        int mapMethodStart = generatedSource.IndexOf("Map(global::TestNamespace.Animal", StringComparison.Ordinal);
        mapMethodStart.Should().BeGreaterThanOrEqualTo(0);
        int serviceDogIndex = generatedSource.IndexOf("global::TestNamespace.ServiceDog", mapMethodStart, StringComparison.Ordinal);
        int dogIndex = generatedSource.IndexOf("global::TestNamespace.Dog ", mapMethodStart, StringComparison.Ordinal);
        serviceDogIndex.Should().BeGreaterThan(mapMethodStart);
        dogIndex.Should().BeGreaterThan(serviceDogIndex);
    }
}
