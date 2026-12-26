// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

using EricksonLopez.Mapper.Generator.Tests.Infrastructure;

public class Wave1RegressionTests
{
    [Fact]
    public void GEN_002_AssemblyStrictFalseOverriddenByMapperStrictTrue_PreservesELM001AndELM004()
    {
        string source = @"
[assembly: EricksonLopez.Mapper.MapperDefaults(StrictMapping = false)]

namespace TestNamespace;

public class Src { public string? Name { get; set; } }
public class Dst { public string Name { get; set; } = string.Empty; public int Extra { get; set; } }

[Mapper(StrictMapping = true)]
public partial class StrictOverrideMapper
{
    public partial Dst Map(Src s);
}
";
        var (diagnostics, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);

        diagnostics.Should().Contain(d => d.Id == "ELM001" && d.Severity == DiagnosticSeverity.Error);
        diagnostics.Should().Contain(d => d.Id == "ELM004" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void GEN_003_NestedMapperRecordMapperSpecialTypeMethodAndCollidingNamespaces_CompileAndExecute()
    {
        string source = @"
using System;

namespace OuterNs
{
    public class Src { public int Id { get; set; } }
    public class Dst { public int Id { get; set; } }

    public partial class Outer
    {
        [Mapper]
        public partial class InnerMapper
        {
            public partial Dst Map(Src s);
        }
    }

    [Mapper]
    public partial record RecordMapper
    {
        public partial Dst Map(Src s);
        public partial string MapDateOnlyToString(DateOnly d);
        public partial string MapDateOnlyToString(DateOnly d) => d.ToString(""O"");
        public partial int NarrowLong(long x);
    }
}

namespace A.B
{
    public class Payload { public int V { get; set; } }
    [Mapper]
    public partial class CollidingMapper
    {
        public partial Payload Map(Payload s);
    }
}

namespace A_B
{
    public class Payload { public int V { get; set; } }
    [Mapper]
    public partial class CollidingMapper
    {
        public partial Payload Map(Payload s);
    }
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var innerType = assembly.GetType("OuterNs.Outer+InnerMapper")!;
            var recType = assembly.GetType("OuterNs.RecordMapper")!;
            var srcType = assembly.GetType("OuterNs.Src")!;

            dynamic inner = Activator.CreateInstance(innerType)!;
            dynamic rec = Activator.CreateInstance(recType)!;
            dynamic src = Activator.CreateInstance(srcType)!;
            src.Id = 42;

            ((int)inner.Map(src).Id).Should().Be(42);
            ((int)rec.Map(src).Id).Should().Be(42);
            ((int)rec.NarrowLong(123L)).Should().Be(123);

            var abType = assembly.GetType("A.B.CollidingMapper")!;
            var a_bType = assembly.GetType("A_B.CollidingMapper")!;
            abType.Should().NotBeNull();
            a_bType.Should().NotBeNull();
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void GEN_003_TwoParamVoid_And_OpenGenericMapper_And_SplitPartialFiles_BehavePerContract()
    {
        string invalidSource = @"
namespace TestNamespace;
public class S { public int X { get; set; } }
public class D { public int X { get; set; } }

[Mapper]
public partial class InvalidDeclsMapper
{
    public partial void Update(S s, D d);
}

[Mapper]
public partial class GenericMapper<T>
{
    public partial D Map(S s);
}
";
        var (invalidDiags, _, _) = GeneratorTestHelper.RunGenerator(invalidSource, verifyEmittedCodeCompiles: false);
        invalidDiags.Where(d => d.Id == "ELM028" && d.Severity == DiagnosticSeverity.Error).Should().HaveCount(2);

        // Split partial mapper declarations across multiple SyntaxTrees
        var refs = new MetadataReference[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location)
        };
        var tree1 = CSharpSyntaxTree.ParseText("using EricksonLopez.Mapper; namespace SplitNs { public class S { public int X { get; set; } } public class D { public int X { get; set; } } [Mapper] public partial class SplitMapper { public partial D Map1(S s); } }", path: "Part1.cs");
        var tree2 = CSharpSyntaxTree.ParseText("namespace SplitNs { public partial class SplitMapper { public partial D Map2(S s); } }", path: "Part2.cs");
        var comp = CSharpCompilation.Create("SplitAsm", new[] { tree1, tree2 }, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(comp, out var outComp, out var splitDiags);
        splitDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void RES_001_NonNullDottedPathNullableIntermediateAndTypoSegment_BehaveExactly()
    {
        string validPaths = @"
namespace TestNamespace;

public class Address { public int ZipCode { get; set; } }
public class Customer { public Address Address { get; set; } = new(); }
public class MaybeCustomer { public Address Address { get; set; } = new(); }
public class Order
{
    public Customer Customer { get; set; } = new();
    public MaybeCustomer? MaybeCustomer { get; set; }
}
public class OrderDto
{
    public int Zip { get; set; }
    public int? MaybeZip { get; set; }
}

[Mapper]
public partial class PathMapper
{
    [MapProperty(""Customer.Address.ZipCode"", ""Zip"")]
    [MapProperty(""MaybeCustomer.Address.ZipCode"", ""MaybeZip"")]
    public partial OrderDto Map(Order source);
}
";
        var (diagnostics, generated) = GeneratorTestHelper.EmitAndExecute(validPaths, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.PathMapper")!;
            var orderType = assembly.GetType("TestNamespace.Order")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic order = Activator.CreateInstance(orderType)!;
            order.Customer.Address.ZipCode = 90210;
            order.MaybeCustomer = null;

            dynamic dto = mapper.Map(order);
            ((int)dto.Zip).Should().Be(90210);
            ((int?)dto.MaybeZip).Should().BeNull();
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().Contain("Zip = source.Customer.Address.ZipCode");
        generated.Should().Contain("MaybeZip = source.MaybeCustomer?.Address.ZipCode");

        string badPath = @"
namespace TestNamespace;
public class Address { public int ZipCode { get; set; } }
public class Customer { public Address Address { get; set; } = new(); }
public class Order { public Customer Customer { get; set; } = new(); }
public class OrderDto { public int Zip { get; set; } }
[Mapper]
public partial class BadPathMapper
{
    [MapProperty(""Customer.MissingSeg.ZipCode"", ""Zip"")]
    public partial OrderDto Map(Order source);
}
";
        var (badDiags, _, _) = GeneratorTestHelper.RunGenerator(badPath, verifyEmittedCodeCompiles: false);
        badDiags.Should().Contain(d => d.Id == "ELM027" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void SEC_003_InheritedMapperIgnoreOverrideAndMapIgnoreSourcePrefix_BlockSensitiveProperties()
    {
        string overrideSource = @"
namespace TestNamespace;

public class BaseDto
{
    [MapperIgnore]
    public virtual string InternalSecret { get; set; } = ""KEEP"";
}

public class DerivedDto : BaseDto
{
    public override string InternalSecret { get; set; } = ""KEEP"";
    public string Name { get; set; } = string.Empty;
}

public class Src
{
    public string InternalSecret { get; set; } = ""LEAK"";
    public string Name { get; set; } = ""Alice"";
}

[Mapper]
public partial class OverrideIgnoreMapper
{
    public partial DerivedDto Map(Src source);
}
";
        var (diagnostics, generated) = GeneratorTestHelper.EmitAndExecute(overrideSource, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.OverrideIgnoreMapper")!;
            var srcType = assembly.GetType("TestNamespace.Src")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic src = Activator.CreateInstance(srcType)!;
            src.InternalSecret = "EXFILTRATED";
            src.Name = "Bob";

            dynamic dst = mapper.Map(src);
            ((string)dst.Name).Should().Be("Bob");
            ((string)dst.InternalSecret).Should().Be("KEEP");
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().NotContain("InternalSecret");

        // [MapIgnoreSource("Customer")] must block "Customer.Secret"
        string prefixSource = @"
namespace TestNamespace;
public class Cust { public string Secret { get; set; } = ""S""; }
public class Src { public Cust Customer { get; set; } = new(); }
public class Dst { public string Secret { get; set; } = string.Empty; }
[Mapper]
public partial class PrefixBlockMapper
{
    [MapIgnoreSource(""Customer"")]
    [MapProperty(""Customer.Secret"", ""Secret"")]
    public partial Dst Map(Src source);
}
";
        var (prefixDiags, _, _) = GeneratorTestHelper.RunGenerator(prefixSource, verifyEmittedCodeCompiles: false);
        prefixDiags.Should().Contain(d => d.Id == "ELM001" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void RES_002_CalculatedPropsInternalSetReadOnlyStructOptionalCtorParamRequiredAndInterfaceTargets()
    {
        string validSource = @"
namespace TestNamespace;

public class InvoiceSrc
{
    public int A { get; set; }
    public int B { get; set; }
    public int Total => A + B;
    public int Code { get; set; }
}

public class InvoiceDst
{
    public int Total { get; set; }
    public int Code { get; internal set; }
}

public readonly struct PointStruct
{
    public int X { get; }
    public int Y { get; }
    public PointStruct(int x, int y) { X = x; Y = y; }
}

public class OptCtorTarget
{
    public int A { get; }
    public string Optional { get; }
    public int C { get; }
    public OptCtorTarget(int a, string optional = ""DEFAULT"", int c = 0)
    {
        A = a;
        Optional = optional;
        C = c;
    }
}

public class OptSrc { public int A { get; set; } public int C { get; set; } }

[Mapper]
public partial class ResolutionMapper
{
    public partial InvoiceDst MapInvoice(InvoiceSrc s);
    public partial PointStruct MapPoint(PointStruct s);

    [MapIgnore(""optional"")]
    public partial OptCtorTarget MapOpt(OptSrc s);
}
";
        GeneratorTestHelper.EmitAndExecute(validSource, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.ResolutionMapper")!;
            var invSrcType = assembly.GetType("TestNamespace.InvoiceSrc")!;
            var optSrcType = assembly.GetType("TestNamespace.OptSrc")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            dynamic inv = Activator.CreateInstance(invSrcType)!;
            inv.A = 10;
            inv.B = 25;
            inv.Code = 7;
            dynamic invDst = mapper.MapInvoice(inv);
            ((int)invDst.Total).Should().Be(35);
            ((int)invDst.Code).Should().Be(7);

            dynamic optSrc = Activator.CreateInstance(optSrcType)!;
            optSrc.A = 5;
            optSrc.C = 99;
            dynamic optDst = mapper.MapOpt(optSrc);
            ((int)optDst.A).Should().Be(5);
            ((string)optDst.Optional).Should().Be("DEFAULT");
            ((int)optDst.C).Should().Be(99);
        });

        // Required destination member omitted by StrictMapping=false or [MapIgnore] -> ELM028
        string reqSource = @"
namespace TestNamespace;
public class ReqSrc { public int A { get; set; } }
public class ReqDst { public int A { get; set; } public required string MustSet { get; set; } }
[Mapper(StrictMapping = false)]
public partial class ReqMapper
{
    public partial ReqDst Map(ReqSrc s);
}
";
        var (reqDiags, _, _) = GeneratorTestHelper.RunGenerator(reqSource, verifyEmittedCodeCompiles: false);
        reqDiags.Should().Contain(d => d.Id == "ELM028" && d.Severity == DiagnosticSeverity.Error);

        // Abstract target without [MapDerivedType] / [MapFactory] -> ELM002
        string absSource = @"
namespace TestNamespace;
public class AbsSrc { public int A { get; set; } }
public abstract class AbsDst { public int A { get; set; } }
[Mapper]
public partial class AbsMapper
{
    public partial AbsDst Map(AbsSrc s);
}
";
        var (absDiags, _, _) = GeneratorTestHelper.RunGenerator(absSource, verifyEmittedCodeCompiles: false);
        absDiags.Should().Contain(d => d.Id == "ELM002" && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void EMIT_003_CustomParameterNamesAndReservedNameCollisionGuard_CompileWithZeroCS8826()
    {
        string source = @"
namespace TestNamespace;

public class Order { public int Id { get; set; } }
public class OrderDto { public int Id { get; set; } public string Label { get; set; } = string.Empty; }

[Mapper]
public partial class ParameterNameMapper
{
    [MapValue(""Label"", ""order.Id.ToString()"")]
    public partial OrderDto MapOrder(Order order);

    [MapValue(""Label"", ""\""reserved\"""")]
    public partial OrderDto MapReservedTargetName(Order target);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.ParameterNameMapper")!;
            var orderType = assembly.GetType("TestNamespace.Order")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;
            dynamic order = Activator.CreateInstance(orderType)!;
            order.Id = 777;

            dynamic d1 = mapper.MapOrder(order);
            ((int)d1.Id).Should().Be(777);
            ((string)d1.Label).Should().Be("777");

            dynamic d2 = mapper.MapReservedTargetName(order);
            ((int)d2.Id).Should().Be(777);
            ((string)d2.Label).Should().Be("reserved");
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void CONV_005_IntToFloatLongToDoubleCrossSignAndExtremeDateTimeToDateTimeOffset_ExecuteSafely()
    {
        string source = @"
using System;

namespace TestNamespace;

public class Src
{
    public int I32 { get; set; }
    public long I64 { get; set; }
    public byte B { get; set; }
    public uint U32 { get; set; }
    public DateTime DtMinLocal { get; set; }
    public DateTime DtMaxUnspecified { get; set; }
    public DateTimeOffset OffsetVal { get; set; }
}

public class Dst
{
    public float I32 { get; set; }
    public double I64 { get; set; }
    public sbyte B { get; set; }
    public int U32 { get; set; }
    public DateTimeOffset DtMinLocal { get; set; }
    public DateTimeOffset DtMaxUnspecified { get; set; }
    public DateTime OffsetVal { get; set; }
}

[Mapper]
public partial class NumericTemporalMapper
{
    public partial Dst Map(Src s);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.NumericTemporalMapper")!;
            var srcType = assembly.GetType("TestNamespace.Src")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            var dtoSrc = new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.FromHours(2));
            dynamic validSrc = Activator.CreateInstance(srcType)!;
            validSrc.I32 = 12345;
            validSrc.I64 = 987654321L;
            validSrc.B = (byte)100;
            validSrc.U32 = 42u;
            validSrc.DtMinLocal = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Local);
            validSrc.DtMaxUnspecified = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Unspecified);
            validSrc.OffsetVal = dtoSrc;

            // Zero ArgumentOutOfRangeException for MinValue/MaxValue DateTimeKind edge cases
            dynamic dst = mapper.Map(validSrc);
            ((DateTimeOffset)dst.DtMaxUnspecified).Offset.Should().Be(TimeSpan.Zero);
            ((DateTime)dst.OffsetVal).Should().Be(dtoSrc.UtcDateTime);

            // Overflow check on unsigned/cross-sign narrowing
            dynamic overflowSrc = Activator.CreateInstance(srcType)!;
            overflowSrc.B = (byte)200; // > sbyte.MaxValue
            Action act = () => { _ = mapper.Map(overflowSrc); };
            act.Should().Throw<OverflowException>();
        });

        diagnostics.Where(d => d.Id == "ELM015").Should().HaveCountGreaterThanOrEqualTo(4);
        diagnostics.Should().Contain(d => d.Id == "ELM030" && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void CONV_006_ExtendedCollectionsJaggedArraysImmutableAndFrozenAndComparerPreservation_ExecuteCleanly()
    {
        string source = @"
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace TestNamespace;

public class Src
{
    public ImmutableArray<int> ImmArr { get; set; }
    public int[][] Jagged { get; set; } = System.Array.Empty<int[]>();
    public ImmutableHashSet<string> ImmSet { get; set; } = ImmutableHashSet<string>.Empty;
    public Dictionary<string, int> CaseInsensitiveDict { get; set; } = new(System.StringComparer.OrdinalIgnoreCase);
}

public class Dst
{
    public HashSet<int> ImmArr { get; set; } = new();
    public long[][] Jagged { get; set; } = System.Array.Empty<long[]>();
    public ImmutableHashSet<string> ImmSet { get; set; } = ImmutableHashSet<string>.Empty;
    public Dictionary<string, int> CaseInsensitiveDict { get; set; } = new();
}

[Mapper]
public partial class ExtendedCollectionsMapper
{
    public partial Dst Map(Src s);
}
";
        var (diagnostics, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapperType = assembly.GetType("TestNamespace.ExtendedCollectionsMapper")!;
            var srcType = assembly.GetType("TestNamespace.Src")!;
            dynamic mapper = Activator.CreateInstance(mapperType)!;

            dynamic src = Activator.CreateInstance(srcType)!;
            src.ImmArr = ImmutableArray.Create(1, 2, 2, 3);
            src.Jagged = new[] { new[] { 10, 20 }, new[] { 30 } };
            src.ImmSet = ImmutableHashSet.Create("a", "b");
            src.CaseInsensitiveDict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Hello"] = 99 };

            dynamic dst = mapper.Map(src);

            ((HashSet<int>)dst.ImmArr).Should().BeEquivalentTo(new[] { 1, 2, 3 });
            long[][] jagged = dst.Jagged;
            jagged.Length.Should().Be(2);
            jagged[0].Should().Equal(10L, 20L);
            jagged[1].Should().Equal(30L);
            ((ImmutableHashSet<string>)dst.ImmSet).Should().Contain("a");

            Dictionary<string, int> dict = dst.CaseInsensitiveDict;
            dict.Comparer.Should().Be(StringComparer.OrdinalIgnoreCase);
            dict["HELLO"].Should().Be(99);
        });

        diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }
}
