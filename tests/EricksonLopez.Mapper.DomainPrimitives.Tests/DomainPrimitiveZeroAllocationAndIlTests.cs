// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.DomainPrimitives.Validation;
using Xunit;

namespace EricksonLopez.Mapper.DomainPrimitives.Tests;

/// <summary>
/// Verifies zero boxing in released IL and zero heap allocations under Tier-1 JIT
/// across all DomainPrimitives converters.
/// </summary>
public sealed class DomainPrimitiveZeroAllocationAndIlTests
{
    private readonly record struct StructOrderId(Guid Value) : IStrongId<StructOrderId, Guid>
    {
        public bool IsDefault => Value == Guid.Empty;
        public static string PrimitiveName => "StructOrderId";
        public static StructOrderId Create() => new(Guid.NewGuid());
        public static StructOrderId Empty => new(Guid.Empty);
        public static StructOrderId Create(Guid value) => new(value);
        public static bool TryCreate(Guid value, out StructOrderId result, out PrimitiveError validationError)
        {
            result = new StructOrderId(value);
            validationError = default;
            return true;
        }

        public int CompareTo(StructOrderId other) => Value.CompareTo(other.Value);
    }

    public static TheoryData<Type> ConverterTypes =>
    [
        typeof(DomainPrimitiveToValueConverter<,>),
        typeof(StrongIdToValueConverter<,>),
        typeof(ValueToDomainPrimitiveConverter<,>),
        typeof(ValueToStrongIdConverter<,>),
        typeof(DomainPrimitiveToValueConverter<StructOrderId, Guid>),
        typeof(StrongIdToValueConverter<StructOrderId, Guid>),
        typeof(ValueToDomainPrimitiveConverter<Guid, StructOrderId>),
        typeof(ValueToStrongIdConverter<Guid, StructOrderId>)
    ];

    [Theory]
    [MemberData(nameof(ConverterTypes))]
    public void ConverterConvertMethod_WhenInspectingIL_ShouldContainZeroBoxInstructions(Type converterType)
    {
        var convertMethod = converterType.GetMethod("Convert", BindingFlags.Public | BindingFlags.Instance);
        convertMethod.Should().NotBeNull();

        var ilBytes = convertMethod!.GetMethodBody()?.GetILAsByteArray();
        ilBytes.Should().NotBeNull();

        var opcodes = ReadOpCodes(ilBytes!);
        opcodes.Should().NotContain(OpCodes.Box, $"method {converterType.Name}.Convert must not emit IL box instructions");
    }

    [Fact]
    public void StructStrongIdRoundTrip_AfterWarmup_ShouldAllocateZeroBytesInTier1Jit()
    {
        var toStrongId = new ValueToStrongIdConverter<Guid, StructOrderId>();
        var toValue = new StrongIdToValueConverter<StructOrderId, Guid>();
        var toDomainPrimitive = new ValueToDomainPrimitiveConverter<Guid, StructOrderId>();
        var fromDomainPrimitive = new DomainPrimitiveToValueConverter<StructOrderId, Guid>();
        var input = Guid.NewGuid();

        // Warmup >= 50 iterations to ensure Tier-1 JIT compilation without allocations
        for (var i = 0; i < 100; i++)
        {
            _ = ExecuteStrongIdRoundTrip(toStrongId, toValue, input);
            _ = ExecuteDomainPrimitiveRoundTrip(toDomainPrimitive, fromDomainPrimitive, input);
            _ = ExecuteInterfaceRoundTrip(toStrongId, toValue, input);
        }

        var strongIdBefore = GC.GetAllocatedBytesForCurrentThread();
        var strongIdOutput = ExecuteStrongIdRoundTrip(toStrongId, toValue, input);
        var strongIdAfter = GC.GetAllocatedBytesForCurrentThread();

        var primitiveBefore = GC.GetAllocatedBytesForCurrentThread();
        var primitiveOutput = ExecuteDomainPrimitiveRoundTrip(toDomainPrimitive, fromDomainPrimitive, input);
        var primitiveAfter = GC.GetAllocatedBytesForCurrentThread();

        var interfaceBefore = GC.GetAllocatedBytesForCurrentThread();
        var interfaceOutput = ExecuteInterfaceRoundTrip(toStrongId, toValue, input);
        var interfaceAfter = GC.GetAllocatedBytesForCurrentThread();

        strongIdOutput.Should().Be(input);
        primitiveOutput.Should().Be(input);
        interfaceOutput.Should().Be(input);

        (strongIdAfter - strongIdBefore).Should().Be(0);
        (primitiveAfter - primitiveBefore).Should().Be(0);
        (interfaceAfter - interfaceBefore).Should().Be(0);
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static Guid ExecuteStrongIdRoundTrip(
        ValueToStrongIdConverter<Guid, StructOrderId> toStrongId,
        StrongIdToValueConverter<StructOrderId, Guid> toValue,
        Guid input)
    {
        Guid acc = Guid.Empty;
        for (var i = 0; i < 100; i++)
        {
            var id = toStrongId.Convert(input);
            acc = toValue.Convert(id);
        }

        return acc;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static Guid ExecuteDomainPrimitiveRoundTrip(
        ValueToDomainPrimitiveConverter<Guid, StructOrderId> toDomainPrimitive,
        DomainPrimitiveToValueConverter<StructOrderId, Guid> fromDomainPrimitive,
        Guid input)
    {
        Guid acc = Guid.Empty;
        for (var i = 0; i < 100; i++)
        {
            var id = toDomainPrimitive.Convert(input);
            acc = fromDomainPrimitive.Convert(id);
        }

        return acc;
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.AggressiveOptimization)]
    private static Guid ExecuteInterfaceRoundTrip(
        IConverter<Guid, StructOrderId> toStrongId,
        IConverter<StructOrderId, Guid> toValue,
        Guid input)
    {
        Guid acc = Guid.Empty;
        for (var i = 0; i < 100; i++)
        {
            var id = toStrongId.Convert(input);
            acc = toValue.Convert(id);
        }

        return acc;
    }

    private static List<OpCode> ReadOpCodes(byte[] il)
    {
        var (singleByte, twoByte) = OpCodeLookup.Value;
        var result = new List<OpCode>();
        var index = 0;

        while (index < il.Length)
        {
            OpCode op;
            var b = il[index++];
            if (b == 0xFE)
            {
                var b2 = il[index++];
                op = twoByte[b2];
            }
            else
            {
                op = singleByte[b];
            }

            result.Add(op);

            index += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineI
                    or OperandType.InlineMethod or OperandType.InlineSig or OperandType.InlineString
                    or OperandType.InlineTok or OperandType.InlineType or OperandType.ShortInlineR => 4,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (BitConverter.ToInt32(il, index) * 4),
                _ => throw new InvalidOperationException($"Unsupported IL operand type: {op.OperandType}")
            };
        }

        return result;
    }

    private static readonly Lazy<(OpCode[] SingleByte, OpCode[] TwoByte)> OpCodeLookup = new(BuildOpCodeLookup);

    private static (OpCode[] SingleByte, OpCode[] TwoByte) BuildOpCodeLookup()
    {
        var singleByte = new OpCode[256];
        var twoByte = new OpCode[256];

        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is not OpCode op)
            {
                continue;
            }

            var value = unchecked((ushort)op.Value);
            if (value < 0x100)
            {
                singleByte[value] = op;
            }
            else if ((value & 0xFF00) == 0xFE00)
            {
                twoByte[value & 0xFF] = op;
            }
        }

        return (singleByte, twoByte);
    }
}
