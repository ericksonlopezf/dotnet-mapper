// Copyright © Erickson Lopez. MIT License.
using System;
using System.CodeDom.Compiler;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Wave4ChallengerAndGeneratedCodeTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    [Fact]
    public void CodeEmitter_WhenGeneratingMethodsAndImplClasses_ShouldEmitGeneratedCodeAndExcludeFromCodeCoverage()
    {
        string source = @"
namespace TestNamespace;

public class Src { public int Id { get; set; } public string Name { get; set; } = string.Empty; }
public class Dst { public int Id { get; set; } public string Name { get; set; } = string.Empty; }

[Mapper]
public partial class InstanceMapper
{
    public partial Dst Map(Src s);
}

[Mapper]
public static partial class StaticMapper
{
    public static partial Dst Map(Src s);
}

[Mapper]
public partial record RecordMapper
{
    public partial Dst Map(Src s);
}

[Mapper]
public partial interface IContractMapper
{
    Dst Map(Src s);
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var instanceMapper = assembly.GetType("TestNamespace.InstanceMapper")!;
            var staticMapper = assembly.GetType("TestNamespace.StaticMapper")!;
            var recordMapper = assembly.GetType("TestNamespace.RecordMapper")!;
            var implMapper = assembly.GetType("TestNamespace.ContractMapperImpl")!;

            // Partial headers must NOT carry [GeneratedCode] / [ExcludeFromCodeCoverage] (avoids CS0579 across split partial files)
            instanceMapper.GetCustomAttribute<GeneratedCodeAttribute>().Should().BeNull();
            instanceMapper.GetCustomAttribute<ExcludeFromCodeCoverageAttribute>().Should().BeNull();
            staticMapper.GetCustomAttribute<GeneratedCodeAttribute>().Should().BeNull();
            staticMapper.GetCustomAttribute<ExcludeFromCodeCoverageAttribute>().Should().BeNull();
            recordMapper.GetCustomAttribute<GeneratedCodeAttribute>().Should().BeNull();
            recordMapper.GetCustomAttribute<ExcludeFromCodeCoverageAttribute>().Should().BeNull();

            // Generated *Impl class MUST carry both attributes
            var implGen = implMapper.GetCustomAttribute<GeneratedCodeAttribute>();
            implGen.Should().NotBeNull();
            implGen!.Tool.Should().Be("EricksonLopez.Mapper.Generator");
            implGen.Version.Should().Be("3.0.0");
            implMapper.GetCustomAttribute<ExcludeFromCodeCoverageAttribute>().Should().NotBeNull();

            // Every generated mapping method MUST carry both attributes
            foreach (var type in new[] { instanceMapper, staticMapper, recordMapper, implMapper })
            {
                var mapMethod = type.GetMethod("Map")!;
                var methodGen = mapMethod.GetCustomAttribute<GeneratedCodeAttribute>();
                methodGen.Should().NotBeNull();
                methodGen!.Tool.Should().Be("EricksonLopez.Mapper.Generator");
                methodGen.Version.Should().Be("3.0.0");
                mapMethod.GetCustomAttribute<ExcludeFromCodeCoverageAttribute>().Should().NotBeNull();
            }
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generatedSource.Should().Contain("[global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mapper.Generator\", \"3.0.0\")]");
        generatedSource.Should().Contain("[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]");

        // Verify split partial files compile with zero CS0579
        var tree1 = CSharpSyntaxTree.ParseText("using EricksonLopez.Mapper; namespace SplitGen { public class S { public int X { get; set; } } public class D { public int X { get; set; } } [Mapper] public partial class SplitMapper { public partial D Map1(S s); } }", path: "Part1.cs");
        var tree2 = CSharpSyntaxTree.ParseText("namespace SplitGen { public partial class SplitMapper { public partial D Map2(S s); } }", path: "Part2.cs");
        var comp = CSharpCompilation.Create("SplitGeneratedCodeAsm", new[] { tree1, tree2 }, BaseReferences, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver.RunGeneratorsAndUpdateCompilation(comp, out var outComp, out var splitDiags);
        splitDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void IncrementalPipeline_WhenAssemblyMapperDefaultsChanges_ShouldInvalidateDiagnosticsCache()
    {
        string mapperCode = @"
using EricksonLopez.Mapper;
namespace CacheTest;

public class UserSrc { public int Id { get; set; } }
public class UserDst { public int Id { get; set; } public string Unmapped { get; set; } = """"; }

[Mapper]
public partial class UserMapper
{
    public partial UserDst Map(UserSrc source);
}
";
        string strictDefaults = "using EricksonLopez.Mapper;\n[assembly: MapperDefaults(StrictMapping = true)]";
        string looseDefaults = "using EricksonLopez.Mapper;\n[assembly: MapperDefaults(StrictMapping = false)]";

        var mapperTree = CSharpSyntaxTree.ParseText(mapperCode, path: "Mapper.cs");
        var strictTree = CSharpSyntaxTree.ParseText(strictDefaults, path: "Defaults.cs");
        var comp1 = CSharpCompilation.Create(
            "DefaultsCacheComp",
            new[] { mapperTree, strictTree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            generators: new[] { new MapperGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        driver = driver.RunGeneratorsAndUpdateCompilation(comp1, out _, out var diags1);
        diags1.Should().Contain(d => d.Id == "ELM001");

        var looseTree = CSharpSyntaxTree.ParseText(looseDefaults, path: "Defaults.cs");
        var comp2 = comp1.ReplaceSyntaxTree(strictTree, looseTree);
        driver = driver.RunGeneratorsAndUpdateCompilation(comp2, out var outComp2, out var diags2);

        diags2.Should().NotContain(d => d.Id == "ELM001" || d.Id == "ELM004");
        outComp2.SyntaxTrees.Count().Should().BeGreaterThan(2);

        // Omitted assembly defaults must default to StrictMapping = true
        var compOmitted = CSharpCompilation.Create(
            "OmittedDefaultsComp",
            new[] { mapperTree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        CSharpGeneratorDriver.Create(new MapperGenerator()).RunGeneratorsAndUpdateCompilation(compOmitted, out _, out var diagsOmitted);
        diagsOmitted.Should().Contain(d => d.Id == "ELM001");
    }

    [Fact]
    public void CodeEmitter_WhenMapperHasVaryingAccessibility_ShouldPreserveModifiersWithoutCS0262()
    {
        string source = @"
namespace AccessTest;
public class Src { public int Val { get; set; } }
public class Dst { public int Val { get; set; } }

[Mapper]
internal partial class InternalMapper
{
    internal partial Dst Map(Src s);
}

[Mapper]
public partial class PublicMapper
{
    public partial Dst Map(Src s);
}

[Mapper]
partial class ImplicitInternalMapper
{
    internal partial Dst Map(Src s);
}
";
        var (diags, generated) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("AccessTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Val")!.SetValue(src, 42);

            foreach (var name in new[] { "AccessTest.InternalMapper", "AccessTest.PublicMapper", "AccessTest.ImplicitInternalMapper" })
            {
                var mapperType = assembly.GetType(name)!;
                var mapper = Activator.CreateInstance(mapperType)!;
                var dst = mapperType.GetMethod("Map", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(mapper, new[] { src })!;
                dst.GetType().GetProperty("Val")!.GetValue(dst).Should().Be(42);
            }
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().Contain("internal partial class InternalMapper");
        generated.Should().Contain("public partial class PublicMapper");
        generated.Should().Contain("internal partial class ImplicitInternalMapper");

        string fileSource = @"
namespace FileAccessTest;
public class Src { public int Val { get; set; } }
public class Dst { public int Val { get; set; } }

[Mapper]
file partial class FileScopedMapper
{
    public partial Dst Map(Src s);
}
";
        var (fileDiags, fileGenerated, _) = GeneratorTestHelper.RunGenerator(fileSource, verifyEmittedCodeCompiles: false);
        fileDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        fileGenerated.Should().Contain("file partial class FileScopedMapper");
        fileGenerated.Should().NotContain("public partial class FileScopedMapper");
    }

    [Fact]
    public void CodeEmitter_WhenInterfaceMapperUsesVariousNamingPatterns_ShouldEmitCorrectImplNameAndExecute()
    {
        string source = @"
namespace IfaceNamingTest;

public class OrderSrc { public int Id { get; set; } public string Sku { get; set; } = string.Empty; }
public class OrderDst { public int Id { get; set; } public string Sku { get; set; } = string.Empty; }

[Mapper]
public partial interface IOrderMapper
{
    OrderDst Map(OrderSrc s);
}

[Mapper]
public partial interface CustomerMapperContract
{
    OrderDst Map(OrderSrc s);
}

[Mapper]
public partial interface ItemMapper
{
    OrderDst Map(OrderSrc s);
}
";
        var (diags, generated) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var ifaceType = assembly.GetType("IfaceNamingTest.IOrderMapper")!;
            var orderImpl = assembly.GetType("IfaceNamingTest.OrderMapperImpl")!;
            var customerImpl = assembly.GetType("IfaceNamingTest.CustomerMapperContractImpl")!;
            var itemImpl = assembly.GetType("IfaceNamingTest.ItemMapperImpl")!;

            ifaceType.IsAssignableFrom(orderImpl).Should().BeTrue();
            customerImpl.Should().NotBeNull();
            itemImpl.Should().NotBeNull();
            assembly.GetType("IfaceNamingTest.temMapperImpl").Should().BeNull();

            var instance = Activator.CreateInstance(orderImpl)!;
            var srcType = assembly.GetType("IfaceNamingTest.OrderSrc")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 1001);
            srcType.GetProperty("Sku")!.SetValue(src, "ADVERSARIAL-SKU");

            var dst = ifaceType.GetMethod("Map")!.Invoke(instance, new[] { src })!;
            dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(1001);
            dst.GetType().GetProperty("Sku")!.GetValue(dst).Should().Be("ADVERSARIAL-SKU");
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().Contain("public class OrderMapperImpl : IOrderMapper");
        generated.Should().Contain("public class CustomerMapperContractImpl : CustomerMapperContract");
        generated.Should().Contain("public class ItemMapperImpl : ItemMapper");
        generated.Should().NotContain("partial class IOrderMapper");
        generated.Should().NotContain("class temMapperImpl");
    }

    [Fact]
    public void DependencyInjectionEmitter_WhenMultipleNamespacesPresent_ShouldEmitDeterministicOrdinalOrder()
    {
        string source = @"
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

namespace Zebra.Namespace
{
    public class S1 { public int X { get; set; } }
    public class D1 { public int X { get; set; } }
    [Mapper] public partial class ZebraMapper { public partial D1 Map(S1 s); }
}

namespace Alpha.Namespace
{
    public class S2 { public int X { get; set; } }
    public class D2 { public int X { get; set; } }
    [Mapper] public partial class AlphaMapper { public partial D2 Map(S2 s); }
}

namespace Beta.Namespace
{
    public class S3 { public int X { get; set; } }
    public class D3 { public int X { get; set; } }
    [Mapper] public partial class BetaMapper { public partial D3 Map(S3 s); }
}

namespace alpha.Namespace
{
    public class S4 { public int X { get; set; } }
    public class D4 { public int X { get; set; } }
    [Mapper] public partial class LowerAlphaMapper { public partial D4 Map(S4 s); }
}
";
        var (diags, generated, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: true);
        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        int idxAlpha = generated.IndexOf("services.TryAddSingleton<global::Alpha.Namespace.AlphaMapper>();", StringComparison.Ordinal);
        int idxBeta = generated.IndexOf("services.TryAddSingleton<global::Beta.Namespace.BetaMapper>();", StringComparison.Ordinal);
        int idxZebra = generated.IndexOf("services.TryAddSingleton<global::Zebra.Namespace.ZebraMapper>();", StringComparison.Ordinal);
        int idxLower = generated.IndexOf("services.TryAddSingleton<global::alpha.Namespace.LowerAlphaMapper>();", StringComparison.Ordinal);

        idxAlpha.Should().BeGreaterThanOrEqualTo(0);
        idxBeta.Should().BeGreaterThan(idxAlpha);
        idxZebra.Should().BeGreaterThan(idxBeta);
        idxLower.Should().BeGreaterThan(idxZebra);
    }

    [Fact]
    public void CodeEmitter_WhenRuntimeSourceCollectionsAreNull_ShouldInstantiateEmptyNonNullCollections()
    {
        string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace ChaosCollectionTest;

public class ColSrc
{
    public string[] Items { get; set; } = Array.Empty<string>();
    public int[] Tags { get; set; } = Array.Empty<int>();
    public string[] FrozenData { get; set; } = Array.Empty<string>();
    public int[] ImmListData { get; set; } = Array.Empty<int>();
    public double[] ImmArrayData { get; set; } = Array.Empty<double>();
    public int[] RawArrayData { get; set; } = Array.Empty<int>();
    public string[]? NullableTargetData { get; set; }
}

public class ColDst
{
    public List<string> Items { get; set; } = new List<string>();
    public HashSet<int> Tags { get; set; } = new HashSet<int>();
    public FrozenSet<string> FrozenData { get; set; } = FrozenSet<string>.Empty;
    public ImmutableList<int> ImmListData { get; set; } = ImmutableList<int>.Empty;
    public ImmutableArray<double> ImmArrayData { get; set; } = ImmutableArray<double>.Empty;
    public long[] RawArrayData { get; set; } = Array.Empty<long>();
    public List<string>? NullableTargetData { get; set; }
}

[Mapper]
public partial class ComprehensiveCollectionMapper
{
    public partial ColDst Map(ColSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("ChaosCollectionTest.ComprehensiveCollectionMapper")!)!;
            var mapMethod = mapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("ChaosCollectionTest.ColSrc")!;

            var srcNull = Activator.CreateInstance(srcType)!;
            foreach (var prop in srcType.GetProperties())
            {
                prop.SetValue(srcNull, null);
            }

            var dstNull = mapMethod.Invoke(mapper, new[] { srcNull })!;
            ((List<string>?)dstNull.GetType().GetProperty("Items")!.GetValue(dstNull)).Should().NotBeNull().And.BeEmpty();
            ((HashSet<int>?)dstNull.GetType().GetProperty("Tags")!.GetValue(dstNull)).Should().NotBeNull().And.BeEmpty();
            ((FrozenSet<string>?)dstNull.GetType().GetProperty("FrozenData")!.GetValue(dstNull)).Should().NotBeNull().And.BeEmpty();
            ((ImmutableList<int>?)dstNull.GetType().GetProperty("ImmListData")!.GetValue(dstNull)).Should().NotBeNull().And.BeEmpty();
            var immArr = (ImmutableArray<double>)dstNull.GetType().GetProperty("ImmArrayData")!.GetValue(dstNull)!;
            immArr.IsDefault.Should().BeFalse();
            immArr.Length.Should().Be(0);
            ((long[]?)dstNull.GetType().GetProperty("RawArrayData")!.GetValue(dstNull)).Should().NotBeNull().And.BeEmpty();
            dstNull.GetType().GetProperty("NullableTargetData")!.GetValue(dstNull).Should().BeNull();

            var srcPop = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Items")!.SetValue(srcPop, new[] { "A", "B" });
            srcType.GetProperty("Tags")!.SetValue(srcPop, new[] { 1, 2, 3 });
            srcType.GetProperty("FrozenData")!.SetValue(srcPop, new[] { "F1" });
            srcType.GetProperty("ImmListData")!.SetValue(srcPop, new[] { 10, 20 });
            srcType.GetProperty("ImmArrayData")!.SetValue(srcPop, new[] { 1.1, 2.2 });
            srcType.GetProperty("RawArrayData")!.SetValue(srcPop, new[] { 10, 20, 30 });
            srcType.GetProperty("NullableTargetData")!.SetValue(srcPop, new[] { "N1" });

            var dstPop = mapMethod.Invoke(mapper, new[] { srcPop })!;
            ((List<string>)dstPop.GetType().GetProperty("Items")!.GetValue(dstPop)!).Should().Equal("A", "B");
            ((HashSet<int>)dstPop.GetType().GetProperty("Tags")!.GetValue(dstPop)!).Should().BeEquivalentTo(new[] { 1, 2, 3 });
            ((long[])dstPop.GetType().GetProperty("RawArrayData")!.GetValue(dstPop)!).Should().Equal(10L, 20L, 30L);
            ((List<string>)dstPop.GetType().GetProperty("NullableTargetData")!.GetValue(dstPop)!).Should().Equal("N1");
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void NumericNarrowing_WhenValueOverflowsTargetRange_ShouldThrowOverflowException()
    {
        string source = @"
namespace ArithOverflowTest;

public class ArithSrc
{
    public long LongToInt { get; set; }
    public int IntToShort { get; set; }
    public short ShortToByte { get; set; }
    public decimal DecimalToInt { get; set; }
}

public class ArithDst
{
    public int LongToInt { get; set; }
    public short IntToShort { get; set; }
    public byte ShortToByte { get; set; }
    public int DecimalToInt { get; set; }
}

[Mapper]
public partial class MultiNarrowingMapper
{
    public partial ArithDst Map(ArithSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("ArithOverflowTest.MultiNarrowingMapper")!)!;
            var mapMethod = mapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("ArithOverflowTest.ArithSrc")!;

            void AssertThrowsOverflow(Action<object> setup)
            {
                var s = Activator.CreateInstance(srcType)!;
                setup(s);
                Action act = () =>
                {
                    try { mapMethod.Invoke(mapper, new[] { s }); }
                    catch (TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
                };
                act.Should().Throw<OverflowException>();
            }

            AssertThrowsOverflow(s => srcType.GetProperty("LongToInt")!.SetValue(s, long.MaxValue));
            AssertThrowsOverflow(s => srcType.GetProperty("LongToInt")!.SetValue(s, long.MinValue));
            AssertThrowsOverflow(s => srcType.GetProperty("LongToInt")!.SetValue(s, (long)int.MaxValue + 1L));
            AssertThrowsOverflow(s => srcType.GetProperty("IntToShort")!.SetValue(s, int.MaxValue));
            AssertThrowsOverflow(s => srcType.GetProperty("IntToShort")!.SetValue(s, (int)short.MaxValue + 1));
            AssertThrowsOverflow(s => srcType.GetProperty("ShortToByte")!.SetValue(s, short.MaxValue));
            AssertThrowsOverflow(s => srcType.GetProperty("ShortToByte")!.SetValue(s, (short)256));
            AssertThrowsOverflow(s => srcType.GetProperty("DecimalToInt")!.SetValue(s, decimal.MaxValue));
            AssertThrowsOverflow(s => srcType.GetProperty("DecimalToInt")!.SetValue(s, (decimal)int.MaxValue + 1m));

            var validSrc = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("LongToInt")!.SetValue(validSrc, 42L);
            srcType.GetProperty("IntToShort")!.SetValue(validSrc, 500);
            srcType.GetProperty("ShortToByte")!.SetValue(validSrc, (short)200);
            srcType.GetProperty("DecimalToInt")!.SetValue(validSrc, 12345m);

            var validDst = mapMethod.Invoke(mapper, new[] { validSrc })!;
            validDst.GetType().GetProperty("LongToInt")!.GetValue(validDst).Should().Be(42);
            validDst.GetType().GetProperty("IntToShort")!.GetValue(validDst).Should().Be((short)500);
            validDst.GetType().GetProperty("ShortToByte")!.GetValue(validDst).Should().Be((byte)200);
            validDst.GetType().GetProperty("DecimalToInt")!.GetValue(validDst).Should().Be(12345);
        });

        diags.Where(d => d.Id == "ELM015").Should().HaveCount(4);
    }

    [Fact]
    public void NumericPrecision_WhenDecimalMappedToFloatOrDouble_ShouldEmitELM025SeparatelyFromELM015()
    {
        string source = @"
namespace DecimalPrecisionTest;

public class FinancialSrc
{
    public decimal Price { get; set; }
    public decimal TaxRate { get; set; }
    public long ItemCount { get; set; }
}

public class FinancialDst
{
    public double Price { get; set; }
    public float TaxRate { get; set; }
    public int ItemCount { get; set; }
}

[Mapper]
public partial class FinancialMapper
{
    public partial FinancialDst Map(FinancialSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("DecimalPrecisionTest.FinancialMapper")!)!;
            var srcType = assembly.GetType("DecimalPrecisionTest.FinancialSrc")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Price")!.SetValue(src, 12.5m);
            srcType.GetProperty("TaxRate")!.SetValue(src, 0.25m);
            srcType.GetProperty("ItemCount")!.SetValue(src, 7L);

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Price")!.GetValue(dst).Should().Be(12.5d);
            dst.GetType().GetProperty("TaxRate")!.GetValue(dst).Should().Be(0.25f);
            dst.GetType().GetProperty("ItemCount")!.GetValue(dst).Should().Be(7);
        });

        diags.Where(d => d.Id == "ELM025" && d.Severity == DiagnosticSeverity.Warning).Should().HaveCount(2);
        diags.Should().ContainSingle(d => d.Id == "ELM015" && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void TemporalConversion_WhenDateTimeKindsAndDateOnlyMapped_ShouldNormalizeUtcAndLocalOffsets()
    {
        string source = @"
using System;
namespace TimeNormalizationTest;

public class TimeSrc
{
    public DateTime UnspecifiedDt { get; set; }
    public DateTime UtcDt { get; set; }
    public DateTime LocalDt { get; set; }
    public DateOnly DateVal { get; set; }
    public DateTimeOffset DtoVal { get; set; }
}

public class TimeDst
{
    public DateTimeOffset UnspecifiedDt { get; set; }
    public DateTimeOffset UtcDt { get; set; }
    public DateTimeOffset LocalDt { get; set; }
    public DateTimeOffset DateVal { get; set; }
    public DateOnly DtoVal { get; set; }
}

[Mapper]
public partial class TimeMapper
{
    public partial TimeDst Map(TimeSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("TimeNormalizationTest.TimeMapper")!)!;
            var srcType = assembly.GetType("TimeNormalizationTest.TimeSrc")!;
            var src = Activator.CreateInstance(srcType)!;

            var unspec = new DateTime(2026, 11, 1, 15, 30, 45, DateTimeKind.Unspecified);
            var utc = new DateTime(2026, 11, 1, 15, 30, 45, DateTimeKind.Utc);
            var local = new DateTime(2026, 11, 1, 15, 30, 45, DateTimeKind.Local);
            var dateOnly = new DateOnly(2026, 11, 1);
            var dto = new DateTimeOffset(2026, 11, 1, 15, 30, 45, TimeSpan.FromHours(-4));

            srcType.GetProperty("UnspecifiedDt")!.SetValue(src, unspec);
            srcType.GetProperty("UtcDt")!.SetValue(src, utc);
            srcType.GetProperty("LocalDt")!.SetValue(src, local);
            srcType.GetProperty("DateVal")!.SetValue(src, dateOnly);
            srcType.GetProperty("DtoVal")!.SetValue(src, dto);

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;

            var resUnspec = (DateTimeOffset)dst.GetType().GetProperty("UnspecifiedDt")!.GetValue(dst)!;
            resUnspec.Offset.Should().Be(TimeSpan.Zero);
            resUnspec.DateTime.Should().Be(unspec);

            var resUtc = (DateTimeOffset)dst.GetType().GetProperty("UtcDt")!.GetValue(dst)!;
            resUtc.Offset.Should().Be(TimeSpan.Zero);
            resUtc.Hour.Should().Be(15);

            var resLocal = (DateTimeOffset)dst.GetType().GetProperty("LocalDt")!.GetValue(dst)!;
            resLocal.Offset.Should().Be(TimeSpan.Zero);
            resLocal.UtcDateTime.Should().Be(local.ToUniversalTime());

            var resDateVal = (DateTimeOffset)dst.GetType().GetProperty("DateVal")!.GetValue(dst)!;
            resDateVal.Offset.Should().Be(TimeSpan.Zero);
            resDateVal.Year.Should().Be(2026);
            resDateVal.Month.Should().Be(11);
            resDateVal.Day.Should().Be(1);
            resDateVal.TimeOfDay.Should().Be(TimeSpan.Zero);

            var resDtoVal = (DateOnly)dst.GetType().GetProperty("DtoVal")!.GetValue(dst)!;
            resDtoVal.Should().Be(new DateOnly(2026, 11, 1));
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void EnumMapping_WhenByValueReceivesUndefinedInteger_ShouldThrowInvalidOperationException()
    {
        string source = @"
namespace EnumValidationTest;

public enum SrcState { Inactive = 10, Active = 20, Suspended = 30 }
public enum DstState { Inactive = 10, Active = 20, Suspended = 30 }

public class StateSrc { public SrcState State { get; set; } }
public class StateDst { public DstState State { get; set; } }

[Mapper(StrictMapping = false)]
public partial class StateByValueMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial StateDst Map(StateSrc s);
}

[Mapper(StrictMapping = false)]
public partial class StateByNameMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName)]
    public partial StateDst Map(StateSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var byValueMapper = Activator.CreateInstance(assembly.GetType("EnumValidationTest.StateByValueMapper")!)!;
            var mapByValue = byValueMapper.GetType().GetMethod("Map")!;
            var byNameMapper = Activator.CreateInstance(assembly.GetType("EnumValidationTest.StateByNameMapper")!)!;
            var mapByName = byNameMapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("EnumValidationTest.StateSrc")!;
            var srcEnumType = assembly.GetType("EnumValidationTest.SrcState")!;

            foreach (int badValue in new[] { 9999, -100 })
            {
                var badSrc = Activator.CreateInstance(srcType)!;
                srcType.GetProperty("State")!.SetValue(badSrc, Enum.ToObject(srcEnumType, badValue));
                Action act = () =>
                {
                    try { mapByValue.Invoke(byValueMapper, new[] { badSrc }); }
                    catch (TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
                };
                act.Should().Throw<InvalidOperationException>().WithMessage($"*{badValue}*");
            }

            var goodSrc = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("State")!.SetValue(goodSrc, Enum.ToObject(srcEnumType, 20));
            var goodDst = mapByValue.Invoke(byValueMapper, new[] { goodSrc })!;
            ((int)goodDst.GetType().GetProperty("State")!.GetValue(goodDst)!).Should().Be(20);

            var nameSrc = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("State")!.SetValue(nameSrc, Enum.ToObject(srcEnumType, 30));
            var nameDst = mapByName.Invoke(byNameMapper, new[] { nameSrc })!;
            ((int)nameDst.GetType().GetProperty("State")!.GetValue(nameDst)!).Should().Be(30);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void MemberResolution_WhenDestinationPropertyHasPrivateSetter_ShouldNeverAssignAndPreserveInitialValue()
    {
        string source = @"
namespace EncapsulationTest;

public class SecureModel
{
    public string SecretData { get; private set; } = ""INITIAL_PROTECTED"";
    public string PublicData { get; set; } = string.Empty;
}

public class SecureDto
{
    public string SecretData { get; set; } = string.Empty;
    public string PublicData { get; set; } = string.Empty;
}

[Mapper(StrictMapping = false)]
public partial class SecureMapper
{
    public partial SecureModel Map(SecureDto source);
}
";
        var (diags, generated) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("EncapsulationTest.SecureMapper")!)!;
            var srcType = assembly.GetType("EncapsulationTest.SecureDto")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("SecretData")!.SetValue(src, "EXFILTRATED");
            srcType.GetProperty("PublicData")!.SetValue(src, "Visible");

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("SecretData")!.GetValue(dst).Should().Be("INITIAL_PROTECTED");
            dst.GetType().GetProperty("PublicData")!.GetValue(dst).Should().Be("Visible");
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().NotContain("SecretData =");
    }

    [Fact]
    public void CustomConversionOperators_WhenImplicitExplicitAndNullablePresent_ShouldEmitAndExecute()
    {
        string source = @"
namespace OperatorMatrixTest;

public class SourceVo
{
    public int Value { get; set; }
    public static implicit operator int(SourceVo s) => s.Value;
}

public class DestVo
{
    public int Value { get; }
    public DestVo(int v) => Value = v;
    public static explicit operator DestVo(int v) => new DestVo(v);
}

public class Source
{
    public SourceVo ImplicitItem { get; set; } = new();
    public int ExplicitItem { get; set; }
    public int? NullableExplicitItem { get; set; }
    public SourceVo? NullableImplicitItem { get; set; }
}

public class Dest
{
    public int ImplicitItem { get; set; }
    public DestVo ExplicitItem { get; set; } = null!;
    public DestVo? NullableExplicitItem { get; set; }
    public int? NullableImplicitItem { get; set; }
}

[Mapper]
public partial class OperatorMatrixMapper
{
    public partial Dest Map(Source s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("OperatorMatrixTest.OperatorMatrixMapper")!)!;
            var mapMethod = mapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("OperatorMatrixTest.Source")!;
            var srcVoType = assembly.GetType("OperatorMatrixTest.SourceVo")!;

            var srcVo1 = Activator.CreateInstance(srcVoType)!;
            srcVoType.GetProperty("Value")!.SetValue(srcVo1, 11);

            var srcNull = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("ImplicitItem")!.SetValue(srcNull, srcVo1);
            srcType.GetProperty("ExplicitItem")!.SetValue(srcNull, 22);
            srcType.GetProperty("NullableExplicitItem")!.SetValue(srcNull, null);
            srcType.GetProperty("NullableImplicitItem")!.SetValue(srcNull, null);

            var dstNull = mapMethod.Invoke(mapper, new[] { srcNull })!;
            dstNull.GetType().GetProperty("ImplicitItem")!.GetValue(dstNull).Should().Be(11);
            var expVal = dstNull.GetType().GetProperty("ExplicitItem")!.GetValue(dstNull)!;
            expVal.GetType().GetProperty("Value")!.GetValue(expVal).Should().Be(22);
            dstNull.GetType().GetProperty("NullableExplicitItem")!.GetValue(dstNull).Should().BeNull();
            dstNull.GetType().GetProperty("NullableImplicitItem")!.GetValue(dstNull).Should().BeNull();

            var srcVo2 = Activator.CreateInstance(srcVoType)!;
            srcVoType.GetProperty("Value")!.SetValue(srcVo2, 44);
            var srcPop = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("ImplicitItem")!.SetValue(srcPop, srcVo1);
            srcType.GetProperty("ExplicitItem")!.SetValue(srcPop, 22);
            srcType.GetProperty("NullableExplicitItem")!.SetValue(srcPop, 33);
            srcType.GetProperty("NullableImplicitItem")!.SetValue(srcPop, srcVo2);

            var dstPop = mapMethod.Invoke(mapper, new[] { srcPop })!;
            var nullExp = dstPop.GetType().GetProperty("NullableExplicitItem")!.GetValue(dstPop)!;
            nullExp.GetType().GetProperty("Value")!.GetValue(nullExp).Should().Be(33);
            dstPop.GetType().GetProperty("NullableImplicitItem")!.GetValue(dstPop).Should().Be(44);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void UnsignedNumericWidening_WhenAllSixPairsMapped_ShouldEmitZeroDiagnosticsAndExecute()
    {
        string source = @"
namespace UnsignedWideningTest;

public class Source
{
    public byte ByteToUshort { get; set; }
    public byte ByteToUint { get; set; }
    public byte ByteToUlong { get; set; }
    public ushort UshortToUint { get; set; }
    public ushort UshortToUlong { get; set; }
    public uint UintToUlong { get; set; }
}

public class Dest
{
    public ushort ByteToUshort { get; set; }
    public uint ByteToUint { get; set; }
    public ulong ByteToUlong { get; set; }
    public uint UshortToUint { get; set; }
    public ulong UshortToUlong { get; set; }
    public ulong UintToUlong { get; set; }
}

[Mapper]
public partial class UnsignedWideningMapper
{
    public partial Dest Map(Source s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("UnsignedWideningTest.UnsignedWideningMapper")!)!;
            var srcType = assembly.GetType("UnsignedWideningTest.Source")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("ByteToUshort")!.SetValue(src, byte.MaxValue);
            srcType.GetProperty("ByteToUint")!.SetValue(src, byte.MaxValue);
            srcType.GetProperty("ByteToUlong")!.SetValue(src, byte.MaxValue);
            srcType.GetProperty("UshortToUint")!.SetValue(src, ushort.MaxValue);
            srcType.GetProperty("UshortToUlong")!.SetValue(src, ushort.MaxValue);
            srcType.GetProperty("UintToUlong")!.SetValue(src, uint.MaxValue);

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("ByteToUshort")!.GetValue(dst).Should().Be((ushort)byte.MaxValue);
            dst.GetType().GetProperty("ByteToUint")!.GetValue(dst).Should().Be((uint)byte.MaxValue);
            dst.GetType().GetProperty("ByteToUlong")!.GetValue(dst).Should().Be((ulong)byte.MaxValue);
            dst.GetType().GetProperty("UshortToUint")!.GetValue(dst).Should().Be((uint)ushort.MaxValue);
            dst.GetType().GetProperty("UshortToUlong")!.GetValue(dst).Should().Be((ulong)ushort.MaxValue);
            dst.GetType().GetProperty("UintToUlong")!.GetValue(dst).Should().Be((ulong)uint.MaxValue);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error || d.Id == "ELM015").Should().BeEmpty();
    }
}
