// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

[Trait("Category", "FastAst")]
public sealed class GeneratorDeployment95GateMutationTests
{
    [Fact]
    public void DiagnosticDescriptors_AllStaticFields_HaveExpectedIdNonEmptyTitleMessageCategoryAndHelpLinkUri()
    {
        var fields = typeof(DiagnosticDescriptors)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(DiagnosticDescriptor))
            .ToList();

        fields.Should().HaveCount(21);

        foreach (var field in fields)
        {
            var descriptor = (DiagnosticDescriptor)field.GetValue(null)!;
            descriptor.Id.Should().StartWith("ELM");
            descriptor.Title.ToString().Should().NotBeNullOrWhiteSpace();
            descriptor.MessageFormat.ToString().Should().NotBeNullOrWhiteSpace();
            descriptor.Category.Should().Be("EricksonLopez.Mapper");
            descriptor.IsEnabledByDefault.Should().BeTrue();
            descriptor.HelpLinkUri.Should().Be(
                $"https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/{descriptor.Id.ToLowerInvariant()}.md");
        }
    }

    [Fact]
    public void CodeEmitter_EscapeIdentifierInterfaceXmlDocsAndNullableLifting_KillMutants()
    {
        CodeEmitter.EscapeIdentifier("").Should().Be("_");
        CodeEmitter.EscapeIdentifier("   ").Should().Be("_");
        CodeEmitter.EscapeIdentifier("123abc").Should().Be("_123abc");
        CodeEmitter.EscapeIdentifier("a-b.9x").Should().Be("a_b._9x");
        CodeEmitter.EscapeIdentifier(".").Should().Be("@_.@_");
        CodeEmitter.EscapeIdentifier("class.namespace").Should().Be("@class.@namespace");

        var srcType = new TypeReference("global::Demo.Src", IsValueType: true, IsNullable: true);
        var dstType = new TypeReference("global::Demo.Dst", IsValueType: false, IsNullable: false);

        var methodDefaultParam = new MethodMapping(
            MethodName: "MapEmptyParam",
            SourceType: new TypeReference("global::Demo.RefSrc", IsValueType: false, IsNullable: false),
            TargetType: dstType,
            Construction: new ConstructionStrategy.ObjectInitializer(),
            Members: new[]
            {
                new MemberMapping(
                    SourceName: "Raw",
                    TargetName: "Code",
                    Strategy: new ConversionStrategy.BuiltinConversion(
                        ExpressionTemplate: "({0}) switch { var _k{1} => _k{1}.ToString() }",
                        IsSourceNullable: true,
                        IsTargetNullable: true,
                        TargetNullableType: "int?",
                        TargetIsValueType: true),
                    Fallback: null,
                    IsSourceNullable: true,
                    IsTargetNullable: true),
                new MemberMapping(
                    SourceName: "Opt",
                    TargetName: "WithFallback",
                    Strategy: new ConversionStrategy.BuiltinConversion(
                        ExpressionTemplate: "{0}.Trim()",
                        IsSourceNullable: true,
                        IsTargetNullable: false),
                    Fallback: "\"DEF\"",
                    IsSourceNullable: true,
                    IsTargetNullable: false)
            }.AsEquatableArray(),
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            Accessibility: "public",
            ParameterName: "");

        var methodCollisionTarget = new MethodMapping(
            MethodName: "MapTargetParam",
            SourceType: srcType,
            TargetType: new TypeReference("global::Demo.Dst", IsValueType: false, IsNullable: true),
            Construction: new ConstructionStrategy.FactoryMethod("global::Demo.Dst.Create", EquatableArray<ParameterMapping>.Empty),
            Members: EquatableArray<MemberMapping>.Empty,
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            Accessibility: "public",
            ParameterName: "target");

        var ifaceMapping = new TypeMapping(
            Namespace: "Demo.Mappers",
            ClassName: "IOrderMapper",
            IsStatic: false,
            Methods: new[] { methodDefaultParam, methodCollisionTarget }.AsEquatableArray(),
            Accessibility: "public",
            IsInterface: true,
            IsRecord: false,
            ContainingTypeDeclarations: EquatableArray<string>.Empty);

        string emitted = CodeEmitter.GenerateSourceCode(ifaceMapping);
        emitted.Should().Contain("/// <summary>");
        emitted.Should().Contain("/// Implements <see cref=\"IOrderMapper\"/> using compile-time generated mapping logic.");
        emitted.Should().Contain("/// </summary>");
        emitted.Should().Contain("[global::System.CodeDom.Compiler.GeneratedCode(\"EricksonLopez.Mapper.Generator\", \"3.0.0\")]");
        emitted.Should().Contain("[global::System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]");
        emitted.Should().Contain("public class OrderMapperImpl : IOrderMapper");
        emitted.Should().Contain("/// <inheritdoc/>");
        emitted.Should().Contain("public global::Demo.Dst MapEmptyParam(global::Demo.RefSrc source)");
        emitted.Should().Contain("(source.Raw) is { } _v1 ? (int?)((_v1) switch { var _k2 => _k2.ToString() }) : null");
        emitted.Should().Contain("(source.Opt) is { } _v3 ? (_v3.Trim()) : (\"DEF\")");
        emitted.Should().Contain("if (!target.HasValue) return null;");
        emitted.Should().Contain("var __srcVal = target.Value;");

        // Non-I-prefixed interface name appends Impl without stripping first character
        var nonIPrefixMapping = new TypeMapping(
            Namespace: "Demo.Mappers",
            ClassName: "OrderContract",
            IsStatic: false,
            Methods: new[] { methodDefaultParam }.AsEquatableArray(),
            Accessibility: "internal",
            IsInterface: true,
            IsRecord: false,
            ContainingTypeDeclarations: EquatableArray<string>.Empty);
        string nonIEmitted = CodeEmitter.GenerateSourceCode(nonIPrefixMapping);
        nonIEmitted.Should().Contain("internal class OrderContractImpl : OrderContract");
    }

    [Fact]
    public void ConversionStrategyFactory_FlagsEnumByNameRemappingAndStrictByValueCompositeMasks_CompileAndExecuteCorrectly()
    {
        const string code = """
        using System;
        using EricksonLopez.Mapper;

        namespace FlagsSuite;

        [Flags]
        public enum SrcPerms : int
        {
            None = 0,
            Read = 1,
            Write = 2,
            Execute = 4
        }

        [Flags]
        public enum DstPerms : long
        {
            None = 0,
            Read = 10,
            Write = 20,
            Execute = 40
        }

        [Flags]
        public enum ZeroOnlySrc : int
        {
            None = 0
        }

        [Flags]
        public enum ZeroOnlyDst : long
        {
            Empty = 0
        }

        [Flags]
        public enum CompositeByValueSrc : int
        {
            None = 0,
            Read = 1,
            Write = 2,
            ReadWrite = 3
        }

        [Flags]
        public enum AtomicByValueDst : int
        {
            None = 0,
            Read = 1,
            Write = 2
        }

        [Mapper(StrictMapping = true)]
        public static partial class FlagsMapper
        {
            public static partial DstPerms MapByName(SrcPerms source);

            [EnumMappingStrategy(EnumMappingStrategy.ByName)]
            [MapEnumValue("None", "Empty")]
            public static partial ZeroOnlyDst MapZeroOnly(ZeroOnlySrc source);

            [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
            public static partial AtomicByValueDst MapCompositeByValue(CompositeByValueSrc source);
        }
        """;

        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;
        var refs = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MapperAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };

        var compilation = CSharpCompilation.Create(
            "FlagsExecAssembly",
            new[] { CSharpSyntaxTree.ParseText(code) },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiags);

        genDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        using var peStream = new MemoryStream();
        var emitResult = outputCompilation.Emit(peStream);
        emitResult.Success.Should().BeTrue();

        peStream.Position = 0;
        var asm = Assembly.Load(peStream.ToArray());
        var mapperType = asm.GetType("FlagsSuite.FlagsMapper")!;
        var srcEnum = asm.GetType("FlagsSuite.SrcPerms")!;
        var dstEnum = asm.GetType("FlagsSuite.DstPerms")!;
        var zeroSrc = asm.GetType("FlagsSuite.ZeroOnlySrc")!;
        var compSrc = asm.GetType("FlagsSuite.CompositeByValueSrc")!;

        var mapByName = mapperType.GetMethod("MapByName")!;
        Convert.ToInt64(mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 0) })).Should().Be(0L);
        Convert.ToInt64(mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 1) })).Should().Be(10L);
        Convert.ToInt64(mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 2) })).Should().Be(20L);
        Convert.ToInt64(mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 5) })).Should().Be(10L | 40L);
        Convert.ToInt64(mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 7) })).Should().Be(10L | 20L | 40L);

        Action undefinedBit = () => mapByName.Invoke(null, new[] { Enum.ToObject(srcEnum, 8) });
        undefinedBit.Should().Throw<TargetInvocationException>().WithInnerException<ArgumentOutOfRangeException>();

        var mapZeroOnly = mapperType.GetMethod("MapZeroOnly")!;
        Convert.ToInt64(mapZeroOnly.Invoke(null, new[] { Enum.ToObject(zeroSrc, 0) })).Should().Be(0L);
        Action nonZeroOnZeroOnly = () => mapZeroOnly.Invoke(null, new[] { Enum.ToObject(zeroSrc, 1) });
        nonZeroOnZeroOnly.Should().Throw<TargetInvocationException>().WithInnerException<ArgumentOutOfRangeException>();

        var mapComposite = mapperType.GetMethod("MapCompositeByValue")!;
        Convert.ToInt32(mapComposite.Invoke(null, new[] { Enum.ToObject(compSrc, 3) })).Should().Be(3);

        // Also verify Strict ByValue [Flags] rejects an uncovered source bit with ELM014
        const string uncoveredFlagsCode = """
        using System;
        using EricksonLopez.Mapper;

        namespace UncoveredFlagsSuite;

        [Flags]
        public enum BadSrc { None = 0, Read = 1, Secret = 8 }
        [Flags]
        public enum BadDst { None = 0, Read = 1, Write = 2 }

        [Mapper(StrictMapping = true)]
        public static partial class BadFlagsMapper
        {
            [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
            public static partial BadDst Map(BadSrc source);
        }
        """;

        var badComp = CSharpCompilation.Create(
            "UncoveredFlagsAssembly",
            new[] { CSharpSyntaxTree.ParseText(uncoveredFlagsCode) },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        badComp.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && d.Id != "CS8795").Should().BeEmpty();
        driver.RunGeneratorsAndUpdateCompilation(badComp, out _, out var badDiags);
        badDiags.Should().Contain(d => d.Id == "ELM014");
        badDiags.Where(d => d.Id != "ELM014" && d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
    }
}
