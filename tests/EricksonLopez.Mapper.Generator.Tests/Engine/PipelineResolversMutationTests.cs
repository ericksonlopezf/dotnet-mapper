// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Pipeline;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

public class PipelineResolversMutationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("1 +", false)]
    [InlineData("x = 1", false)]
    [InlineData("1; return null", false)]
    [InlineData("\"ok\"", true)]
    [InlineData("new Dst { X = 1 }", true)]
    [InlineData("source.Id.ToString()", true)]
    public void AttributeValidator_WhenValidatingExpressions_ShouldAcceptValidAndRejectUnsafe(string? expr, bool expected)
    {
        AttributeValidator.IsValidExpression(expr).Should().Be(expected);
    }

    [Fact]
    public void MemberResolutionEngine_WhenExplicitAndImplicitInterfaceMapperIgnorePresent_ShouldIgnoreAndPreservePaths()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace InterfaceIgnoreTest;

public interface IAuditable
{
    [MapperIgnore]
    string Secret { get; }
    [MapperIgnore]
    string ExplicitSecret { get; }
    string Visible { get; }
}

public class Src
{
    public string Secret { get; set; } = ""S"";
    public string ExplicitSecret { get; set; } = ""E"";
    public string Visible { get; set; } = ""V"";
    public string CustomerName { get; set; } = ""CustName"";
    public NestedCust Customer { get; set; } = new();
}

public class NestedCust { public string Name { get; set; } = ""N""; public string IgnoredLeaf => ""X""; }

public class Dst : IAuditable
{
    public string Secret { get; set; } = ""KEEP_S"";
    string IAuditable.ExplicitSecret => ""KEEP_E"";
    public string ExplicitSecret { get; set; } = ""KEEP_E"";
    public string Visible { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
}

[Mapper]
public partial class InterfaceIgnoreMapper
{
    [MapIgnoreSource(""Customer"")]
    [MapIgnoreSource(""  "")]
    public partial Dst Map(Src s);
}
";
        var (diags, generated) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("InterfaceIgnoreTest.InterfaceIgnoreMapper")!)!;
            var srcType = assembly.GetType("InterfaceIgnoreTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("Secret")!.GetValue(dst).Should().Be("KEEP_S");
            dst.GetType().GetProperty("Visible")!.GetValue(dst).Should().Be("V");
            // CustomerName must NOT be blocked by [MapIgnoreSource("Customer")]!
            dst.GetType().GetProperty("CustomerName")!.GetValue(dst).Should().Be("CustName");
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        generated.Should().NotContain(" Secret =");

        // Direct unit checks on IsSourcePathIgnored
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Customer", "  " };
        MemberResolutionEngine.IsSourcePathIgnored("", set).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("Customer", new HashSet<string>()).Should().BeFalse();
        MemberResolutionEngine.IsSourcePathIgnored("customer", set).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("Customer.Address.City", set).Should().BeTrue();
        MemberResolutionEngine.IsSourcePathIgnored("CustomerName", set).Should().BeFalse();
    }

    [Fact]
    public void MemberResolutionEngine_WhenShadowedInterfacePropertiesAndPathErrorsOccur_ShouldResolveAndEmitDiagnostics()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace InterfaceShadowAndPath;

public interface IBase { string Code { get; } int BaseOnly { get; } }
public interface IDerived : IBase { new string Code { get; } }

public class Middle { [MapperIgnore] public int Secret { get; set; } public int Ok { get; set; } }
public class Src : IDerived
{
    public string Code { get; set; } = ""C1"";
    public int BaseOnly { get; set; } = 7;
    public Middle Mid { get; set; } = new();
}
public class Dst { public string Code { get; set; } = string.Empty; public int BaseOnly { get; set; } }

[Mapper]
public partial class DerivedInterfaceMapper
{
    public partial Dst MapFromInterface(IDerived s);
}

[Mapper]
public partial class BadPathMapper
{
    [MapProperty(""Mid..Ok"", ""BaseOnly"")]
    [MapProperty(""Mid.Secret"", ""Code"")]
    public partial Dst MapBadPath(Src s);
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diags.Where(d => d.Id == "ELM027" && d.Severity == DiagnosticSeverity.Error).Should().HaveCount(2);
    }

    [Fact]
    public void AttributeValidator_WhenConvertersAndIgnoresInvalid_ShouldEmitExactDiagnostics()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace AttrValidatorMatrix;

public class Src { public int Id { get; set; } public Middle Mid { get; set; } = new(); }
public class Middle { public int Leaf { get; set; } }
public class Dst { public string Id { get; set; } = string.Empty; public int Extra { get; set; } }

public abstract class AbstractConv : IConverter<Src, Dst> { public abstract Dst Convert(Src s); }
public interface IIfaceConv : IConverter<Src, Dst> { }
public class PrivateCtorConv : IConverter<Src, Dst>
{
    private PrivateCtorConv() { }
    public Dst Convert(Src s) => new Dst();
}

[Mapper]
public partial class InvalidConvertersMapper
{
    private class HiddenConv : IConverter<Src, Dst> { public Dst Convert(Src s) => new Dst(); }
    private static readonly HiddenConv _staticConv = new();

    [UseConverter(typeof(AbstractConv))]
    public partial Dst MapAbstract(Src s);

    [UseConverter(typeof(IIfaceConv))]
    public partial Dst MapIface(Src s);

    [UseConverter(typeof(PrivateCtorConv))]
    public partial Dst MapPrivCtor(Src s);

    [UseConverter(""bad identifier"")]
    public partial Dst MapBadId(Src s);

    [UseConverter(""MissingField"")]
    public partial Dst MapMissingField(Src s);

    [UseConverter(nameof(_staticConv))]
    public partial Dst MapStaticFieldOnInstance(Src s);

    [MapFactory(""bad factory"")]
    public partial Dst MapBadFactoryName(Src s);

    [MapIgnoreSource(""Mid.Leaf"")]
    [MapIgnoreSource(""Mid.UnknownLeaf"")]
    [MapIgnore(""NonExistentDst"")]
    public partial Dst MapUnknownIgnores(Src s);
}

[Mapper]
public static partial class StaticMismatchMapper
{
    private static readonly int _notAConverter = 1;

    [UseConverter(nameof(_notAConverter))]
    public static partial Dst MapNotConv(Src s);
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diags.Where(d => d.Id == "ELM013").Should().HaveCount(4);
        diags.Where(d => d.Id == "ELM026").Should().HaveCount(4);
        diags.Where(d => d.Id == "ELM029").Should().HaveCount(2);
    }

    [Fact]
    public void ConstructionAndFactoryResolvers_WhenStructsSetsRequiredAndMultipleFactoriesUsed_ShouldResolveCorrectly()
    {
        string source = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace CtorAndFactoryMatrix;

public class Src
{
    public int A { get; set; }
    public string B { get; set; } = string.Empty;
    public int? NullableOpt { get; set; }
}

public readonly struct ReadOnlyPoint
{
    public int A { get; }
    public string B { get; }
    public ReadOnlyPoint(int a, string b) { A = a; B = b; }
}

public struct ExplicitParamlessStruct
{
    public int A { get; set; }
    public string B { get; set; }
    public ExplicitParamlessStruct() { A = 0; B = string.Empty; }
}

public class SetsRequiredTarget
{
    public int A { get; }
    public required string B { get; set; }

    [SetsRequiredMembers]
    public SetsRequiredTarget(int a, string b)
    {
        A = a;
        B = b;
    }
}

public class AllUnviableFactoriesTarget
{
    public int A { get; set; }
    public static AllUnviableFactoriesTarget Create(int a, string missing1, string missing2) => new();
    public static AllUnviableFactoriesTarget Create(int a, decimal missing3) => new();
}

[Mapper(StrictMapping = false)]
public partial class ConstructionMatrixMapper
{
    public partial ReadOnlyPoint MapReadOnlyStruct(Src s);
    public partial ExplicitParamlessStruct MapParamlessStruct(Src s);

    [MapIgnore(""B"")]
    public partial SetsRequiredTarget MapSetsRequired(Src s);

    [MapValue(""b"", ""\""FIXED\"""")]
    public partial ReadOnlyPoint MapWithMapValueParam(Src s);
}

[Mapper]
public partial class UnviableFactoryMapper
{
    [MapFactory(""Create"")]
    public partial AllUnviableFactoriesTarget Map(Src s);
}

[Mapper]
public partial class BadSignaturesMapper
{
    public partial int MapNoParams();
    public partial void MapTwoParams(Src s, SetsRequiredTarget d);
    public partial DstGeneric MapGeneric<T>(Src s);
    public int NonPartialMethod(Src s) => s.A;
}

public class DstGeneric { public int A { get; set; } }
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diags.Should().Contain(d => d.Id == "ELM017");
        diags.Where(d => d.Id == "ELM028").Should().HaveCountGreaterThanOrEqualTo(3);

        // Execute valid ConstructionMatrixMapper scenarios
        string validSource = @"
using System.Diagnostics.CodeAnalysis;
using EricksonLopez.Mapper;

namespace CtorValidOnly;

public class Src { public int A { get; set; } public string B { get; set; } = string.Empty; }
public readonly struct ReadOnlyPoint { public int A { get; } public string B { get; } public ReadOnlyPoint(int a, string b) { A = a; B = b; } }
public struct ExplicitParamlessStruct { public int A { get; set; } public string B { get; set; } public ExplicitParamlessStruct() { A = 0; B = string.Empty; } }
public class SetsRequiredTarget { public int A { get; } public required string B { get; set; } [SetsRequiredMembers] public SetsRequiredTarget(int a, string b) { A = a; B = b; } }

[Mapper(StrictMapping = false)]
public partial class ConstructionMatrixMapper
{
    public partial ReadOnlyPoint MapReadOnlyStruct(Src s);
    public partial ExplicitParamlessStruct MapParamlessStruct(Src s);
    public partial SetsRequiredTarget MapSetsRequired(Src s);

    [MapValue(""b"", ""\""FIXED\"""")]
    public partial ReadOnlyPoint MapWithMapValueParam(Src s);
}
";
        var (validDiags, _) = GeneratorTestHelper.EmitAndExecute(validSource, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("CtorValidOnly.ConstructionMatrixMapper")!)!;
            var srcType = assembly.GetType("CtorValidOnly.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("A")!.SetValue(src, 42);
            srcType.GetProperty("B")!.SetValue(src, "Hello");

            var p1 = mapper.GetType().GetMethod("MapReadOnlyStruct")!.Invoke(mapper, new[] { src })!;
            p1.GetType().GetProperty("A")!.GetValue(p1).Should().Be(42);
            p1.GetType().GetProperty("B")!.GetValue(p1).Should().Be("Hello");

            var p2 = mapper.GetType().GetMethod("MapParamlessStruct")!.Invoke(mapper, new[] { src })!;
            p2.GetType().GetProperty("A")!.GetValue(p2).Should().Be(42);

            var p3 = mapper.GetType().GetMethod("MapSetsRequired")!.Invoke(mapper, new[] { src })!;
            p3.GetType().GetProperty("B")!.GetValue(p3).Should().Be("Hello");

            var p4 = mapper.GetType().GetMethod("MapWithMapValueParam")!.Invoke(mapper, new[] { src })!;
            p4.GetType().GetProperty("B")!.GetValue(p4).Should().Be("FIXED");
        });

        validDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void ParameterMappingResolver_WhenCtorParamMissingIgnoredOrNullableMismatch_ShouldEmitExpectedDiagnostics()
    {
        string source = @"
using EricksonLopez.Mapper;

namespace ParamErrorsMatrix;

public class Sub { public int? X { get; set; } }
public class Src { public int? A { get; set; } public Sub Sub { get; set; } = new(); public int IgnoredSrc { get; set; } }
public class TargetNonNullParam { public int A { get; } public TargetNonNullParam(int a) => A = a; }
public class TargetMissingParam { public int A { get; } public string RequiredCtorArg { get; } public TargetMissingParam(int a, string requiredCtorArg) { A = a; RequiredCtorArg = requiredCtorArg; } }
public class TargetReqField { public int A { get; set; } public required int ReqField; }

[Mapper]
public partial class ParamErrorMapper
{
    public partial TargetNonNullParam MapNullMismatch(Src s);

    [MapIgnore(""requiredCtorArg"")]
    public partial TargetMissingParam MapIgnoredRequiredParam(Src s);

    [MapIgnoreSource(""IgnoredSrc"")]
    public partial TargetNonNullParam MapIgnoredSourceParam(Src s);

    [MapProperty(""Sub.Missing"", ""a"")]
    public partial TargetNonNullParam MapBadDottedCtorParam(Src s);

    public partial TargetReqField MapReqField(Src s);
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diags.Should().Contain(d => d.Id == "ELM004");
        diags.Should().Contain(d => d.Id == "ELM001");
        diags.Should().Contain(d => d.Id == "ELM027");
        diags.Should().Contain(d => d.Id == "ELM028");
    }
}
