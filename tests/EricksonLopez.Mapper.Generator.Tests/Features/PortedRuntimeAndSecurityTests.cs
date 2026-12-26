// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

using EricksonLopez.Mapper.Generator.Tests.Infrastructure;

public class PortedRuntimeAndSecurityTests
{
    [Fact]
    public void Fuzzing_StringEncodings_NullBytesSurrogatesRtlHomoglyphs_PreservedByteForByte()
    {
        string source = @"
namespace TestNamespace;

public class StrSource { public string Text { get; set; } = string.Empty; }
public class StrTarget { public string Text { get; set; } = string.Empty; }

[Mapper]
public partial class StringMapper
{
    public partial StrTarget Map(StrSource source);
}
";
        var vectors = new Dictionary<string, string>
        {
            ["NullByte"] = "before\0after",
            ["SurrogatePair"] = "Emoji: \U0001F680\U0001F525",
            ["RtlOverride"] = "hello\u202Eworld",
            ["Homoglyph"] = "\u0410\u0412\u0421",
            ["HugePayload"] = new string('Z', 50_000),
            ["QuotesAndEscapes"] = "\"\\\n\r\t"
        };

        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.StrSource")!;
            var mapperType = assembly.GetType("TestNamespace.StringMapper")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            foreach (var kvp in vectors)
            {
                dynamic src = Activator.CreateInstance(srcType)!;
                src.Text = kvp.Value;
                dynamic dst = mapper.Map(src);
                string mapped = dst.Text;
                mapped.Should().Be(kvp.Value, $"vector '{kvp.Key}' must preserve exact UTF-16 sequence");
            }
        });
    }

    [Fact]
    public void Fuzzing_Ieee754FloatingPointEdgeValues_PreserveExactBitPatterns()
    {
        string source = @"
namespace TestNamespace;

public class FloatSource { public double D { get; set; } public float F { get; set; } }
public class FloatTarget { public double D { get; set; } public float F { get; set; } }

[Mapper]
public partial class FloatMapper
{
    public partial FloatTarget Map(FloatSource source);
}
";
        double[] dVals = { double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.Epsilon, -0.0d, 0.0d };
        float[] fVals = { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.Epsilon, -0.0f, 0.0f };

        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.FloatSource")!;
            var mapperType = assembly.GetType("TestNamespace.FloatMapper")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            for (int i = 0; i < dVals.Length; i++)
            {
                dynamic src = Activator.CreateInstance(srcType)!;
                src.D = dVals[i];
                src.F = fVals[i];
                dynamic dst = mapper.Map(src);

                BitConverter.DoubleToInt64Bits((double)dst.D).Should().Be(BitConverter.DoubleToInt64Bits(dVals[i]));
                BitConverter.SingleToInt32Bits((float)dst.F).Should().Be(BitConverter.SingleToInt32Bits(fVals[i]));
            }
        });
    }

    [Fact]
    public void Fuzzing_Generative10000Vectors_AndPropertyInvariants_HoldAtRuntime()
    {
        string source = @"
using System;
using System.Collections.Generic;

namespace TestNamespace;

[ValueObject]
public readonly record struct ItemId(int Value);

public class FuzzSource
{
    public int Id { get; set; }
    public ItemId StrongId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Score { get; set; }
    public List<string?> Tags { get; set; } = new();
}

public class FuzzTarget
{
    public int Id { get; set; }
    public ItemId StrongId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Score { get; set; }
    public List<string?> Tags { get; set; } = new();
}

[Mapper]
public partial class FuzzMapper
{
    public partial FuzzTarget Map(FuzzSource source);
    public partial FuzzSource MapBack(FuzzTarget target);
}
";
        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.FuzzSource")!;
            var itemIdType = assembly.GetType("TestNamespace.ItemId")!;
            var mapperType = assembly.GetType("TestNamespace.FuzzMapper")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // Null source contract -> ArgumentNullException
            Action mapNull = () => { _ = mapper.Map(null!); };
            mapNull.Should().Throw<ArgumentNullException>();

            var rng = new Random(42);
            for (int i = 0; i < 10_000; i++)
            {
                dynamic src = Activator.CreateInstance(srcType)!;
                src.Id = rng.Next();
                src.StrongId = (dynamic)Activator.CreateInstance(itemIdType, i)!;
                src.Name = $"Item_{i}_{rng.Next(1000)}";
                src.Score = rng.NextDouble() * 1000.0;
                src.Tags = i % 3 == 0
                    ? new List<string?> { "a", null, "b", "a" }
                    : new List<string?>();

                // Idempotency: M(S) == M(S)
                dynamic dst1 = mapper.Map(src);
                dynamic dst2 = mapper.Map(src);

                ((int)dst1.Id).Should().Be((int)dst2.Id);
                ((string)dst1.Name).Should().Be((string)dst2.Name);
                ((double)dst1.Score).Should().Be((double)dst2.Score);
                ((List<string?>)dst1.Tags).Should().Equal((List<string?>)src.Tags);

                // Round-trip: M_inv(M(S)) == S
                dynamic back = mapper.MapBack(dst1);
                ((int)back.Id).Should().Be((int)src.Id);
                ((string)back.Name).Should().Be((string)src.Name);
            }
        });
    }

    [Fact]
    public void Concurrency_LockFreeEmittedCode_AndPerCallConverterIsolationAndChaosResilience()
    {
        string source = @"
using System;
using System.Collections.Generic;
using System.Threading;

namespace TestNamespace;

public class ConvInput { public int Value { get; set; } }
public class ConvOutput { public int Value { get; set; } }

public class StatelessCounterConverter : IConverter<ConvInput, ConvOutput>
{
    public ConvOutput Convert(ConvInput source)
    {
        if (source.Value < 0) throw new InvalidOperationException(""Boom"");
        return new ConvOutput { Value = source.Value + 1 };
    }
}

public class ListSrc { public List<int> Items { get; set; } = new(); }
public class ListDst { public List<int> Items { get; set; } = new(); }

[Mapper]
public partial class StressMapper
{
    [UseConverter(typeof(StatelessCounterConverter))]
    public partial ConvOutput MapWithConverter(ConvInput source);

    public partial ListDst MapList(ListSrc source);
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.StressMapper")!;
            var convInType = assembly.GetType("TestNamespace.ConvInput")!;
            var listSrcType = assembly.GetType("TestNamespace.ListSrc")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // Chaos 5.4: Null source collection initializes non-nullable target list to empty (not null)
            dynamic nullListSrc = Activator.CreateInstance(listSrcType)!;
            nullListSrc.Items = null;
            dynamic listDst = mapper.MapList(nullListSrc);
            ((List<int>)listDst.Items).Should().NotBeNull().And.BeEmpty();

            // Chaos 5.2: Custom converter exception propagates cleanly without swallowing
            dynamic badInput = Activator.CreateInstance(convInType)!;
            badInput.Value = -1;
            Action badCall = () => { _ = mapper.MapWithConverter(badInput); };
            badCall.Should().Throw<InvalidOperationException>().WithMessage("Boom");

            // Concurrency 4.2: Lock-free cached static converter executes safely across parallel threads
            var tasks = Enumerable.Range(0, 16).Select(_ => Task.Run(() =>
            {
                for (int i = 0; i < 250; i++)
                {
                    dynamic input = Activator.CreateInstance(convInType)!;
                    input.Value = 100;
                    dynamic output = mapper.MapWithConverter(input);
                    ((int)output.Value).Should().Be(101);
                }
            })).ToArray();
            Task.WaitAll(tasks);

            // Chaos 5.3: Forced GC Gen2 pressure does not corrupt results
            GC.Collect(2, GCCollectionMode.Forced, true, true);
            dynamic afterGcInput = Activator.CreateInstance(convInType)!;
            afterGcInput.Value = 41;
            ((int)mapper.MapWithConverter(afterGcInput).Value).Should().Be(42);
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generatedSource.Should().NotContain("lock (");
        generatedSource.Should().NotContain("Monitor.");
        generatedSource.Should().NotContain("Mutex");
        generatedSource.Should().NotContain("Semaphore");
    }

    [Fact]
    public void DataCorruption_CheckedNarrowingThrowsOverflow_AndUnspecifiedDateTimeNormalizesUtc()
    {
        string source = @"
using System;

namespace TestNamespace;

public class NarrowSource { public long BigNumber { get; set; } public DateTime Timestamp { get; set; } }
public class NarrowTarget { public int BigNumber { get; set; } public DateTimeOffset Timestamp { get; set; } }

[Mapper]
public partial class SafetyMapper
{
    public partial NarrowTarget Map(NarrowSource source);
}
";
        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.SafetyMapper")!;
            var srcType = assembly.GetType("TestNamespace.NarrowSource")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // Checked overflow throws OverflowException rather than silently wrapping
            dynamic overflowSrc = Activator.CreateInstance(srcType)!;
            overflowSrc.BigNumber = (long)int.MaxValue + 42L;
            overflowSrc.Timestamp = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Unspecified);
            Action overflowCall = () => { _ = mapper.Map(overflowSrc); };
            overflowCall.Should().Throw<OverflowException>();

            // Unspecified DateTime normalizes to UTC TimeSpan.Zero rather than local timezone drift
            dynamic validSrc = Activator.CreateInstance(srcType)!;
            validSrc.BigNumber = 123L;
            validSrc.Timestamp = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Unspecified);
            dynamic dst = mapper.Map(validSrc);
            ((int)dst.BigNumber).Should().Be(123);
            ((DateTimeOffset)dst.Timestamp).Offset.Should().Be(TimeSpan.Zero);
        });
    }

    [Fact]
    public void Track1_ModifiersInterfacesAndDeterministicDiSorting_CompileAndEmitCorrectly()
    {
        string source = @"
using System;

[assembly: EricksonLopez.Mapper.MapperDefaults(StrictMapping = false)]
[assembly: EricksonLopez.Mapper.GenerateMapperRegistration(MethodName = ""AddTestMappers"")]

namespace Microsoft.Extensions.DependencyInjection
{
    public interface IServiceCollection { }
}

namespace Microsoft.Extensions.DependencyInjection.Extensions
{
    public static class ServiceCollectionDescriptorExtensions
    {
        public static Microsoft.Extensions.DependencyInjection.IServiceCollection TryAddSingleton<T>(this Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class => services;
    }
}

namespace TestNamespace
{

public class Src { public int Id { get; set; } public string? Extra { get; set; } }
public class Dst { public int Id { get; set; } }

public partial interface IUserMapper
{
    Dst Map(Src source);
}

[Mapper]
internal partial class ZebraMapper
{
    public partial Dst Map(Src source);
}

[Mapper]
public static partial class StaticMapper
{
    public static partial Dst Map(Src source);
}

[Mapper]
public partial class AntMapper : IUserMapper
{
    public partial Dst Map(Src source);
}
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var srcType = assembly.GetType("TestNamespace.Src")!;
            dynamic src = Activator.CreateInstance(srcType)!;
            src.Id = 77;

            var staticType = assembly.GetType("TestNamespace.StaticMapper")!;
            dynamic staticRes = staticType.GetMethod("Map")!.Invoke(null, new object[] { src })!;
            ((int)staticRes.Id).Should().Be(77);

            var antImplType = assembly.GetType("TestNamespace.AntMapper")!;
            dynamic ant = Activator.CreateInstance(antImplType)!;
            dynamic antRes = ant.Map(src);
            ((int)antRes.Id).Should().Be(77);
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generatedSource.Should().Contain("internal partial class ZebraMapper");
        generatedSource.Should().Contain("public static partial class StaticMapper");
        generatedSource.Should().NotContain("this.");

        int diIdx = generatedSource.IndexOf("AddTestMappers", StringComparison.Ordinal);
        diIdx.Should().BeGreaterThanOrEqualTo(0);
        int antIdx = generatedSource.IndexOf("AntMapper", diIdx, StringComparison.Ordinal);
        int zebraIdx = generatedSource.IndexOf("ZebraMapper", diIdx, StringComparison.Ordinal);
        antIdx.Should().BeGreaterThan(diIdx);
        zebraIdx.Should().BeGreaterThan(antIdx);

        // Also verify file-scoped modifier emission in AST mode
        string fileSource = @"
namespace TestNamespace;
public class Src { public int Id { get; set; } }
public class Dst { public int Id { get; set; } }
[Mapper]
file partial class FileScopedMapper
{
    public partial Dst Map(Src source);
}
";
        var (fileDiags, fileOutput) = GeneratorTestHelper.RunGeneratorSimple(fileSource);
        fileDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        fileOutput.Should().Contain("file partial class FileScopedMapper");
    }
}
