// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Pipeline;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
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

    [Fact]
    public void CodeEmitter_ArrayRanksInterfaceXmlEscapeConverterCollisionNamedArgsAndFrozenDictBranches_KillSurvivingMutants()
    {
        var buildArr = typeof(CodeEmitter).GetMethod("BuildArrayCreationExpression", BindingFlags.NonPublic | BindingFlags.Static)!;
        buildArr.Invoke(null, new object[] { "int", "n" }).Should().Be("new int[n]");
        buildArr.Invoke(null, new object[] { "[12]", "n" }).Should().Be("new [n][12]");
        buildArr.Invoke(null, new object[] { "int]", "n" }).Should().Be("new int][n]");
        buildArr.Invoke(null, new object[] { "string[]?", "n" }).Should().Be("new string[n][]");

        var xmlIfaceMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "IMapperContract",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            IsInterface: true);
        string xmlSrc = CodeEmitter.GenerateSourceCode(xmlIfaceMap);
        xmlSrc.Should().Contain("/// Implements <see cref=\"IMapperContract\"/> using compile-time generated mapping logic.");

        var srcRef = new TypeReference("global::Demo.Src", IsValueType: false, IsNullable: false);
        var dstRef = new TypeReference("global::Demo.Dst", IsValueType: false, IsNullable: false);

        var convMethod1 = new MethodMapping(
            MethodName: "Conv1",
            SourceType: srcRef,
            TargetType: dstRef,
            Construction: new ConstructionStrategy.ObjectInitializer(),
            Members: EquatableArray<MemberMapping>.Empty,
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "global::Demo.ConvA",
            CustomConverterField: "__converter_2",
            ParameterName: "__converter_1");

        var convMethod2 = new MethodMapping(
            MethodName: "Conv2",
            SourceType: srcRef,
            TargetType: dstRef,
            Construction: new ConstructionStrategy.ObjectInitializer(),
            Members: EquatableArray<MemberMapping>.Empty,
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            CustomConverter: "global::Demo.ConvB",
            CustomConverterField: "__converter_3",
            ParameterName: "");

        var ctorParams = new[]
        {
            new ParameterMapping("A", "TargetA", new ConversionStrategy.DirectAssignment(), CtorParameterName: null!, UseNamedArgument: true),
            new ParameterMapping("B", "TargetB", new ConversionStrategy.DirectAssignment(), CtorParameterName: "   ", UseNamedArgument: true),
            new ParameterMapping("C", "TargetC", new ConversionStrategy.DirectAssignment(), CtorParameterName: "explicitArg", UseNamedArgument: true)
        }.AsEquatableArray();

        var methodAtTarget = new MethodMapping(
            MethodName: "MapAtTarget",
            SourceType: srcRef,
            TargetType: dstRef,
            Construction: new ConstructionStrategy.ParameterizedConstructor(ctorParams),
            Members: new[]
            {
                new MemberMapping(
                    SourceName: "ImmArr",
                    TargetName: "ImmOut",
                    Strategy: new ConversionStrategy.EnumerableMapping(
                        ElementStrategy: new ConversionStrategy.DirectAssignment(),
                        SourceElementType: "int",
                        TargetElementType: "int",
                        IsArray: false,
                        IsList: true,
                        IsImmutableArray: false,
                        SourceIsArray: false,
                        SourceHasCount: true,
                        SourceIsValueType: true,
                        SourceIsImmutableArray: true)),
                new MemberMapping(
                    SourceName: "DictA",
                    TargetName: "FrozenNullable",
                    CustomSourceExpression: "target.Sub?.DictA",
                    Strategy: new ConversionStrategy.DictionaryMapping(
                        KeyStrategy: new ConversionStrategy.DirectAssignment(),
                        ValueStrategy: new ConversionStrategy.DirectAssignment(),
                        SourceKeyType: "string",
                        TargetKeyType: "string",
                        SourceValueType: "int",
                        TargetValueType: "int",
                        SourceHasCount: false,
                        IsSourceNullable: true,
                        IsTargetNullable: true,
                        IsFrozenDictionary: true,
                        SourceIsValueType: true,
                        PreserveComparer: true)),
                new MemberMapping(
                    SourceName: "DictB",
                    TargetName: "FrozenNonNull",
                    Strategy: new ConversionStrategy.DictionaryMapping(
                        KeyStrategy: new ConversionStrategy.DirectAssignment(),
                        ValueStrategy: new ConversionStrategy.DirectAssignment(),
                        SourceKeyType: "string",
                        TargetKeyType: "string",
                        SourceValueType: "int",
                        TargetValueType: "int",
                        SourceHasCount: true,
                        IsSourceNullable: false,
                        IsTargetNullable: false,
                        IsFrozenDictionary: true,
                        SourceIsValueType: false,
                        PreserveComparer: false))
            }.AsEquatableArray(),
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "target");

        var methodAtDerived = new MethodMapping(
            MethodName: "MapAtDerived",
            SourceType: srcRef,
            TargetType: dstRef,
            Construction: new ConstructionStrategy.FactoryMethod("Build", ctorParams),
            Members: EquatableArray<MemberMapping>.Empty,
            IsStrict: false,
            DerivedTypes: new[] { new DerivedTypeMapping("global::Demo.SubSrc", "global::Demo.SubDst", "MapSub") }.AsEquatableArray(),
            ParameterName: "derivedSource");

        var methodAtSrcVal = new MethodMapping(
            MethodName: "MapAtSrcVal",
            SourceType: new TypeReference("global::Demo.ValSrc", IsValueType: true, IsNullable: true),
            TargetType: new TypeReference("global::Demo.Dst", IsValueType: false, IsNullable: true),
            Construction: new ConstructionStrategy.ObjectInitializer(),
            Members: new[] { new MemberMapping("A", "TargetA", new ConversionStrategy.DirectAssignment()) }.AsEquatableArray(),
            IsStrict: false,
            DerivedTypes: EquatableArray<DerivedTypeMapping>.Empty,
            ParameterName: "__srcVal");

        var fullMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "CollisionMapper",
            IsStatic: true,
            Methods: new[] { convMethod1, convMethod2, methodAtTarget, methodAtDerived, methodAtSrcVal }.AsEquatableArray());

        string code = CodeEmitter.GenerateSourceCode(fullMap);
        code.Should().Contain("private static readonly global::Demo.ConvA __converter_2 = new global::Demo.ConvA();");
        code.Should().Contain("private static readonly global::Demo.ConvB __converter_3 = new global::Demo.ConvB();");
        code.Should().Contain("var __target = new global::Demo.Dst(TargetA: target.A, TargetB: target.B, explicitArg: target.C)");
        code.Should().Contain("case global::Demo.SubSrc __derivedSource: return MapSub(__derivedSource);");
        code.Should().Contain("var target = global::Demo.Dst.Build(TargetA: derivedSource.A, TargetB: derivedSource.B, explicitArg: derivedSource.C)");
        code.Should().Contain("var ___srcVal = __srcVal.Value;");
        code.Should().Contain("if (!target.ImmArr.IsDefault)");
        code.Should().Contain("global::System.Collections.Frozen.FrozenDictionary<string, int>? _dict2 = null;");
        code.Should().Contain("if ((target.Sub?.DictA) is { } _dsa3)");
        code.Should().Contain(", _dsa3.Comparer) : new global::System.Collections.Generic.Dictionary<string, int>(_dsa3.Comparer))");
        code.Should().Contain("global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(_dictBuilder3, _dsa3.Comparer);");
        code.Should().Contain("new global::System.Collections.Generic.Dictionary<string, int>(target.DictB.Count);");
        code.Should().Contain("global::System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(_dictBuilder4);");
    }

    [Fact]
    public void DependencyInjectionEmitter_OverloadsSanitizationContextualKeywordsAndContainingAccessibility_KillSurvivingMutants()
    {
        DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, hasAttribute: false).Should().BeNull();
        string? defaultDi = DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, hasAttribute: true);
        defaultDi.Should().NotBeNull();
        defaultDi.Should().Contain("public static class GeneratedMapperServiceCollectionExtensions");
        defaultDi.Should().Contain("public static IServiceCollection AddGeneratedMappers(this IServiceCollection services)");

        DependencyInjectionEmitter.SanitizeAssemblyName("9lives").Should().Be("_9lives");

        var accessibleMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "PublicMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            ContainingTypeDeclarations: new[] { "", "   ", "protected internal partial class OuterShell" }.AsEquatableArray());

        var inaccessibleProtectedMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "HiddenMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            ContainingTypeDeclarations: new[] { "protected partial class SecretShell" }.AsEquatableArray());

        var contextualOpts = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "Demo.App",
            MethodName: "var-1",
            ClassName: "var");
        string? contextualDi = DependencyInjectionEmitter.GenerateDISource(
            ImmutableArray.Create(accessibleMap, inaccessibleProtectedMap),
            contextualOpts);

        contextualDi.Should().NotBeNull();
        contextualDi.Should().Contain("public static class _var");
        contextualDi.Should().Contain("public static IServiceCollection var1(this IServiceCollection services)");
        contextualDi.Should().Contain("services.TryAddSingleton<global::Demo.OuterShell.PublicMapper>();");
        contextualDi.Should().NotContain("HiddenMapper");

        var strippedContextualOpts = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "Demo.App",
            MethodName: "!!!",
            ClassName: "record!");
        string? strippedDi = DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, strippedContextualOpts);
        strippedDi.Should().Contain("public static class _record");
        strippedDi.Should().Contain("public static IServiceCollection AddDemoAppMappers(");
    }

    [Fact]
    public void DiagnosticLocationHelper_HelpLinkUriAndZeroSpanLineColumnRehydration_KillSurvivingMutants()
    {
        var captured = new List<Diagnostic>();

        var validIdDiag = new DiagnosticInfo("ELM014", "Title", "Msg", "Cat", (int)DiagnosticSeverity.Error, true, "Test.cs", 0, 0, EquatableArray<string>.Empty);
        DiagnosticLocationHelper.ReportDiagnostic(validIdDiag, compilation: null, captured.Add, CancellationToken.None);
        captured.Single().Descriptor.HelpLinkUri.Should().Be("https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm014.md");

        var tree = CSharpSyntaxTree.ParseText("0123456789\nabcdef", path: "Sample.cs");
        var comp = CSharpCompilation.Create("LocComp", new[] { tree });

        var locOrigin = DiagnosticLocationHelper.RehydrateLocation(
            new DiagnosticInfo("ELM001", "T", "M", "C", 3, true, "Sample.cs", Line: 0, Column: 0, EquatableArray<string>.Empty, TextSpanStart: 0, TextSpanLength: 0),
            comp,
            CancellationToken.None);
        locOrigin.SourceSpan.Start.Should().Be(0);

        var locColOnly = DiagnosticLocationHelper.RehydrateLocation(
            new DiagnosticInfo("ELM001", "T", "M", "C", 3, true, "Sample.cs", Line: 0, Column: 5, EquatableArray<string>.Empty, TextSpanStart: 0, TextSpanLength: 0),
            comp,
            CancellationToken.None);
        locColOnly.SourceSpan.Start.Should().Be(5);

        var locLineOnly = DiagnosticLocationHelper.RehydrateLocation(
            new DiagnosticInfo("ELM001", "T", "M", "C", 3, true, "Sample.cs", Line: 1, Column: 0, EquatableArray<string>.Empty, TextSpanStart: 0, TextSpanLength: 0),
            comp,
            CancellationToken.None);
        locLineOnly.SourceSpan.Start.Should().Be(11);
    }

    [Fact]
    public void MapperGenerator_EmitTypeMappingHintNameFallbacksAndCancellation_KillSurvivingMutants()
    {
        var emitted = new Dictionary<string, string>(StringComparer.Ordinal);
        void Capture(string name, SourceText text) => emitted[name] = text.ToString();

        var customHint = new TypeMapping(
            Namespace: "Demo.Ns",
            ClassName: "OrderMapper",
            IsStatic: true,
            Methods: EquatableArray<MethodMapping>.Empty,
            HintName: "CustomHint.g.cs");
        MapperGenerator.EmitTypeMapping(customHint, Capture, CancellationToken.None);
        emitted.Should().ContainKey("CustomHint.g.cs");

        emitted.Clear();
        var globalNsKeywordClass = new TypeMapping(
            Namespace: "   ",
            ClassName: "class",
            IsStatic: true,
            Methods: EquatableArray<MethodMapping>.Empty,
            HintName: null);
        MapperGenerator.EmitTypeMapping(globalNsKeywordClass, Capture, CancellationToken.None);
        emitted.Should().ContainKey("class.g.cs");

        emitted.Clear();
        var keywordNs = new TypeMapping(
            Namespace: "namespace.Demo",
            ClassName: "record",
            IsStatic: true,
            Methods: EquatableArray<MethodMapping>.Empty,
            HintName: "   ");
        MapperGenerator.EmitTypeMapping(keywordNs, Capture, CancellationToken.None);
        emitted.Should().ContainKey("namespace.Demo.record.g.cs");

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Action act = () => MapperGenerator.EmitTypeMapping(customHint, Capture, cts.Token);
        act.Should().Throw<OperationCanceledException>();
    }

    [Fact]
    public void PolymorphismResolver_And_MethodAttributeParser_EdgeBranches_KillSurvivingMutants()
    {
        const string code = """
        using System;
        using EricksonLopez.Mapper;

        namespace PolySuite;

        public interface IExtraMarker { }
        public interface IAnimal : IExtraMarker { string Name { get; } }
        public abstract class AnimalBase : IAnimal { public string Name { get; set; } = ""; }
        public class Mammal : AnimalBase { }

        public static class NestedHolder
        {
            public sealed class Dog : Mammal { }
        }

        public class AnimalDto { public string Name { get; set; } = ""; }
        public class MammalDto : AnimalDto { }

        [Mapper]
        public static partial class PolyMapper
        {
            [MapDerivedType(typeof(Mammal), typeof(MammalDto))]
            public static partial AnimalDto MapAnimal(IAnimal source);

            public static partial MammalDto MapMammal(Mammal source);

            [MapFactory("9bad")]
            [MapNullFallback("Name", "a +")]
            [MapValue("Name", "b *")]
            [MapIgnore("Name")]
            [MapProperty("Name", "Name")]
            public static partial AnimalDto BadAttrs(AnimalBase source);
        }
        """;

        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;
        var refs = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MapperAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };

        var comp = CSharpCompilation.Create(
            "PolyExecAssembly",
            new[] { CSharpSyntaxTree.ParseText(code) },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var mapperSym = comp.GetTypeByMetadataName("PolySuite.PolyMapper")!;
        var iAnimalSym = comp.GetTypeByMetadataName("PolySuite.IAnimal")!;
        var mammalSym = comp.GetTypeByMetadataName("PolySuite.Mammal")!;
        var dogSym = comp.GetTypeByMetadataName("PolySuite.NestedHolder+Dog")!;

        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(
            mapperSym,
            iAnimalSym,
            new List<(ITypeSymbol, DerivedTypeMapping)>(),
            comp).Should().BeFalse();

        // Mammal covers NestedHolder.Dog transitively -> warning must be false
        var coveredByMammal = new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (mammalSym, new DerivedTypeMapping("global::PolySuite.Mammal", "global::PolySuite.MammalDto", "MapMammal"))
        };
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapperSym, iAnimalSym, coveredByMammal, comp)
            .Should().BeFalse();

        // Only Dog covered -> Mammal is uncovered concrete subtype -> warning must be true
        var onlyDogCovered = new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (dogSym, new DerivedTypeMapping("global::PolySuite.NestedHolder.Dog", "global::PolySuite.MammalDto", "MapMammal"))
        };
        PolymorphismResolver.ShouldEmitIncompletePolymorphismWarning(mapperSym, iAnimalSym, onlyDogCovered, comp)
            .Should().BeTrue();

        // SortDerivedTypesTopologically n=0, n=1, and interface subtype ordering (IAnimal -> Mammal -> Dog)
        PolymorphismResolver.SortDerivedTypesTopologically(new List<(ITypeSymbol, DerivedTypeMapping)>()).Should().BeEmpty();
        PolymorphismResolver.SortDerivedTypesTopologically(coveredByMammal).Should().ContainSingle();

        var unordered = new List<(ITypeSymbol, DerivedTypeMapping)>
        {
            (iAnimalSym, new DerivedTypeMapping("global::PolySuite.IAnimal", "global::PolySuite.AnimalDto", "MapAnimal")),
            (mammalSym, new DerivedTypeMapping("global::PolySuite.Mammal", "global::PolySuite.MammalDto", "MapMammal")),
            (dogSym, new DerivedTypeMapping("global::PolySuite.NestedHolder.Dog", "global::PolySuite.MammalDto", "MapDog"))
        };
        var sorted = PolymorphismResolver.SortDerivedTypesTopologically(unordered);
        sorted.Select(x => x.MethodName).Should().ContainInOrder("MapDog", "MapMammal", "MapAnimal");

        // Run full generator to assert exact diagnostic arguments from MethodAttributeParser
        var driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver.RunGeneratorsAndUpdateCompilation(comp, out _, out var diags);

        var elm026Messages = diags.Where(d => d.Id == "ELM026").Select(d => d.GetMessage()).ToList();
        elm026Messages.Should().Contain(m => m.Contains("MapFactory") && m.Contains("9bad"));
        elm026Messages.Should().Contain(m => m.Contains("MapNullFallback") && m.Contains("a +"));
        elm026Messages.Should().Contain(m => m.Contains("MapValue") && m.Contains("b *"));
        diags.Where(d => d.Id == "ELM029").Select(d => d.GetMessage())
            .Should().Contain(m => m.Contains("Contradictory") && m.Contains("Name"));
    }

    [Fact]
    public void SymbolTypeHelpers_DiagnosticLocationHelper_And_AttributeParser_Boundaries_KillSurvivingMutants()
    {
        const string code = """
        using System;
        using EricksonLopez.Mapper;

        namespace HelperKillSuite
        {
            public partial class OuterClass
            {
                protected partial class ProtInnerMapper { }
            }

            public static partial class StaticOuter
            {
                public static partial class NestedInStatic { }
            }

            public partial struct StructOuter
            {
                public partial class NestedInStruct { }
            }

            public partial record struct RecStructOuter
            {
                public partial class NestedInRecStruct { }
            }

            public partial record RecOuter
            {
                public partial class NestedInRec { }
            }

            public partial class GenericOuter<T>
            {
                public partial class NestedInGeneric { }
            }

            file static partial class FileScopedMapper { }

            public enum SampleMode { Alpha = 0, Beta = 1 }

            public class SrcModel
            {
                public string A { get; set; } = "";
                public string B { get; set; } = "";
                public SampleMode Mode { get; set; }
            }

            public class DstModel
            {
                public string Dest { get; set; } = "";
                public string ValDest { get; set; } = "";
                public SampleMode Mode { get; set; }

                public static DstModel Create(int unmappedRequiredArg, string a) => new() { Dest = a };
                public static DstModel Create(string a) => new() { Dest = a };
            }

            [Mapper]
            public static partial class AttrEdgeMapper
            {
                [MapProperty("A", "Dest")]
                [MapProperty("B", "Dest")]
                [MapNullFallback("Dest", "\"f1\"")]
                [MapNullFallback("Dest", "\"f2\"")]
                [MapValue("ValDest", "\"v1\"")]
                [MapValue("ValDest", "\"v2\"")]
                [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
                [MapFactory("Create")]
                public static partial DstModel MapWithDuplicatesAndOverload(SrcModel src);

                [MapFactory("")]
                public static partial DstModel MapWithEmptyFactory(SrcModel src);
            }
        }
        """;

        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location) ?? string.Empty;
        var treeA = CSharpSyntaxTree.ParseText(code, path: "FolderA/FileOne.cs");
        var treeEmpty = CSharpSyntaxTree.ParseText("namespace EmptyTreeNs { public class Dummy {} }", path: "");
        var refs = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MapperAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
        };

        var comp = CSharpCompilation.Create(
            "HelperKillAsm",
            new[] { treeA, treeEmpty },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        // 1. SymbolTypeHelpers: accessibility, MakeNullableType, containing declarations, and FNV-1a hint hash
        var protSym = comp.GetTypeByMetadataName("HelperKillSuite.OuterClass+ProtInnerMapper")!;
        SymbolTypeHelpers.GetAccessibilityModifier(protSym).Should().Be("protected");

        var intSym = comp.GetSpecialType(SpecialType.System_Int32);
        var strSym = comp.GetSpecialType(SpecialType.System_String);
        var nullableInt = SymbolTypeHelpers.MakeNullableType(intSym, comp);
        SymbolTypeHelpers.IsNullableValueType(nullableInt).Should().BeTrue();
        SymbolTypeHelpers.MakeNullableType(nullableInt, comp).Should().BeSameAs(nullableInt);
        var nullableStr = SymbolTypeHelpers.MakeNullableType(strSym, comp);
        nullableStr.NullableAnnotation.Should().Be(NullableAnnotation.Annotated);

        SymbolTypeHelpers.GetContainingTypeDeclarations(comp.GetTypeByMetadataName("HelperKillSuite.StaticOuter+NestedInStatic")!)
            .Should().Equal("public static partial class StaticOuter");
        SymbolTypeHelpers.GetContainingTypeDeclarations(comp.GetTypeByMetadataName("HelperKillSuite.StructOuter+NestedInStruct")!)
            .Should().Equal("public partial struct StructOuter");
        SymbolTypeHelpers.GetContainingTypeDeclarations(comp.GetTypeByMetadataName("HelperKillSuite.RecStructOuter+NestedInRecStruct")!)
            .Should().Equal("public partial record struct RecStructOuter");
        SymbolTypeHelpers.GetContainingTypeDeclarations(comp.GetTypeByMetadataName("HelperKillSuite.RecOuter+NestedInRec")!)
            .Should().Equal("public partial record RecOuter");

        var nestedInGen = comp.GetTypeByMetadataName("HelperKillSuite.GenericOuter`1+NestedInGeneric")!;
        SymbolTypeHelpers.BuildHintName(nestedInGen, "public").Should().Be("HelperKillSuite.GenericOuter`1+NestedInGeneric.g.cs");

        var fileSym = treeA.GetRoot().DescendantNodes()
            .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
            .Where(c => c.Identifier.Text == "FileScopedMapper")
            .Select(c => comp.GetSemanticModel(treeA).GetDeclaredSymbol(c)!)
            .Single();
        string fileHintA = SymbolTypeHelpers.BuildHintName(fileSym, "file");
        uint expectedFnv = 2166136261u;
        foreach (char ch in "FolderA/FileOne.cs")
        {
            unchecked
            {
                expectedFnv ^= ch;
                expectedFnv *= 16777619u;
            }
        }
        fileHintA.Should().EndWith($"_{expectedFnv:x8}.g.cs");

        // 2. DiagnosticLocationHelper: Location.None FilePath, empty Id HelpLinkUri, RehydrateLocation boundaries
        var noneDiag = DiagnosticLocationHelper.CreateDiagnostic(DiagnosticDescriptors.CircularReference, Location.None, "CycleA");
        noneDiag.FilePath.Should().BeEmpty();

        Diagnostic? capturedNullPath = null;
        var nullPathInfo = new DiagnosticInfo("ELM099", "T", "M", "Cat", (int)DiagnosticSeverity.Warning, true, null!, 0, 0, EquatableArray<string>.Empty, 0, 0);
        DiagnosticLocationHelper.ReportDiagnostic(nullPathInfo, null, d => capturedNullPath = d, CancellationToken.None);
        capturedNullPath!.Descriptor.HelpLinkUri.Should().Be("https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm099.md");
        capturedNullPath.Location.GetLineSpan().Path.Should().BeEmpty();

        Diagnostic? capturedWithId = null;
        var withIdInfo = new DiagnosticInfo("ELM010", "T", "M", "Cat", (int)DiagnosticSeverity.Warning, true, "FolderA/FileOne.cs", 0, 0, EquatableArray<string>.Empty, 0, 5);
        DiagnosticLocationHelper.ReportDiagnostic(withIdInfo, comp, d => capturedWithId = d, CancellationToken.None);
        capturedWithId!.Descriptor.HelpLinkUri.Should().Be("https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm010.md");
        capturedWithId.Location.SourceTree.Should().BeSameAs(treeA);
        capturedWithId.Location.SourceSpan.Start.Should().Be(0);

        // Zero span with Line=0, Column=3 vs Line=2, Column=0 vs Line=Lines.Count (out-of-bounds)
        var colOnlyInfo = new DiagnosticInfo("ELM010", "T", "M", "Cat", 1, true, "FolderA/FileOne.cs", 0, 3, EquatableArray<string>.Empty, 0, 0);
        var colLoc = DiagnosticLocationHelper.RehydrateLocation(colOnlyInfo, comp, CancellationToken.None);
        colLoc.SourceTree.Should().BeSameAs(treeA);
        colLoc.SourceSpan.Start.Should().Be(3);

        var lineOnlyInfo = new DiagnosticInfo("ELM010", "T", "M", "Cat", 1, true, "FolderA/FileOne.cs", 2, 0, EquatableArray<string>.Empty, 0, 0);
        var lineLoc = DiagnosticLocationHelper.RehydrateLocation(lineOnlyInfo, comp, CancellationToken.None);
        lineLoc.SourceSpan.Start.Should().Be(treeA.GetText().Lines[2].Start);

        int lineCount = treeA.GetText().Lines.Count;
        var outOfRangeLine = new DiagnosticInfo("ELM010", "T", "M", "Cat", 1, true, "FolderA/FileOne.cs", lineCount, 2, EquatableArray<string>.Empty, 0, 0);
        var oorLoc = DiagnosticLocationHelper.RehydrateLocation(outOfRangeLine, comp, CancellationToken.None);
        oorLoc.SourceSpan.Start.Should().Be(0);

        // Empty FilePath with all zeroes must NOT match treeEmpty; with Column > 0 it MUST match treeEmpty
        var allZeroEmptyPath = new DiagnosticInfo("ELM010", "T", "M", "Cat", 1, true, "", 0, 0, EquatableArray<string>.Empty, 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(allZeroEmptyPath, comp, CancellationToken.None).SourceTree.Should().BeNull();

        var colPosEmptyPath = new DiagnosticInfo("ELM010", "T", "M", "Cat", 1, true, "", 0, 4, EquatableArray<string>.Empty, 0, 0);
        DiagnosticLocationHelper.RehydrateLocation(colPosEmptyPath, comp, CancellationToken.None).SourceTree.Should().BeSameAs(treeEmpty);

        // 3. MethodAttributeParser & FactoryOverloadResolver full generator diagnostics
        var driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver.RunGeneratorsAndUpdateCompilation(comp, out var updatedComp, out var genDiags);

        // Duplicate [MapProperty] (ELM018), Duplicate [MapNullFallback] & [MapValue] (ELM029), Empty [MapFactory("")] (ELM026)
        genDiags.Where(d => d.Id == "ELM018").Select(d => d.GetMessage())
            .Should().Contain(m => m.Contains("Dest") && m.Contains("B"));
        var elm029 = genDiags.Where(d => d.Id == "ELM029").Select(d => d.GetMessage()).ToList();
        elm029.Should().Contain(m => m.Contains("Duplicate [MapNullFallback] targeting destination member 'Dest'."));
        elm029.Should().Contain(m => m.Contains("Duplicate [MapValue] targeting destination member 'ValDest'."));
        genDiags.Where(d => d.Id == "ELM026").Select(d => d.GetMessage())
            .Should().Contain(m => m.Contains("MapFactory"));

        // Verify IgnoreCase=true propagated and FactoryOverloadResolver picked 1-arg Create(src.A) without re-assigning Dest if matched
        var attrMapper = comp.GetTypeByMetadataName("HelperKillSuite.AttrEdgeMapper")!;
        var dupMethod = attrMapper.GetMembers("MapWithDuplicatesAndOverload").OfType<IMethodSymbol>().Single();
        var parseDiags = new List<DiagnosticInfo>();
        var parsed = MethodAttributeParser.Parse(
            attrMapper,
            dupMethod,
            dupMethod.Parameters[0].Type,
            dupMethod.ReturnType,
            attrMapper.GetMembers().OfType<IMethodSymbol>().ToList(),
            comp,
            defaultEnumStrategy: 0,
            defaultEnumIgnoreCase: false,
            parseDiags);
        parsed.EnumIgnoreCase.Should().BeTrue();
    }

    [Fact]
    public void ConversionStrategyFactory_Dictionaries_FlagsEnums_Numerics_And_Temporal_KillSurvivingMutants()
    {
        const string convCode = """
        using System;
        using System.Collections.Frozen;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using System.Collections.ObjectModel;
        using EricksonLopez.Mapper;

        namespace ConvKillSuite
        {
            public enum PlainEnum { Zero = 0, One = 1 }
            public enum EmptyEnum { }

            [Flags]
            public enum IntFlags : int { Read = 1, Write = 2, Exec = 4 }
            [Flags]
            public enum SByteFlags : sbyte { A = 1, B = 2 }
            [Flags]
            public enum ByteFlags : byte { A = 1, B = 2 }
            [Flags]
            public enum ShortFlags : short { A = 1, B = 2 }
            [Flags]
            public enum UShortFlags : ushort { A = 1, B = 2 }
            [Flags]
            public enum UIntFlags : uint { A = 1, B = 2 }
            [Flags]
            public enum LongFlags : long { A = 1, B = 2 }
            [Flags]
            public enum ULongFlags : ulong { A = 1, B = 2 }

            public class DictAndTemporalSrc
            {
                public IDictionary<string, int> IDict { get; set; } = new Dictionary<string, int>();
                public IReadOnlyDictionary<string, int> IRoDict { get; set; } = new Dictionary<string, int>();
                public ImmutableDictionary<string, int> ImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
                public IImmutableDictionary<string, int> IImmDict { get; set; } = ImmutableDictionary<string, int>.Empty;
                public FrozenDictionary<string, int> FrzDict { get; set; } = FrozenDictionary<string, int>.Empty;
                public ReadOnlyDictionary<string, int> RoObjDict { get; set; } = new(new Dictionary<string, int>());

                public PlainEnum ToFloat { get; set; }
                public PlainEnum ToDouble { get; set; }
                public PlainEnum ToDecimal { get; set; }
                public IntFlags FlagsToStr { get; set; }
                public EmptyEnum EmptyToStr { get; set; }

                public string StrToFlagsCaseSensitive { get; set; } = "Read, Write";
                public string StrToSByteFlags { get; set; } = "A";
                public string StrToByteFlags { get; set; } = "A";
                public string StrToShortFlags { get; set; } = "A";
                public string StrToUShortFlags { get; set; } = "A";
                public string StrToUIntFlags { get; set; } = "A";
                public string StrToLongFlags { get; set; } = "A";
                public string StrToULongFlags { get; set; } = "A";

                public DateOnly DoToDt { get; set; }
                public DateOnly DoToDto { get; set; }
                public DateTimeOffset DtoToDo { get; set; }
            }

            public class DictAndTemporalDst
            {
                public Dictionary<string, int> IDict { get; set; } = new();
                public Dictionary<string, int> IRoDict { get; set; } = new();
                public Dictionary<string, int> ImmDict { get; set; } = new();
                public Dictionary<string, int> IImmDict { get; set; } = new();
                public Dictionary<string, int> FrzDict { get; set; } = new();
                public Dictionary<string, int> RoObjDict { get; set; } = new();

                public float ToFloat { get; set; }
                public double ToDouble { get; set; }
                public decimal ToDecimal { get; set; }
                public string FlagsToStr { get; set; } = "";
                public string EmptyToStr { get; set; } = "";

                public IntFlags StrToFlagsCaseSensitive { get; set; }
                public SByteFlags StrToSByteFlags { get; set; }
                public ByteFlags StrToByteFlags { get; set; }
                public ShortFlags StrToShortFlags { get; set; }
                public UShortFlags StrToUShortFlags { get; set; }
                public UIntFlags StrToUIntFlags { get; set; }
                public LongFlags StrToLongFlags { get; set; }
                public ULongFlags StrToULongFlags { get; set; }

                public DateTime DoToDt { get; set; }
                public DateTimeOffset DoToDto { get; set; }
                public DateOnly DtoToDo { get; set; }
            }

            [Mapper]
            public static partial class ConvKillMapper
            {
                [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = false)]
                public static partial DictAndTemporalDst MapCaseSensitive(DictAndTemporalSrc src);

                [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
                public static partial DictAndTemporalDst MapIgnoreCase(DictAndTemporalSrc src);
            }
        }
        """;

        var (_, generatedText) = EricksonLopez.Mapper.Generator.Tests.Infrastructure.GeneratorTestHelper.EmitAndExecute(
            convCode,
            asm =>
            {
                var srcType = asm.GetType("ConvKillSuite.DictAndTemporalSrc")!;
                var mapperType = asm.GetType("ConvKillSuite.ConvKillMapper")!;
                var mapIgnoreCase = mapperType.GetMethod("MapIgnoreCase")!;
                var mapCaseSensitive = mapperType.GetMethod("MapCaseSensitive")!;

                var srcInst = Activator.CreateInstance(srcType)!;
                srcType.GetProperty("IDict")!.SetValue(srcInst, new Dictionary<string, int> { ["id"] = 10 });
                srcType.GetProperty("IRoDict")!.SetValue(srcInst, new Dictionary<string, int> { ["iro"] = 20 });
                srcType.GetProperty("ImmDict")!.SetValue(srcInst, System.Collections.Immutable.ImmutableDictionary<string, int>.Empty.Add("imm", 30));
                srcType.GetProperty("IImmDict")!.SetValue(srcInst, (System.Collections.Immutable.IImmutableDictionary<string, int>)System.Collections.Immutable.ImmutableDictionary<string, int>.Empty.Add("iimm", 40));
                srcType.GetProperty("FrzDict")!.SetValue(srcInst, System.Collections.Frozen.FrozenDictionary.ToFrozenDictionary(new Dictionary<string, int> { ["frz"] = 50 }));
                srcType.GetProperty("RoObjDict")!.SetValue(srcInst, new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(new Dictionary<string, int> { ["ro"] = 60 }));
                srcType.GetProperty("StrToFlagsCaseSensitive")!.SetValue(srcInst, "read, exec");

                var dstOk = mapIgnoreCase.Invoke(null, new[] { srcInst })!;
                var dstType = dstOk.GetType();
                ((Dictionary<string, int>)dstType.GetProperty("IDict")!.GetValue(dstOk)!).Should().ContainKey("id").WhoseValue.Should().Be(10);
                ((Dictionary<string, int>)dstType.GetProperty("IRoDict")!.GetValue(dstOk)!).Should().ContainKey("iro").WhoseValue.Should().Be(20);
                ((Dictionary<string, int>)dstType.GetProperty("ImmDict")!.GetValue(dstOk)!).Should().ContainKey("imm").WhoseValue.Should().Be(30);
                ((Dictionary<string, int>)dstType.GetProperty("IImmDict")!.GetValue(dstOk)!).Should().ContainKey("iimm").WhoseValue.Should().Be(40);
                ((Dictionary<string, int>)dstType.GetProperty("FrzDict")!.GetValue(dstOk)!).Should().ContainKey("frz").WhoseValue.Should().Be(50);
                ((Dictionary<string, int>)dstType.GetProperty("RoObjDict")!.GetValue(dstOk)!).Should().ContainKey("ro").WhoseValue.Should().Be(60);
                Convert.ToInt32(dstType.GetProperty("StrToFlagsCaseSensitive")!.GetValue(dstOk)).Should().Be(5);

                Action actCaseFail = () => mapCaseSensitive.Invoke(null, new[] { srcInst });
                actCaseFail.Should().Throw<System.Reflection.TargetInvocationException>()
                    .WithInnerException<ArgumentException>();

                srcType.GetProperty("StrToFlagsCaseSensitive")!.SetValue(srcInst, "8");
                Action actMaskFail = () => mapIgnoreCase.Invoke(null, new[] { srcInst });
                actMaskFail.Should().Throw<System.Reflection.TargetInvocationException>()
                    .WithInnerException<ArgumentOutOfRangeException>();
            },
            treatWarningsAsErrors: false);

        // Enum -> float/double/decimal casts
        generatedText.Should().Contain("(float)(");
        generatedText.Should().Contain("(double)(");
        generatedText.Should().Contain("(decimal)(");

        // [Flags] enum -> string & EmptyEnum -> string use .ToString()
        generatedText.Should().Contain("FlagsToStr.ToString()");
        generatedText.Should().Contain("EmptyToStr.ToString()");

        // string -> [Flags] enum ignoreCase=false vs true, OR-combined mask ~7 (1|2|4 == 7), and underlying keywords
        generatedText.Should().Contain("Enum.Parse<global::ConvKillSuite.IntFlags>(src.StrToFlagsCaseSensitive, false)");
        generatedText.Should().Contain("Enum.Parse<global::ConvKillSuite.IntFlags>(src.StrToFlagsCaseSensitive, true)");
        generatedText.Should().Contain("((int)");
        generatedText.Should().Contain("& ~unchecked((int)0x7UL)) == 0");
        generatedText.Should().Contain("((sbyte)");
        generatedText.Should().Contain("((byte)");
        generatedText.Should().Contain("((short)");
        generatedText.Should().Contain("((ushort)");
        generatedText.Should().Contain("((uint)");
        generatedText.Should().Contain("((long)");
        generatedText.Should().Contain("((ulong)");

        // Temporal formulas
        generatedText.Should().Contain(".ToDateTime(global::System.TimeOnly.MinValue)");
        generatedText.Should().Contain(".ToDateTime(global::System.TimeOnly.MinValue, global::System.DateTimeKind.Utc))");
        generatedText.Should().Contain("global::System.DateOnly.FromDateTime((");
    }

    [Fact]
    public void CodeEmitter_And_DependencyInjectionEmitter_DirectFastStringAssertions_KillSurvivingMutants()
    {
        var unwrapMethod = typeof(CodeEmitter).GetMethod("UnwrapNullableTypeName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        ((string)unwrapMethod.Invoke(null, new object[] { "int?" })!).Should().Be("int");
        ((string)unwrapMethod.Invoke(null, new object[] { "global::System.Nullable<decimal>" })!).Should().Be("decimal");
        ((string)unwrapMethod.Invoke(null, new object[] { "global::System.String" })!).Should().Be("global::System.String");

        var arrayMethod = typeof(CodeEmitter).GetMethod("BuildArrayCreationExpression", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        ((string)arrayMethod.Invoke(null, new object[] { "string[]?", "count" })!).Should().Be("new string[count][]");
        ((string)arrayMethod.Invoke(null, new object[] { "Broken]", "count" })!).Should().Be("new Broken][count]");

        // Nested interface mapper with XML-special chars, converter field name collision on empty/escaped ParameterName, and @target/@derivedSource/@__srcVal
        var srcRef = new TypeReference("global::Demo.Src", false, false, false);
        var dstRef = new TypeReference("global::Demo.Dst", false, false, false);
        var memberList = new[]
        {
            new MemberMapping("SrcStr", "CoalescedNonNull", new ConversionStrategy.DirectAssignment(), Fallback: "\"def\""),
            new MemberMapping("Child", "NullableChild", new ConversionStrategy.MapMethodInvocation("MapChild", IsSourceNullable: true, IsTargetNullable: true, TargetIsValueType: false, SourceIsValueType: false), IsSourceNullable: true, IsTargetNullable: true),
            new MemberMapping("RawCode", "VoCreated", new ConversionStrategy.ValueObjectMapping(3, new ConversionStrategy.DirectAssignment(), "string", "global::Demo.CodeVo", ValuePropertyName: "FromCode")),
            new MemberMapping("Seq", "ComparerSet", new ConversionStrategy.EnumerableMapping(new ConversionStrategy.DirectAssignment(), "string", "string", IsArray: false, IsList: false, IsImmutableArray: false, SourceIsArray: false, SourceHasCount: false, IsHashSet: true, PreserveComparer: true))
        }.AsEquatableArray();

        var methods = new[]
        {
            new MethodMapping("MapEmptyParam", srcRef, dstRef, new ConstructionStrategy.ObjectInitializer(), memberList, true, EquatableArray<DerivedTypeMapping>.Empty, CustomConverter: "global::Demo.ConvA", ParameterName: ""),
            new MethodMapping("MapCollideConverter", srcRef, dstRef, new ConstructionStrategy.ObjectInitializer(), memberList, true, EquatableArray<DerivedTypeMapping>.Empty, CustomConverter: "global::Demo.ConvB", ParameterName: "__converter_1"),
            new MethodMapping("MapEscTarget", srcRef, dstRef, new ConstructionStrategy.ObjectInitializer(), memberList, true, EquatableArray<DerivedTypeMapping>.Empty, ParameterName: "target"),
            new MethodMapping("MapEscDerived", new TypeReference("global::Demo.Base", false, true, false), dstRef, new ConstructionStrategy.ObjectInitializer(), EquatableArray<MemberMapping>.Empty, true,
                new[] { new DerivedTypeMapping("global::Demo.Sub", "global::Demo.SubDst", "MapSub") }.AsEquatableArray(), ParameterName: "derivedSource"),
            new MethodMapping("MapEscSrcVal", srcRef, dstRef, new ConstructionStrategy.FactoryMethod("Create", new[] { new ParameterMapping("x", "X", new ConversionStrategy.DirectAssignment()) }.AsEquatableArray()), memberList, true, EquatableArray<DerivedTypeMapping>.Empty, ParameterName: "__srcVal")
        }.AsEquatableArray();

        var ifaceMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "IMyMapper<T>&Ref",
            IsStatic: false,
            Methods: methods,
            IsInterface: true,
            Accessibility: "public",
            ContainingTypeDeclarations: new[] { "public partial class OuterShell" }.AsEquatableArray());

        string emitted = CodeEmitter.GenerateSourceCode(ifaceMap);
        emitted.Replace("\r\n", "\n").Should().Contain("    public partial class OuterShell\n    {");
        emitted.Should().Contain("Implements <see cref=\"IMyMapper_T__Ref\"/>");
        emitted.Should().Contain("__converter_2 = new global::Demo.ConvA();");
        emitted.Should().Contain("__converter_3 = new global::Demo.ConvB();");
        emitted.Should().Contain("var __target = new global::Demo.Dst()");
        emitted.Should().Contain("case global::Demo.Sub __derivedSource:");
        emitted.Should().Contain("(target.SrcStr ?? (\"def\"))");
        emitted.Should().Contain("(target.Child != null ? this.MapChild(target.Child) : null)");
        emitted.Should().Contain("global::Demo.CodeVo.FromCode(target.RawCode)");
        emitted.Should().Contain("new global::System.Collections.Generic.HashSet<string>(target.Seq.Comparer)");
        emitted.Should().Contain("new global::System.Collections.Generic.HashSet<string>()");

        // DependencyInjectionEmitter blank containing declaration, 2-arg overload ("Generated"), & digit assembly name
        var diMap = new TypeMapping(
            Namespace: "Demo",
            ClassName: "SampleMapper",
            IsStatic: false,
            Methods: EquatableArray<MethodMapping>.Empty,
            IsInterface: false,
            Accessibility: "public",
            ContainingTypeDeclarations: new[] { "   " }.AsEquatableArray());
        var diArr = System.Collections.Immutable.ImmutableArray.Create(diMap);
        var diOpts = new DiRegistrationOptions(HasAttribute: true, AssemblyName: "123Service", Lifetime: 2);
        string diSrc = DependencyInjectionEmitter.GenerateDISource(diArr, diOpts)!;
        diSrc.Should().Contain("Add_123ServiceMappers");
        diSrc.Should().Contain("services.TryAddTransient<global::Demo.SampleMapper>();");

        string diDefaultSrc = DependencyInjectionEmitter.GenerateDISource(diArr, hasAttribute: true)!;
        diDefaultSrc.Should().Contain("GeneratedMapperServiceCollectionExtensions");
        diDefaultSrc.Should().Contain("AddGeneratedMappers");
    }
}
