// Copyright © Erickson Lopez. MIT License.
using System;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class Wave3RegressionTests
{
    [Fact]
    public void CONV_007_StringToEnum_HonorsEnumIgnoreCase_AndThrowsOnUndefinedOrOutOfRangeValues()
    {
        string source = @"
using System;
using EricksonLopez.Mapper;

namespace TestNamespace;

public enum Role { Admin = 1, Member = 2 }

[Flags]
public enum Permissions
{
    None = 0,
    Read = 1,
    Write = 2
}

public class Src
{
    public string RoleText { get; set; } = string.Empty;
    public string PermsText { get; set; } = string.Empty;
}

public class Dst
{
    public Role RoleText { get; set; }
    public Permissions PermsText { get; set; }
}

[Mapper]
[EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
public partial class CaseInsensitiveMapper
{
    public partial Dst Map(Src source);
}

[Mapper]
[EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = false)]
public partial class CaseSensitiveMapper
{
    public partial Dst Map(Src source);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(
            source,
            assembly =>
            {
                var ciMapper = Activator.CreateInstance(assembly.GetType("TestNamespace.CaseInsensitiveMapper")!)!;
                var csMapper = Activator.CreateInstance(assembly.GetType("TestNamespace.CaseSensitiveMapper")!)!;
                var ciMap = ciMapper.GetType().GetMethod("Map")!;
                var csMap = csMapper.GetType().GetMethod("Map")!;

                var srcType = assembly.GetType("TestNamespace.Src")!;
                object MakeSrc(string role, string perms)
                {
                    var s = Activator.CreateInstance(srcType)!;
                    srcType.GetProperty("RoleText")!.SetValue(s, role);
                    srcType.GetProperty("PermsText")!.SetValue(s, perms);
                    return s;
                }

                // 1. EnumIgnoreCase = true accepts lowercase "admin" and valid flags "read, write"
                var ciResult = ciMap.Invoke(ciMapper, new[] { MakeSrc("admin", "read, write") })!;
                ciResult.GetType().GetProperty("RoleText")!.GetValue(ciResult)!.ToString().Should().Be("Admin");
                ciResult.GetType().GetProperty("PermsText")!.GetValue(ciResult)!.ToString().Should().Be("Read, Write");

                // 2. EnumIgnoreCase = false rejects mismatched casing with ArgumentException
                Action wrongCase = () =>
                {
                    try { csMap.Invoke(csMapper, new[] { MakeSrc("admin", "Read") }); }
                    catch (System.Reflection.TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
                };
                wrongCase.Should().Throw<ArgumentException>();

                // 3. Out-of-range numeric string "99999" throws ArgumentOutOfRangeException
                Action numericOutOfRange = () =>
                {
                    try { ciMap.Invoke(ciMapper, new[] { MakeSrc("99999", "Read") }); }
                    catch (System.Reflection.TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
                };
                numericOutOfRange.Should().Throw<ArgumentOutOfRangeException>();

                // 4. Undefined [Flags] numeric string "129" throws ArgumentOutOfRangeException
                Action undefinedFlags = () =>
                {
                    try { ciMap.Invoke(ciMapper, new[] { MakeSrc("Admin", "129") }); }
                    catch (System.Reflection.TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
                };
                undefinedFlags.Should().Throw<ArgumentOutOfRangeException>();
            });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags.Should().Contain(d => d.Id == "ELM016");
    }

    [Fact]
    public void CONV_007_DomainPrimitiveValueObject_WithPrivateCtorFactoryAndInheritedValue_MapsRoundTrip()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

public abstract class DomainPrimitiveBase<T>
{
    public T Value { get; }
    protected DomainPrimitiveBase(T value) => Value = value;
}

[ValueObject]
public sealed class OrderCode : DomainPrimitiveBase<string>
{
    private OrderCode(string value) : base(value) { }
    public static OrderCode Create(string value) => new OrderCode(value);
}

public class RawOrder { public string Code { get; set; } = string.Empty; }
public class DomainOrder { public OrderCode Code { get; set; } = null!; }

[Mapper]
public partial class DomainPrimitiveMapper
{
    public partial DomainOrder ToDomain(RawOrder source);
    public partial RawOrder ToRaw(DomainOrder source);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(
            source,
            assembly =>
            {
                var mapper = Activator.CreateInstance(assembly.GetType("TestNamespace.DomainPrimitiveMapper")!)!;
                var rawType = assembly.GetType("TestNamespace.RawOrder")!;
                var raw = Activator.CreateInstance(rawType)!;
                rawType.GetProperty("Code")!.SetValue(raw, "ORD-42");

                var domain = mapper.GetType().GetMethod("ToDomain")!.Invoke(mapper, new[] { raw })!;
                var vo = domain.GetType().GetProperty("Code")!.GetValue(domain)!;
                vo.GetType().GetProperty("Value")!.GetValue(vo).Should().Be("ORD-42");

                var roundTrip = mapper.GetType().GetMethod("ToRaw")!.Invoke(mapper, new[] { domain })!;
                roundTrip.GetType().GetProperty("Code")!.GetValue(roundTrip).Should().Be("ORD-42");
            });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void CONV_007_ValueObjectWithPrivateCtorAndNoCreateFactory_EmitsELM002WithoutCS0122()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace TestNamespace;

[ValueObject]
public sealed class PrivateOnlyVo
{
    public string Value { get; }
    private PrivateOnlyVo(string value) => Value = value;
}

public class Src { public string Item { get; set; } = string.Empty; }
public class Dst { public PrivateOnlyVo Item { get; set; } = null!; }

[Mapper]
public partial class InvalidVoMapper
{
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _, outComp) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM002");
        outComp.GetDiagnostics().Where(d => d.Id == "CS0122").Should().BeEmpty();
    }

    [Fact]
    public void CONV_007_SpeculativeFailedVoProbe_ProducesZeroPhantomELM025Diagnostics()
    {
        string source = @"
using System;
using EricksonLopez.Mapper;

namespace TestNamespace;

[ValueObject]
public sealed class Money
{
    public decimal Amount { get; }
    private Money(decimal amount) => Amount = amount;
    public static Money Create(decimal amount) => new Money(amount);
}

public class Src { public Guid Price { get; set; } }
public class Dst { public Money Price { get; set; } = null!; }

[Mapper]
public partial class ProbeMapper
{
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diagnostics.Should().Contain(d => d.Id == "ELM003");
        diagnostics.Should().NotContain(d => d.Id == "ELM025");
    }

    [Fact]
    public void PERF_001_QG10_GeneratedMappers_AllocateZeroParasiticBytes()
    {
        string source = @"
using System;
using System.Collections.Generic;
using EricksonLopez.Mapper;

namespace TestNamespace;

public enum Status { Pending, Approved, Rejected }

public readonly struct ConvIn { public int V { get; init; } }
public readonly struct ConvOut { public int V { get; init; } }

public sealed class StatelessPlusOneConverter : IConverter<ConvIn, ConvOut>
{
    public ConvOut Convert(ConvIn source) => new ConvOut { V = source.V + 1 };
}

public readonly struct EnumSrc { public Status Status { get; init; } }
public readonly struct EnumDst { public string Status { get; init; } }

public sealed class ListSrc { public List<int> Items { get; set; } = new(); }
public sealed class ListDst { public List<int> Items { get; set; } = new(); }

public sealed class SetSrc { public HashSet<int> Tags { get; set; } = new(); }
public sealed class SetDst { public HashSet<int> Tags { get; set; } = new(); }

[Mapper]
public partial class PerfMapper
{
    [UseConverter(typeof(StatelessPlusOneConverter))]
    public partial ConvOut MapConv(ConvIn source);

    public partial EnumDst MapEnum(EnumSrc source);
    public partial ListDst MapList(ListSrc source);
    public partial SetDst MapSet(SetSrc source);
}

public static class PerfProbe
{
    public static (long ConvBytes, long EnumBytes, long ListDeltaBytes, long SetDeltaBytes) Measure()
    {
        var mapper = new PerfMapper();
        var convIn = new ConvIn { V = 10 };
        var enumSrc = new EnumSrc { Status = Status.Approved };
        var listSrc = new ListSrc { Items = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 } };
        var setSrc = new SetSrc { Tags = new HashSet<int> { 1, 2, 3, 4, 5, 6, 7, 8 } };

        // Warmup >= 50 iterations to settle JIT/static init
        for (int i = 0; i < 64; i++)
        {
            _ = mapper.MapConv(convIn);
            _ = mapper.MapEnum(enumSrc);
            _ = mapper.MapList(listSrc);
            _ = mapper.MapSet(setSrc);
            _ = BaselineListCopy(listSrc);
            _ = BaselineSetCopy(setSrc);
        }

        long c0 = GC.GetAllocatedBytesForCurrentThread();
        var cRes = mapper.MapConv(convIn);
        long c1 = GC.GetAllocatedBytesForCurrentThread();
        if (cRes.V != 11) throw new InvalidOperationException();

        long e0 = GC.GetAllocatedBytesForCurrentThread();
        var eRes = mapper.MapEnum(enumSrc);
        long e1 = GC.GetAllocatedBytesForCurrentThread();
        if (!ReferenceEquals(eRes.Status, nameof(Status.Approved))) throw new InvalidOperationException();

        long lb0 = GC.GetAllocatedBytesForCurrentThread();
        var lb = BaselineListCopy(listSrc);
        long lb1 = GC.GetAllocatedBytesForCurrentThread();
        long lm0 = GC.GetAllocatedBytesForCurrentThread();
        var lm = mapper.MapList(listSrc);
        long lm1 = GC.GetAllocatedBytesForCurrentThread();
        if (lb.Items.Count != lm.Items.Count) throw new InvalidOperationException();

        long sb0 = GC.GetAllocatedBytesForCurrentThread();
        var sb = BaselineSetCopy(setSrc);
        long sb1 = GC.GetAllocatedBytesForCurrentThread();
        long sm0 = GC.GetAllocatedBytesForCurrentThread();
        var sm = mapper.MapSet(setSrc);
        long sm1 = GC.GetAllocatedBytesForCurrentThread();
        if (sb.Tags.Count != sm.Tags.Count) throw new InvalidOperationException();

        return (c1 - c0, e1 - e0, (lm1 - lm0) - (lb1 - lb0), (sm1 - sm0) - (sb1 - sb0));
    }

    private static ListDst BaselineListCopy(ListSrc source)
    {
        var items = new List<int>(source.Items.Count);
        foreach (var item in source.Items) items.Add(item);
        return new ListDst { Items = items };
    }

    private static SetDst BaselineSetCopy(SetSrc source)
    {
        var tags = new HashSet<int>(source.Tags.Count);
        foreach (var item in source.Tags) tags.Add(item);
        return new SetDst { Tags = tags };
    }
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(
            source,
            assembly =>
            {
                var probeType = assembly.GetType("TestNamespace.PerfProbe")!;
                var result = ((long ConvBytes, long EnumBytes, long ListDeltaBytes, long SetDeltaBytes))
                    probeType.GetMethod("Measure")!.Invoke(null, null)!;

                result.ConvBytes.Should().Be(0, "[UseConverter(typeof(...))] static cache must allocate 0 bytes per call");
                result.EnumBytes.Should().Be(0, "non-[Flags] Enum -> string nameof switch must allocate 0 bytes");
                result.ListDeltaBytes.Should().Be(0, "List<T> mapping must not allocate a discarded pre-initialized List<T>");
                result.SetDeltaBytes.Should().Be(0, "HashSet<T> mapping must not allocate a discarded pre-initialized HashSet<T>");
            });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }
}
