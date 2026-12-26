// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using AwesomeAssertions;
using Mapster;
using Xunit;

namespace EricksonLopez.Mapper.Mapster.Tests;

/// <summary>
/// Contains unit tests verifying the Mapster adapter converter and fluent configuration extensions.
/// Adheres strictly to ADR-021 (UnitOfWork_StateUnderTest_ExpectedBehavior).
/// </summary>
public sealed class MapsterConverterTests
{
    public sealed record SourceDto(int Id, string Name, decimal Price);
    public sealed record DestViewModel(int Id, string FullName, decimal Price);

    public readonly record struct StructSource(int X, int Y);
    public readonly record struct StructDest(int X, int Y);

    [Fact]
    public void Constructor_WhenInspected_ShouldNotExposeParameterlessConstructor()
    {
        // Arrange & Act
        var parameterlessCtor = typeof(MapsterConverter<SourceDto, DestViewModel>)
            .GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);

        // Assert
        parameterlessCtor.Should().BeNull("MapsterConverter must require an explicit TypeAdapterConfig to prevent GlobalSettings corruption");
    }

    [Fact]
    public void Constructor_WhenNullConfigProvided_ShouldThrowArgumentNullException()
    {
        // Arrange, Act & Assert
        var act = () => new MapsterConverter<SourceDto, DestViewModel>(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("config");
    }

    [Fact]
    public void Convert_WhenDefaultConfigProvided_ShouldMapProperties()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        var converter = new MapsterConverter<SourceDto, DestViewModel>(config);
        var source = new SourceDto(42, "Item-A", 19.99m);

        // Act
        var result = converter.Convert(source);

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(42);
        result.Price.Should().Be(19.99m);
    }

    [Fact]
    public void Convert_WhenCustomConfigProvided_ShouldMapConfiguredProperties()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        config.NewConfig<SourceDto, DestViewModel>()
            .Map(dest => dest.FullName, src => "Transformed: " + src.Name);

        var converter = new MapsterConverter<SourceDto, DestViewModel>(config);
        var source = new SourceDto(100, "Keyboard", 49.99m);

        // Act
        var result = converter.Convert(source);

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(100);
        result.FullName.Should().Be("Transformed: Keyboard");
    }

    [Fact]
    public void Convert_WhenNullSourceProvided_ShouldThrowArgumentNullException()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        var converter = new MapsterConverter<SourceDto, DestViewModel>(config);

        // Act & Assert
        var act = () => converter.Convert(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("source");
    }

    [Fact]
    public void Convert_WhenNullSourceAndCustomMappingConfigured_ShouldThrowWithoutInvokingMapsterEngine()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        config.NewConfig<SourceDto, DestViewModel>()
            .MapWith(_ => ThrowIfInvoked());

        var converter = new MapsterConverter<SourceDto, DestViewModel>(config);

        // Act & Assert
        var act = () => converter.Convert(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("source");
    }

    private static DestViewModel ThrowIfInvoked() => throw new InvalidOperationException("Mapster engine should not have been invoked.");

    [Fact]
    public void Convert_WhenNullableValueTypeIsNull_ShouldThrowArgumentNullException()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        var converter = new MapsterConverter<int?, int?>(config);

        // Act & Assert
        var act = () => converter.Convert(null);
        act.Should().Throw<ArgumentNullException>().WithParameterName("source");
    }

    [Fact]
    public void Convert_WhenNullableValueTypeHasValue_ShouldMapSuccessfully()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        var converter = new MapsterConverter<int?, int?>(config);

        // Act
        var zeroResult = converter.Convert(0);
        var valueResult = converter.Convert(42);

        // Assert
        zeroResult.Should().Be(0);
        valueResult.Should().Be(42);
    }

    [Fact]
    public void Convert_WhenStructSourceProvided_ShouldMapAndContainZeroBoxOpcodesInIL()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        config.NewConfig<StructSource, StructDest>()
            .MapWith(src => new StructDest(src.X, src.Y));
        var converter = new MapsterConverter<StructSource, StructDest>(config);
        var source = new StructSource(10, 25);

        // Warmup for Tier-1 JIT allocation check
        for (var i = 0; i < 1000; i++)
        {
            _ = converter.Convert(source);
        }

        // Act
        var beforeAlloc = GC.GetAllocatedBytesForCurrentThread();
        var result = converter.Convert(source);
        var afterAlloc = GC.GetAllocatedBytesForCurrentThread();

        var convertMethod = typeof(MapsterConverter<StructSource, StructDest>).GetMethod(nameof(MapsterConverter<StructSource, StructDest>.Convert));
        var openConvertMethod = typeof(MapsterConverter<,>).GetMethod(nameof(MapsterConverter<StructSource, StructDest>.Convert));

        // Assert
        result.Should().Be(new StructDest(10, 25));
        (afterAlloc - beforeAlloc).Should().Be(0, "struct conversion must not allocate on the managed heap");
        convertMethod.Should().NotBeNull();
        openConvertMethod.Should().NotBeNull();
        ContainsBoxOpcode(convertMethod!).Should().BeFalse("Convert must not emit box opcodes for struct sources");
        ContainsBoxOpcode(openConvertMethod!).Should().BeFalse("Generic Convert IL must not contain box !0");
    }

    [Fact]
    public void Convert_WhenCustomConfigWithFailingMapping_ShouldPropagateException()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        config.NewConfig<SourceDto, DestViewModel>()
            .Map(dest => dest.FullName, src => ThrowingHelper(src.Name));

        var converter = new MapsterConverter<SourceDto, DestViewModel>(config);
        var source = new SourceDto(1, "Test", 10m);

        // Act & Assert
        var act = () => converter.Convert(source);
        act.Should().Throw<InvalidOperationException>().WithMessage("Mapster mapping failed internally");
    }

    private static string ThrowingHelper(string _) => throw new InvalidOperationException("Mapster mapping failed internally");

    [Fact]
    public void UseConverter_WhenConfigIsNull_ShouldThrowArgumentNullException()
    {
        // Arrange
        TypeAdapterConfig config = null!;
        var customConverter = new CustomUpperConverter();

        // Act & Assert
        var act = () => config.UseConverter(customConverter);
        act.Should().Throw<ArgumentNullException>().WithParameterName("config");
    }

    [Fact]
    public void UseConverter_WhenConverterIsNull_ShouldThrowArgumentNullException()
    {
        // Arrange
        var config = new TypeAdapterConfig();

        // Act & Assert
        var act = () => config.UseConverter<SourceDto, DestViewModel>(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("converter");
    }

    [Fact]
    public void UseConverter_WhenConfiguredOnMapster_ShouldAdaptSourceSuccessfully()
    {
        // Arrange
        var customConverter = new CustomUpperConverter();
        var config = new TypeAdapterConfig();
        config.UseConverter(customConverter);

        var source = new SourceDto(1, "abc", 10m);

        // Act
        var result = source.Adapt<DestViewModel>(config);

        // Assert
        result.FullName.Should().Be("ABC");
        result.Id.Should().Be(1);
        result.Price.Should().Be(10m);
    }

    [Fact]
    public void UseConverter_WhenPriorHooksConfigured_ShouldPreserveAfterMappingAndMapRuleSettings()
    {
        // Arrange
        var config = new TypeAdapterConfig();
        config.NewConfig<SourceDto, DestViewModel>()
            .Map(dest => dest.FullName, src => "PRIOR_MAP")
            .AfterMapping((src, dest) => { });

        // Act
        config.UseConverter(new CustomUpperConverter());
        var result = new SourceDto(7, "hello", 99m).Adapt<DestViewModel>(config);
        var ruleSettings = config.ForType<SourceDto, DestViewModel>().Settings;

        // Assert
        result.FullName.Should().Be("HELLO");
        ruleSettings.AfterMappingFactories.Should().HaveCount(1, "ForType must preserve prior AfterMapping hooks instead of wiping them via NewConfig");
        ruleSettings.Resolvers.Should().HaveCount(1, "ForType must preserve prior Map resolver metadata instead of wiping it via NewConfig");
    }

    [Fact]
    public void UseConverter_WhenConfiguredOnMapsterAndConverterThrows_ShouldPropagateException()
    {
        // Arrange
        var failingConverter = new FailingConverter();
        var config = new TypeAdapterConfig();
        config.UseConverter(failingConverter);

        var source = new SourceDto(1, "abc", 10m);

        // Act & Assert
        var act = () => source.Adapt<DestViewModel>(config);
        act.Should().Throw<InvalidOperationException>().WithMessage("Custom converter error");
    }

    [Fact]
    public void UseConverter_WhenInvoked_ShouldReturnSameConfigInstanceForChaining()
    {
        // Arrange
        var customConverter = new CustomUpperConverter();
        var config = new TypeAdapterConfig();

        // Act
        var returnedConfig = config.UseConverter(customConverter);

        // Assert
        returnedConfig.Should().BeSameAs(config);
    }

    [Fact]
    public async Task Convert_WhenMultipleConfigsExecutedConcurrently_ShouldMaintainTenantIsolation()
    {
        // Arrange
        const int tenantCount = 4;
        const int workerCount = 16;
        const int iterationsPerWorker = 200;

        var converters = new MapsterConverter<SourceDto, DestViewModel>[tenantCount];
        for (var t = 0; t < tenantCount; t++)
        {
            var tenantPrefix = $"T{t}:";
            var config = new TypeAdapterConfig();
            config.NewConfig<SourceDto, DestViewModel>()
                .Map(dest => dest.FullName, src => tenantPrefix + src.Name);
            converters[t] = new MapsterConverter<SourceDto, DestViewModel>(config);
        }

        var errors = new ConcurrentQueue<string>();
        var tasks = new List<Task>(workerCount);

        // Act
        for (var w = 0; w < workerCount; w++)
        {
            var tenantId = w % tenantCount;
            var converter = converters[tenantId];
            var expectedPrefix = $"T{tenantId}:";

            tasks.Add(Task.Run(() =>
            {
                for (var i = 0; i < iterationsPerWorker; i++)
                {
                    var src = new SourceDto(i, $"Item{i}", i);
                    var dst = converter.Convert(src);
                    var expected = expectedPrefix + src.Name;
                    if (dst.FullName != expected || dst.Id != i)
                    {
                        errors.Enqueue($"Tenant {tenantId} expected '{expected}', got '{dst.FullName}'");
                    }
                }
            }));
        }

        await Task.WhenAll(tasks);

        // Assert
        errors.Should().BeEmpty();
    }

    [Fact]
    public void AotAttributes_WhenMapsterConverterConstructorsInspected_ShouldHaveAotWarningAttributes()
    {
        var type = typeof(MapsterConverter<SourceDto, DestViewModel>);
        var ctors = type.GetConstructors();

        ctors.Should().HaveCount(1);
        foreach (var ctor in ctors)
        {
            var unreferencedAttr = ctor.GetCustomAttributes(typeof(RequiresUnreferencedCodeAttribute), false);
            unreferencedAttr.Should().NotBeEmpty("because MapsterConverter constructors must warn trimming/AOT users");

            var dynamicAttr = ctor.GetCustomAttributes(typeof(RequiresDynamicCodeAttribute), false);
            dynamicAttr.Should().NotBeEmpty("because MapsterConverter constructors must warn dynamic code users");
        }
    }

    [Fact]
    public void AotAttributes_WhenUseConverterMethodInspected_ShouldHaveAotWarningAttributes()
    {
        var method = typeof(MapsterMapperExtensions).GetMethod(nameof(MapsterMapperExtensions.UseConverter));
        method.Should().NotBeNull();

        var unreferencedAttr = method!.GetCustomAttributes(typeof(RequiresUnreferencedCodeAttribute), false);
        unreferencedAttr.Should().NotBeEmpty("because UseConverter must warn trimming/AOT users");

        var dynamicAttr = method.GetCustomAttributes(typeof(RequiresDynamicCodeAttribute), false);
        dynamicAttr.Should().NotBeEmpty("because UseConverter must warn dynamic code users");
    }

    private static bool ContainsBoxOpcode(MethodInfo method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray()
            ?? throw new InvalidOperationException("Method body IL unavailable.");

        var singleByteOpCodes = new OpCode[256];
        var multiByteOpCodes = new OpCode[256];
        foreach (var field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (field.GetValue(null) is not OpCode opCode)
            {
                continue;
            }

            var value = unchecked((ushort)opCode.Value);
            if (value < 0x100)
            {
                singleByteOpCodes[value] = opCode;
            }
            else if ((value & 0xFF00) == 0xFE00)
            {
                multiByteOpCodes[value & 0xFF] = opCode;
            }
        }

        var index = 0;
        while (index < il.Length)
        {
            OpCode op;
            var code = il[index++];
            if (code == 0xFE)
            {
                op = multiByteOpCodes[il[index++]];
            }
            else
            {
                op = singleByteOpCodes[code];
            }

            if (op == OpCodes.Box)
            {
                return true;
            }

            index += op.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI or OperandType.InlineBrTarget or OperandType.InlineField or OperandType.InlineMethod
                    or OperandType.InlineSig or OperandType.InlineString or OperandType.InlineTok or OperandType.InlineType
                    or OperandType.ShortInlineR => 4,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (BitConverter.ToInt32(il, index) * 4),
                _ => throw new NotSupportedException($"Unsupported operand type: {op.OperandType}")
            };
        }

        return false;
    }

    private sealed class CustomUpperConverter : IConverter<SourceDto, DestViewModel>
    {
        public DestViewModel Convert(SourceDto source)
            => new(source.Id, source.Name.ToUpperInvariant(), source.Price);
    }

    private sealed class FailingConverter : IConverter<SourceDto, DestViewModel>
    {
        public DestViewModel Convert(SourceDto source)
            => throw new InvalidOperationException("Custom converter error");
    }
}
