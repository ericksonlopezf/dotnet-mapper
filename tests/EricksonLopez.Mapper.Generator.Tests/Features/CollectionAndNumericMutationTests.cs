// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Features;

public class CollectionAndNumericMutationTests
{
    [Fact]
    public void DictionaryMapping_WhenAllDictionaryInterfacesAndImmutableVariantsUsed_ShouldPreserveComparersAndNullSafety()
    {
        string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace DictMatrixTest;

public class DictSrc
{
    public Dictionary<string, int> ToImm { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> ToIImm { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> ToFrozen { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public IDictionary<string, int> FromIDict { get; set; } = new Dictionary<string, int>();
    public IReadOnlyDictionary<string, int> FromIReadOnly { get; set; } = new Dictionary<string, int>();
    public ReadOnlyDictionary<string, int> FromReadOnlyDict { get; set; } = new ReadOnlyDictionary<string, int>(new Dictionary<string, int>());
    public ImmutableDictionary<string, int> SameImm { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenDictionary<string, int> SameFrozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public Dictionary<string, int> NullableSrcToImm { get; set; } = new();
    public Dictionary<string, int> NullableSrcToFrozen { get; set; } = new();
    public Dictionary<string, int> NullableSrcToDict { get; set; } = new();
    public Dictionary<string, int>? NullableToNullableFrozen { get; set; }
    public Dictionary<string, int> NonNullToNullableFrozen { get; set; } = new();
}

public class DictDst
{
    public ImmutableDictionary<string, long> ToImm { get; set; } = ImmutableDictionary<string, long>.Empty;
    public IImmutableDictionary<string, int> ToIImm { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenDictionary<string, long> ToFrozen { get; set; } = FrozenDictionary<string, long>.Empty;
    public IDictionary<string, long> FromIDict { get; set; } = new Dictionary<string, long>();
    public IReadOnlyDictionary<string, long> FromIReadOnly { get; set; } = new Dictionary<string, long>();
    public Dictionary<string, long> FromReadOnlyDict { get; set; } = new Dictionary<string, long>();
    public ImmutableDictionary<string, int> SameImm { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenDictionary<string, int> SameFrozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public ImmutableDictionary<string, int> NullableSrcToImm { get; set; } = ImmutableDictionary<string, int>.Empty;
    public FrozenDictionary<string, int> NullableSrcToFrozen { get; set; } = FrozenDictionary<string, int>.Empty;
    public Dictionary<string, int> NullableSrcToDict { get; set; } = new Dictionary<string, int>();
    public FrozenDictionary<string, int>? NullableToNullableFrozen { get; set; }
    public FrozenDictionary<string, int>? NonNullToNullableFrozen { get; set; }
}

[Mapper]
public partial class DictMatrixMapper
{
    public partial DictDst Map(DictSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("DictMatrixTest.DictMatrixMapper")!)!;
            var mapMethod = mapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("DictMatrixTest.DictSrc")!;

            var srcPop = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("ToImm")!.SetValue(srcPop, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Abc"] = 10 });
            srcType.GetProperty("ToIImm")!.SetValue(srcPop, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Def"] = 20 });
            srcType.GetProperty("ToFrozen")!.SetValue(srcPop, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Ghi"] = 30 });
            srcType.GetProperty("FromIDict")!.SetValue(srcPop, new Dictionary<string, int> { ["k1"] = 1 });
            srcType.GetProperty("FromIReadOnly")!.SetValue(srcPop, new Dictionary<string, int> { ["k2"] = 2 });
            srcType.GetProperty("FromReadOnlyDict")!.SetValue(srcPop, new ReadOnlyDictionary<string, int>(new Dictionary<string, int> { ["k3"] = 3 }));
            srcType.GetProperty("SameImm")!.SetValue(srcPop, ImmutableDictionary<string, int>.Empty.Add("s1", 5));
            srcType.GetProperty("SameFrozen")!.SetValue(srcPop, new Dictionary<string, int> { ["f1"] = 6 }.ToFrozenDictionary());
            srcType.GetProperty("NullableSrcToImm")!.SetValue(srcPop, null);
            srcType.GetProperty("NullableSrcToFrozen")!.SetValue(srcPop, null);
            srcType.GetProperty("NullableSrcToDict")!.SetValue(srcPop, null);
            srcType.GetProperty("NonNullToNullableFrozen")!.SetValue(srcPop, new Dictionary<string, int> { ["nf"] = 9 });

            var dstPop = mapMethod.Invoke(mapper, new[] { srcPop })!;
            var toImm = (ImmutableDictionary<string, long>)dstPop.GetType().GetProperty("ToImm")!.GetValue(dstPop)!;
            toImm["ABC"].Should().Be(10L);
            var toIImm = (IImmutableDictionary<string, int>)dstPop.GetType().GetProperty("ToIImm")!.GetValue(dstPop)!;
            toIImm["DEF"].Should().Be(20);
            var toFrozen = (FrozenDictionary<string, long>)dstPop.GetType().GetProperty("ToFrozen")!.GetValue(dstPop)!;
            toFrozen["GHI"].Should().Be(30L);
            ((IDictionary<string, long>)dstPop.GetType().GetProperty("FromIDict")!.GetValue(dstPop)!)["k1"].Should().Be(1L);
            ((IReadOnlyDictionary<string, long>)dstPop.GetType().GetProperty("FromIReadOnly")!.GetValue(dstPop)!)["k2"].Should().Be(2L);
            ((Dictionary<string, long>)dstPop.GetType().GetProperty("FromReadOnlyDict")!.GetValue(dstPop)!)["k3"].Should().Be(3L);
            ((ImmutableDictionary<string, int>)dstPop.GetType().GetProperty("NullableSrcToImm")!.GetValue(dstPop)!).Should().BeEmpty();
            ((FrozenDictionary<string, int>)dstPop.GetType().GetProperty("NullableSrcToFrozen")!.GetValue(dstPop)!).Should().BeEmpty();
            ((Dictionary<string, int>)dstPop.GetType().GetProperty("NullableSrcToDict")!.GetValue(dstPop)!).Should().BeEmpty();
            ((FrozenDictionary<string, int>?)dstPop.GetType().GetProperty("NonNullToNullableFrozen")!.GetValue(dstPop)!)!["nf"].Should().Be(9);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void EnumerableMapping_WhenAllCollectionInterfacesAndSpansUsed_ShouldMapAndPreserveComparers()
    {
        string source = @"
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace EnumerableMatrixTest;

public class ColSrc
{
    public HashSet<string> ToImmSet { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> ToFrozenSet { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public IEnumerable<int> UncountedToList { get; set; } = GetUncounted();
    public IEnumerable<int> UncountedToReadOnlyCol { get; set; } = GetUncounted();
    public IEnumerable<int> UncountedToImmArray { get; set; } = GetUncounted();
    public List<int> CountedToReadOnlyCol { get; set; } = new() { 7, 8 };
    public List<int> ToIImmList { get; set; } = new() { 1, 2 };
    public List<string> ToIImmSet { get; set; } = new() { ""x"", ""y"" };
    public ImmutableArray<int>? NullableImmArrToNullableList { get; set; }
    public ImmutableArray<int> NullableImmArrToList { get; set; } = ImmutableArray<int>.Empty;
    public ImmutableArray<int> SameImmArrToNullable { get; set; } = ImmutableArray.Create(4, 5);
    public ImmutableList<string> SameImmList { get; set; } = ImmutableList.Create(""a"");
    public ImmutableHashSet<int> SameImmHash { get; set; } = ImmutableHashSet.Create(9);
    public FrozenSet<string> SameFrozen { get; set; } = new[] { ""f"" }.ToFrozenSet();
    public int[][] NullableJagged { get; set; } = Array.Empty<int[]>();
    public Span<int> SpanProp => new int[] { 11, 22 };

    private static IEnumerable<int> GetUncounted()
    {
        yield return 10;
        yield return 20;
    }
}

public class ColDst
{
    public ImmutableHashSet<string> ToImmSet { get; set; } = ImmutableHashSet<string>.Empty;
    public FrozenSet<string> ToFrozenSet { get; set; } = FrozenSet<string>.Empty;
    public List<long> UncountedToList { get; set; } = new();
    public ReadOnlyCollection<long> UncountedToReadOnlyCol { get; set; } = new(Array.Empty<long>());
    public ImmutableArray<long> UncountedToImmArray { get; set; } = ImmutableArray<long>.Empty;
    public ReadOnlyCollection<long> CountedToReadOnlyCol { get; set; } = new(Array.Empty<long>());
    public IImmutableList<long> ToIImmList { get; set; } = ImmutableList<long>.Empty;
    public IImmutableSet<string> ToIImmSet { get; set; } = ImmutableHashSet<string>.Empty;
    public List<int>? NullableImmArrToNullableList { get; set; }
    public List<int> NullableImmArrToList { get; set; } = new();
    public ImmutableArray<int>? SameImmArrToNullable { get; set; }
    public ImmutableList<string> SameImmList { get; set; } = ImmutableList<string>.Empty;
    public ImmutableHashSet<int> SameImmHash { get; set; } = ImmutableHashSet<int>.Empty;
    public FrozenSet<string> SameFrozen { get; set; } = FrozenSet<string>.Empty;
    public long[][] NullableJagged { get; set; } = Array.Empty<long[]>();
    public HashSet<long> SpanProp { get; set; } = new();
}

[Mapper]
public partial class EnumerableMatrixMapper
{
    public partial ColDst Map(ColSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("EnumerableMatrixTest.EnumerableMatrixMapper")!)!;
            var mapMethod = mapper.GetType().GetMethod("Map")!;
            var srcType = assembly.GetType("EnumerableMatrixTest.ColSrc")!;

            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("ToImmSet")!.SetValue(src, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Alpha" });
            srcType.GetProperty("ToFrozenSet")!.SetValue(src, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Beta" });
            srcType.GetProperty("NullableImmArrToNullableList")!.SetValue(src, null);
            srcType.GetProperty("NullableImmArrToList")!.SetValue(src, default(ImmutableArray<int>));
            srcType.GetProperty("NullableJagged")!.SetValue(src, null);

            var dst = mapMethod.Invoke(mapper, new[] { src })!;
            ((ImmutableHashSet<string>)dst.GetType().GetProperty("ToImmSet")!.GetValue(dst)!).Contains("ALPHA").Should().BeTrue();
            ((FrozenSet<string>)dst.GetType().GetProperty("ToFrozenSet")!.GetValue(dst)!).Contains("BETA").Should().BeTrue();
            ((List<long>)dst.GetType().GetProperty("UncountedToList")!.GetValue(dst)!).Should().Equal(10L, 20L);
            ((ReadOnlyCollection<long>)dst.GetType().GetProperty("UncountedToReadOnlyCol")!.GetValue(dst)!).Should().Equal(10L, 20L);
            ((ImmutableArray<long>)dst.GetType().GetProperty("UncountedToImmArray")!.GetValue(dst)!).Should().Equal(10L, 20L);
            ((ReadOnlyCollection<long>)dst.GetType().GetProperty("CountedToReadOnlyCol")!.GetValue(dst)!).Should().Equal(7L, 8L);
            ((IImmutableList<long>)dst.GetType().GetProperty("ToIImmList")!.GetValue(dst)!).Should().Equal(1L, 2L);
            ((IImmutableSet<string>)dst.GetType().GetProperty("ToIImmSet")!.GetValue(dst)!).Should().Contain(new[] { "x", "y" });
            dst.GetType().GetProperty("NullableImmArrToNullableList")!.GetValue(dst).Should().BeNull();
            ((List<int>)dst.GetType().GetProperty("NullableImmArrToList")!.GetValue(dst)!).Should().BeEmpty();
            ((ImmutableArray<int>?)dst.GetType().GetProperty("SameImmArrToNullable")!.GetValue(dst)!).Value.Should().Equal(4, 5);
            ((long[][])dst.GetType().GetProperty("NullableJagged")!.GetValue(dst)!).Should().BeEmpty();
            ((HashSet<long>)dst.GetType().GetProperty("SpanProp")!.GetValue(dst)!).Should().BeEquivalentTo(new[] { 11L, 22L });

            // Populated NullableImmArrToNullableList & NullableImmArrToList
            srcType.GetProperty("NullableImmArrToNullableList")!.SetValue(src, (ImmutableArray<int>?)ImmutableArray.Create(99));
            srcType.GetProperty("NullableImmArrToList")!.SetValue(src, ImmutableArray.Create(77));
            var dst2 = mapMethod.Invoke(mapper, new[] { src })!;
            ((List<int>)dst2.GetType().GetProperty("NullableImmArrToNullableList")!.GetValue(dst2)!).Should().Equal(99);
            ((List<int>)dst2.GetType().GetProperty("NullableImmArrToList")!.GetValue(dst2)!).Should().Equal(77);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void CollectionNullability_WhenElementsOrDictionaryKeysOrValuesAreNullable_ShouldEmitELM004()
    {
        string source = @"
using System.Collections.Generic;
namespace ColNullMismatch;

public class Src
{
    public List<string?> Items { get; set; } = new();
    public string?[] Arr { get; set; } = System.Array.Empty<string?>();
    public Dictionary<string?, int> DictKey { get; set; } = new();
    public Dictionary<string, string?> DictVal { get; set; } = new();
}

public class Dst
{
    public List<string> Items { get; set; } = new();
    public string[] Arr { get; set; } = System.Array.Empty<string>();
    public Dictionary<string, int> DictKey { get; set; } = new();
    public Dictionary<string, string> DictVal { get; set; } = new();
}

[Mapper(StrictMapping = false)]
public partial class MismatchMapper
{
    public partial Dst Map(Src s);
}
";
        var (diags, _, _) = GeneratorTestHelper.RunGenerator(source, verifyEmittedCodeCompiles: false);
        diags.Where(d => d.Id == "ELM004" && d.Severity == DiagnosticSeverity.Error).Should().HaveCount(4);
    }

    [Fact]
    public void NumericMatrix_WhenHalfInt128UInt128AndNativeIntsConverted_ShouldEmitAndExecute()
    {
        string source = @"
using System;
namespace ExtNumericTest;

public class Src
{
    public Half HToFloat { get; set; }
    public Half HToDouble { get; set; }
    public decimal DecToHalf { get; set; }
    public Int128 I128ToLong { get; set; }
    public UInt128 U128ToUlong { get; set; }
    public nint NintToInt { get; set; }
    public nuint NuintToUint { get; set; }
    public byte ByteToInt128 { get; set; }
    public ulong UlongToUInt128 { get; set; }
    public nint NintToDecimal { get; set; }
    public nuint NuintToUInt128 { get; set; }
}

public class Dst
{
    public float HToFloat { get; set; }
    public double HToDouble { get; set; }
    public Half DecToHalf { get; set; }
    public long I128ToLong { get; set; }
    public ulong U128ToUlong { get; set; }
    public int NintToInt { get; set; }
    public uint NuintToUint { get; set; }
    public Int128 ByteToInt128 { get; set; }
    public UInt128 UlongToUInt128 { get; set; }
    public decimal NintToDecimal { get; set; }
    public UInt128 NuintToUInt128 { get; set; }
}

[Mapper]
public partial class ExtNumericMapper
{
    public partial Dst Map(Src s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("ExtNumericTest.ExtNumericMapper")!)!;
            var srcType = assembly.GetType("ExtNumericTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;

            srcType.GetProperty("HToFloat")!.SetValue(src, (Half)1.5f);
            srcType.GetProperty("HToDouble")!.SetValue(src, (Half)2.5f);
            srcType.GetProperty("DecToHalf")!.SetValue(src, 3.5m);
            srcType.GetProperty("I128ToLong")!.SetValue(src, (Int128)42);
            srcType.GetProperty("U128ToUlong")!.SetValue(src, (UInt128)99);
            srcType.GetProperty("NintToInt")!.SetValue(src, (nint)123);
            srcType.GetProperty("NuintToUint")!.SetValue(src, (nuint)456);
            srcType.GetProperty("ByteToInt128")!.SetValue(src, (byte)7);
            srcType.GetProperty("UlongToUInt128")!.SetValue(src, 88UL);
            srcType.GetProperty("NintToDecimal")!.SetValue(src, (nint)15);
            srcType.GetProperty("NuintToUInt128")!.SetValue(src, (nuint)25);

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            dst.GetType().GetProperty("HToFloat")!.GetValue(dst).Should().Be(1.5f);
            dst.GetType().GetProperty("HToDouble")!.GetValue(dst).Should().Be(2.5d);
            dst.GetType().GetProperty("DecToHalf")!.GetValue(dst).Should().Be((Half)3.5f);
            dst.GetType().GetProperty("I128ToLong")!.GetValue(dst).Should().Be(42L);
            dst.GetType().GetProperty("U128ToUlong")!.GetValue(dst).Should().Be(99UL);
            dst.GetType().GetProperty("NintToInt")!.GetValue(dst).Should().Be(123);
            dst.GetType().GetProperty("NuintToUint")!.GetValue(dst).Should().Be(456u);
            dst.GetType().GetProperty("ByteToInt128")!.GetValue(dst).Should().Be((Int128)7);
            dst.GetType().GetProperty("UlongToUInt128")!.GetValue(dst).Should().Be((UInt128)88);
            dst.GetType().GetProperty("NintToDecimal")!.GetValue(dst).Should().Be(15m);
            dst.GetType().GetProperty("NuintToUInt128")!.GetValue(dst).Should().Be((UInt128)25);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags.Should().Contain(d => d.Id == "ELM025");
        diags.Should().Contain(d => d.Id == "ELM015");
    }

    [Fact]
    public void FlagsEnumsAndUnderlyingTypes_WhenAllUnderlyingTypesAndEdgeCasesMapped_ShouldExecuteCorrectly()
    {
        string source = @"
using System;
namespace FlagsAndUnderlyingTest;

[Flags] public enum SByteFlags : sbyte { None = 0, A = 1, B = 2 }
[Flags] public enum ByteFlags : byte { None = 0, A = 1, B = 2 }
[Flags] public enum ShortFlags : short { None = 0, A = 1, B = 2 }
[Flags] public enum UShortFlags : ushort { None = 0, A = 1, B = 2 }
[Flags] public enum UIntFlags : uint { None = 0, A = 1, B = 2 }
[Flags] public enum LongFlags : long { None = 0, A = 1, B = 2 }
[Flags] public enum ULongFlags : ulong { None = 0, A = 1, B = 2 }
[Flags] public enum ZeroOnlySrc { None = 0 }
[Flags] public enum ZeroOnlyDst { Empty = 0 }
public enum EmptyEnum { }
public enum KeywordEnum { @class = 1, @event = 2 }

public class Src
{
    public SByteFlags Sb { get; set; }
    public ByteFlags By { get; set; }
    public ShortFlags Sh { get; set; }
    public UShortFlags Us { get; set; }
    public UIntFlags Ui { get; set; }
    public LongFlags Lo { get; set; }
    public ULongFlags Ul { get; set; }
    public ZeroOnlySrc Zero { get; set; }
    public ByteFlags FlagsToStr { get; set; }
    public EmptyEnum EmptyToStr { get; set; }
    public KeywordEnum KwToStr { get; set; }
    public KeywordEnum EnumToDec { get; set; }
    public string StrToUlongFlags { get; set; } = ""A, B"";
}

public class Dst
{
    public ByteFlags Sb { get; set; }
    public SByteFlags By { get; set; }
    public UShortFlags Sh { get; set; }
    public ShortFlags Us { get; set; }
    public LongFlags Ui { get; set; }
    public ULongFlags Lo { get; set; }
    public UIntFlags Ul { get; set; }
    public ZeroOnlyDst Zero { get; set; }
    public string FlagsToStr { get; set; } = string.Empty;
    public string EmptyToStr { get; set; } = string.Empty;
    public string KwToStr { get; set; } = string.Empty;
    public decimal EnumToDec { get; set; }
    public ULongFlags StrToUlongFlags { get; set; }
}

[Mapper(StrictMapping = false)]
public partial class FlagsMatrixMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial Dst MapByValue(Src s);

    [EnumMappingStrategy(EnumMappingStrategy.ByName)]
    public partial Dst MapByName(Src s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("FlagsAndUnderlyingTest.FlagsMatrixMapper")!)!;
            var srcType = assembly.GetType("FlagsAndUnderlyingTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;

            srcType.GetProperty("Sb")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.SByteFlags")!, (sbyte)3));
            srcType.GetProperty("By")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.ByteFlags")!, (byte)3));
            srcType.GetProperty("Sh")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.ShortFlags")!, (short)3));
            srcType.GetProperty("Us")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.UShortFlags")!, (ushort)3));
            srcType.GetProperty("Ui")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.UIntFlags")!, 3u));
            srcType.GetProperty("Lo")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.LongFlags")!, 3L));
            srcType.GetProperty("Ul")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.ULongFlags")!, 3UL));
            srcType.GetProperty("FlagsToStr")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.ByteFlags")!, (byte)3));
            srcType.GetProperty("KwToStr")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.KeywordEnum")!, 1));
            srcType.GetProperty("EnumToDec")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.KeywordEnum")!, 2));
            srcType.GetProperty("StrToUlongFlags")!.SetValue(src, "A, B");

            var dstVal = mapper.GetType().GetMethod("MapByValue")!.Invoke(mapper, new[] { src })!;
            dstVal.GetType().GetProperty("FlagsToStr")!.GetValue(dstVal).Should().Be("A, B");
            dstVal.GetType().GetProperty("KwToStr")!.GetValue(dstVal).Should().Be("class");
            dstVal.GetType().GetProperty("EnumToDec")!.GetValue(dstVal).Should().Be(2m);
            ((ulong)(dynamic)dstVal.GetType().GetProperty("StrToUlongFlags")!.GetValue(dstVal)!).Should().Be(3UL);

            var dstName = mapper.GetType().GetMethod("MapByName")!.Invoke(mapper, new[] { src })!;
            ((ulong)(dynamic)dstName.GetType().GetProperty("Ul")!.GetValue(dstName)!).Should().Be(3UL);

            // Zero-only flags with undefined bitmask throws
            srcType.GetProperty("Zero")!.SetValue(src, Enum.ToObject(assembly.GetType("FlagsAndUnderlyingTest.ZeroOnlySrc")!, 1));
            Action badZero = () =>
            {
                try { mapper.GetType().GetMethod("MapByName")!.Invoke(mapper, new[] { src }); }
                catch (System.Reflection.TargetInvocationException tie) when (tie.InnerException != null) { throw tie.InnerException; }
            };
            badZero.Should().Throw<ArgumentOutOfRangeException>();
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        diags.Should().Contain(d => d.Id == "ELM016");
    }

    [Fact]
    public void CodeEmitter_WhenParameterNamesCollideWithInternalLocalsAndKeywords_ShouldEscapeAndAvoidCollisions()
    {
        string source = @"
namespace ParamCollisionTest;

public class Src { public int Id { get; set; } public int @class { get; set; } }
public class Dst { public int Id { get; set; } public int @class { get; set; } }
public class Conv : IConverter<Src, Dst> { public Dst Convert(Src s) => new Dst { Id = s.Id + 1, @class = s.@class }; }

[Mapper]
public partial class CollisionMapper
{
    public partial Dst MapTarget(Src target);
    public partial Dst MapDerived(Src derivedSource);
    public partial Dst MapSrcVal(Src __srcVal);
    public partial Dst MapKeyword(Src @class);

    [UseConverter(typeof(Conv))]
    public partial Dst MapConvParam(Src __converter_1);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("ParamCollisionTest.CollisionMapper")!)!;
            var srcType = assembly.GetType("ParamCollisionTest.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            srcType.GetProperty("Id")!.SetValue(src, 10);
            srcType.GetProperty("class")!.SetValue(src, 20);

            foreach (var name in new[] { "MapTarget", "MapDerived", "MapSrcVal", "MapKeyword" })
            {
                var dst = mapper.GetType().GetMethod(name)!.Invoke(mapper, new[] { src })!;
                dst.GetType().GetProperty("Id")!.GetValue(dst).Should().Be(10);
                dst.GetType().GetProperty("class")!.GetValue(dst).Should().Be(20);
            }

            var convDst = mapper.GetType().GetMethod("MapConvParam")!.Invoke(mapper, new[] { src })!;
            convDst.GetType().GetProperty("Id")!.GetValue(convDst).Should().Be(11);
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }

    [Fact]
    public void ValueObjectAndFallbacks_WhenInnerConversionsAndNullableLiftingCombined_ShouldExecuteCleanly()
    {
        string source = @"
using System;
namespace VoFallbackMatrix;

public interface IEntityId<T> { T Value { get; } }
public interface IStrongId<TSelf, T> { T Value { get; } }

[ValueObject]
public readonly record struct IntCode(int Value);

[ValueObject]
public sealed class FactoryCode
{
    public int Value { get; }
    private FactoryCode(int value) => Value = value;
    public static FactoryCode Create(int value) => new FactoryCode(value);
}

public sealed class StrongGuidId : IStrongId<StrongGuidId, Guid>
{
    public Guid Value { get; }
    public StrongGuidId(Guid value) => Value = value;
}

public class SubSrc { public int X { get; set; } }
public class SubDst { public int X { get; set; } }

public class Src
{
    public long LongToIntCode { get; set; }
    public long LongToFactoryCode { get; set; }
    public long? NullableLongToIntCode { get; set; }
    public long? NullableLongToFactoryCode { get; set; }
    public IntCode? NullableVoToLong { get; set; }
    public IntCode? NullableVoWithFallback { get; set; }
    public StrongGuidId StrongId { get; set; } = new(Guid.Empty);
    public SubSrc? NullableSubWithFallback { get; set; }
    public Guid? NullableGuidWithFallback { get; set; }
}

public class Dst
{
    public IntCode LongToIntCode { get; set; }
    public FactoryCode LongToFactoryCode { get; set; } = null!;
    public IntCode? NullableLongToIntCode { get; set; }
    public FactoryCode? NullableLongToFactoryCode { get; set; }
    public long? NullableVoToLong { get; set; }
    public int NullableVoWithFallback { get; set; }
    public string StrongId { get; set; } = string.Empty;
    public SubDst NullableSubWithFallback { get; set; } = null!;
    public string NullableGuidWithFallback { get; set; } = string.Empty;
}

[Mapper]
public partial class VoMatrixMapper
{
    [MapNullFallback(""NullableVoWithFallback"", ""-1"")]
    [MapNullFallback(""NullableSubWithFallback"", ""new SubDst { X = 99 }"")]
    [MapNullFallback(""NullableGuidWithFallback"", ""\""NONE\"""")]
    public partial Dst Map(Src s);

    public partial SubDst MapSub(SubSrc s);
}
";
        var (diags, _) = GeneratorTestHelper.EmitAndExecute(source, assembly =>
        {
            var mapper = Activator.CreateInstance(assembly.GetType("VoFallbackMatrix.VoMatrixMapper")!)!;
            var srcType = assembly.GetType("VoFallbackMatrix.Src")!;
            var src = Activator.CreateInstance(srcType)!;
            var gid = Guid.NewGuid();
            srcType.GetProperty("LongToIntCode")!.SetValue(src, 10L);
            srcType.GetProperty("LongToFactoryCode")!.SetValue(src, 20L);
            srcType.GetProperty("NullableLongToIntCode")!.SetValue(src, null);
            srcType.GetProperty("NullableLongToFactoryCode")!.SetValue(src, 30L);
            srcType.GetProperty("NullableVoToLong")!.SetValue(src, null);
            srcType.GetProperty("NullableVoWithFallback")!.SetValue(src, null);
            srcType.GetProperty("StrongId")!.SetValue(src, Activator.CreateInstance(assembly.GetType("VoFallbackMatrix.StrongGuidId")!, gid)!);
            srcType.GetProperty("NullableSubWithFallback")!.SetValue(src, null);
            srcType.GetProperty("NullableGuidWithFallback")!.SetValue(src, null);

            var dst = mapper.GetType().GetMethod("Map")!.Invoke(mapper, new[] { src })!;
            var intCodeVal = dst.GetType().GetProperty("LongToIntCode")!.GetValue(dst)!;
            intCodeVal.GetType().GetProperty("Value")!.GetValue(intCodeVal).Should().Be(10);
            var facVal = dst.GetType().GetProperty("LongToFactoryCode")!.GetValue(dst)!;
            facVal.GetType().GetProperty("Value")!.GetValue(facVal).Should().Be(20);
            dst.GetType().GetProperty("NullableLongToIntCode")!.GetValue(dst).Should().BeNull();
            var nullFac = dst.GetType().GetProperty("NullableLongToFactoryCode")!.GetValue(dst)!;
            nullFac.GetType().GetProperty("Value")!.GetValue(nullFac).Should().Be(30);
            dst.GetType().GetProperty("NullableVoToLong")!.GetValue(dst).Should().BeNull();
            dst.GetType().GetProperty("NullableVoWithFallback")!.GetValue(dst).Should().Be(-1);
            dst.GetType().GetProperty("StrongId")!.GetValue(dst).Should().Be(gid.ToString());
            var subDst = dst.GetType().GetProperty("NullableSubWithFallback")!.GetValue(dst)!;
            subDst.GetType().GetProperty("X")!.GetValue(subDst).Should().Be(99);
            dst.GetType().GetProperty("NullableGuidWithFallback")!.GetValue(dst).Should().Be("NONE");
        });

        diags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }
}
