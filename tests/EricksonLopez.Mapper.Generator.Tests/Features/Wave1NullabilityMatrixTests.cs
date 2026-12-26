// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

using EricksonLopez.Mapper.Generator.Tests.Infrastructure;

public class Wave1NullabilityMatrixTests
{
    [Fact]
    public void EMIT_002_NULL_01_To_11_NullableMethodSignaturesStructsAndScalars_ExecuteCleanlyUnderStrictNullable()
    {
        string source = @"
using System;

namespace TestNamespace;

public enum SrcRole { Guest = 1, Admin = 2 }
public enum DstRole { Guest = 10, Admin = 20 }

public record struct SrcStruct(int Code, string Label);
public record struct DstStruct(int Code, string Label);

public class SrcObj { public int Id { get; set; } }
public class DstObj { public int Id { get; set; } }

public class NullableScalarsSrc
{
    public long? NarrowNum { get; set; }
    public SrcRole? Role { get; set; }
    public Guid? CorrelationId { get; set; }
    public string? ExternalId { get; set; }
    public DateTime? BornOn { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}

public class NullableScalarsDst
{
    public int? NarrowNum { get; set; }
    public DstRole? Role { get; set; }
    public string? CorrelationId { get; set; }
    public Guid? ExternalId { get; set; }
    public DateOnly? BornOn { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

[Mapper]
public partial class NullMatrixMapper
{
    // NULL-01
    public partial DstObj MapNonNull(SrcObj s);

    // NULL-02
    public partial DstObj? MapNullableRef(SrcObj? s);

    // NULL-03
    public partial DstStruct? MapNullableStruct(SrcStruct? s);

    // NULL-04..11
    public partial NullableScalarsDst MapScalars(NullableScalarsSrc s);
}
";
        var (diagnostics, generatedSource) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.NullMatrixMapper")!;
            var srcObjType = assembly.GetType("TestNamespace.SrcObj")!;
            var srcStructType = assembly.GetType("TestNamespace.SrcStruct")!;
            var scalarsSrcType = assembly.GetType("TestNamespace.NullableScalarsSrc")!;
            var srcRoleType = assembly.GetType("TestNamespace.SrcRole")!;
            var dstRoleType = assembly.GetType("TestNamespace.DstRole")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // NULL-01: throws ArgumentNullException on null
            Action callNull = () => { _ = mapper.MapNonNull(null!); };
            callNull.Should().Throw<ArgumentNullException>();

            // NULL-02: preserves nullable ref return and returns null on null
            ((object?)mapper.MapNullableRef(null)).Should().BeNull();
            dynamic nonNullIn = Activator.CreateInstance(srcObjType)!;
            nonNullIn.Id = 55;
            ((int)mapper.MapNullableRef(nonNullIn).Id).Should().Be(55);

            // NULL-03: Nullable<SrcStruct> -> Nullable<DstStruct>
            ((object?)mapper.MapNullableStruct(null)).Should().BeNull();
            object structIn = Activator.CreateInstance(srcStructType, 7, "ok")!;
            object? structOut = mapperType.GetMethod("MapNullableStruct")!.Invoke(mapper, new[] { structIn });
            structOut.Should().NotBeNull();
            ((int)structOut!.GetType().GetProperty("Code")!.GetValue(structOut)!).Should().Be(7);

            // NULL-04..11 (all null)
            dynamic allNull = Activator.CreateInstance(scalarsSrcType)!;
            dynamic resNull = mapper.MapScalars(allNull);
            ((int?)resNull.NarrowNum).Should().BeNull();
            ((object?)resNull.Role).Should().BeNull();
            ((string?)resNull.CorrelationId).Should().BeNull();
            ((Guid?)resNull.ExternalId).Should().BeNull();
            ((DateOnly?)resNull.BornOn).Should().BeNull();
            ((DateTime?)resNull.UpdatedAt).Should().BeNull();

            // NULL-04..11 (all populated)
            var guid = Guid.Parse("11111111-2222-3333-4444-555555555555");
            var dtoOffset = new DateTimeOffset(2026, 3, 4, 15, 30, 0, TimeSpan.FromHours(-5));
            dynamic populated = Activator.CreateInstance(scalarsSrcType)!;
            populated.NarrowNum = 42L;
            populated.Role = (dynamic)Enum.ToObject(srcRoleType, 2); // Admin
            populated.CorrelationId = guid;
            populated.ExternalId = guid.ToString();
            populated.BornOn = new DateTime(2000, 1, 2, 0, 0, 0, DateTimeKind.Utc);
            populated.UpdatedAt = dtoOffset;

            dynamic resVal = mapper.MapScalars(populated);
            ((int?)resVal.NarrowNum).Should().Be(42);
            ((int)resVal.Role!).Should().Be((int)Enum.Parse(dstRoleType, "Admin"));
            ((string?)resVal.CorrelationId).Should().Be(guid.ToString());
            ((Guid?)resVal.ExternalId).Should().Be(guid);
            ((DateOnly?)resVal.BornOn).Should().Be(new DateOnly(2000, 1, 2));
            ((DateTime?)resVal.UpdatedAt).Should().Be(dtoOffset.UtcDateTime);
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generatedSource.Should().Contain("public partial global::TestNamespace.DstObj? MapNullableRef(global::TestNamespace.SrcObj? s)");
    }

    [Fact]
    public void EMIT_002_NULL_12_And_16_NullableToNonNullableAndElementNullability_EmitELM004EvenWhenNonStrict()
    {
        string source = @"
using System.Collections.Generic;

[assembly: EricksonLopez.Mapper.MapperDefaults(StrictMapping = false)]

namespace TestNamespace;

public class Child { public int X { get; set; } }

public class Src
{
    public string? Title { get; set; }
    public List<string?> Names { get; set; } = new();
    public Dictionary<string, Child?> Children { get; set; } = new();
}

public class Dst
{
    public string Title { get; set; } = string.Empty;
    public List<string> Names { get; set; } = new();
    public Dictionary<string, Child> Children { get; set; } = new();
}

[Mapper(StrictMapping = false)]
public partial class NonStrictNullCheckMapper
{
    public partial Dst Map(Src s);
    public partial Child MapChild(Child c);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Where(d => d.Id == "ELM004" && d.Severity == DiagnosticSeverity.Error).Should().HaveCountGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void EMIT_002_NULL_13_To_15_NullableNestedStructsAndValueObjects_ExecuteCleanly()
    {
        string source = @"
namespace TestNamespace;

[ValueObject]
public readonly record struct EmailVo(string Value);

[ValueObject]
public readonly record struct OrderIdVo(int Value);

public record struct ChildStruct(int X);
public record struct ChildDtoStruct(int X);

public class ChildRef { public int X { get; set; } }

public class ContainerSrc
{
    public ChildStruct? OptStruct { get; set; }
    public ChildRef? OptRef { get; set; }
    public EmailVo? Email { get; set; }
    public OrderIdVo? OrderId { get; set; }
}

public class ContainerDst
{
    public ChildDtoStruct? OptStruct { get; set; }
    public ChildDtoStruct? OptRef { get; set; }
    public string? Email { get; set; }
    public int? OrderId { get; set; }
}

[Mapper]
public partial class NestedStructVoMapper
{
    public partial ContainerDst Map(ContainerSrc s);
    public partial ChildDtoStruct MapStruct(ChildStruct s);
    public partial ChildDtoStruct MapRef(ChildRef s);
}
";
        GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.NestedStructVoMapper")!;
            var srcType = assembly.GetType("TestNamespace.ContainerSrc")!;
            var childStructType = assembly.GetType("TestNamespace.ChildStruct")!;
            var childRefType = assembly.GetType("TestNamespace.ChildRef")!;
            var emailVoType = assembly.GetType("TestNamespace.EmailVo")!;
            var orderIdVoType = assembly.GetType("TestNamespace.OrderIdVo")!;

            dynamic mapper = Activator.CreateInstance(mapperType)!;

            // Null case
            dynamic nullSrc = Activator.CreateInstance(srcType)!;
            dynamic nullDst = mapper.Map(nullSrc);
            ((object?)nullDst.OptStruct).Should().BeNull();
            ((object?)nullDst.OptRef).Should().BeNull();
            ((string?)nullDst.Email).Should().BeNull();
            ((int?)nullDst.OrderId).Should().BeNull();

            // Non-null case
            dynamic valSrc = Activator.CreateInstance(srcType)!;
            valSrc.OptStruct = (dynamic)Activator.CreateInstance(childStructType, 10)!;
            dynamic cref = Activator.CreateInstance(childRefType)!;
            cref.X = 20;
            valSrc.OptRef = cref;
            valSrc.Email = (dynamic)Activator.CreateInstance(emailVoType, "a@b.com")!;
            valSrc.OrderId = (dynamic)Activator.CreateInstance(orderIdVoType, 99)!;

            dynamic valDst = mapper.Map(valSrc);
            ((int)valDst.OptStruct!.X).Should().Be(10);
            ((int)valDst.OptRef!.X).Should().Be(20);
            ((string?)valDst.Email).Should().Be("a@b.com");
            ((int?)valDst.OrderId).Should().Be(99);
        });
    }

    [Fact]
    public void EMIT_002_NULL_17_And_18_NonNullDictionariesAndFallbacks_CompileWithZeroCS8601AndExecute()
    {
        string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace TestNamespace;

public class Src
{
    public bool IsVip { get; set; }
    public string? Tier { get; set; }
    public Guid? Token { get; set; }
    public Dictionary<string, int> Dict { get; set; } = new();
    public FrozenDictionary<string, int> Frozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public ImmutableHashSet<string> ImmSet { get; set; } = ImmutableHashSet<string>.Empty;
}

public class Dst
{
    public string Tier { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public Dictionary<string, int> Dict { get; set; } = new();
    public FrozenDictionary<string, int> Frozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
    public ImmutableHashSet<string> ImmSet { get; set; } = ImmutableHashSet<string>.Empty;
}

[Mapper(StrictMapping = false)]
public partial class FallbackAndCollectionsMapper
{
    [MapNullFallback(nameof(Dst.Tier), ""source.IsVip ? \""VIP\"" : \""STD\"""")]
    [MapNullFallback(nameof(Dst.Token), ""\""none\"""")]
    public partial Dst Map(Src source);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.FallbackAndCollectionsMapper")!;
            var srcType = assembly.GetType("TestNamespace.Src")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            dynamic src1 = Activator.CreateInstance(srcType)!;
            src1.IsVip = true;
            src1.Tier = null;
            src1.Token = null;
            src1.Dict = new Dictionary<string, int> { ["k"] = 1 };
            src1.Frozen = new Dictionary<string, int> { ["f"] = 2 }.ToFrozenDictionary();
            src1.ImmDict = ImmutableDictionary<string, int>.Empty.Add("i", 3);
            src1.ImmSet = ImmutableHashSet.Create("x", "y");

            dynamic dst1 = mapper.Map(src1);
            ((string)dst1.Tier).Should().Be("VIP");
            ((string)dst1.Token).Should().Be("none");
            ((Dictionary<string, int>)dst1.Dict)["k"].Should().Be(1);
            ((FrozenDictionary<string, int>)dst1.Frozen)["f"].Should().Be(2);
            ((ImmutableDictionary<string, int>)dst1.ImmDict)["i"].Should().Be(3);
            ((ImmutableHashSet<string>)dst1.ImmSet).Should().Contain("x");

            dynamic src2 = Activator.CreateInstance(srcType)!;
            src2.IsVip = false;
            src2.Tier = null;
            var g = Guid.NewGuid();
            src2.Token = g;
            dynamic dst2 = mapper.Map(src2);
            ((string)dst2.Tier).Should().Be("STD");
            ((string)dst2.Token).Should().Be(g.ToString());
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }
}
