// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Immutable;
using System.Linq;
using AwesomeAssertions;
using EricksonLopez.Mapper.Generator.Models;
using EricksonLopez.Mapper.Generator.Tests.Infrastructure;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace EricksonLopez.Mapper.Generator.Tests.Engine;

public class DependencyInjectionMutationTests
{
    private static readonly ImmutableArray<MetadataReference> BaseReferences = GeneratorTestHelper.DefaultReferences;

    private const string ServiceCollectionStubs = @"
namespace Microsoft.Extensions.DependencyInjection
{
    public interface IServiceCollection { }
}
namespace Microsoft.Extensions.DependencyInjection.Extensions
{
    public static class ServiceCollectionDescriptorExtensions
    {
        public static void TryAddSingleton<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class { }
        public static void TryAddSingleton<TService, TImplementation>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where TService : class where TImplementation : class, TService { }
        public static void TryAddScoped<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class { }
        public static void TryAddScoped<TService, TImplementation>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where TService : class where TImplementation : class, TService { }
        public static void TryAddTransient<T>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where T : class { }
        public static void TryAddTransient<TService, TImplementation>(this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services) where TService : class where TImplementation : class, TService { }
    }
}
";

    [Theory]
    [InlineData(null, "Generated")]
    [InlineData("", "Generated")]
    [InlineData("   ", "Generated")]
    [InlineData("---", "Generated")]
    [InlineData("123.App", "_123App")]
    [InlineData("my-app.core_v2", "MyAppCoreV2")]
    [InlineData("EricksonLopez.Mapper.IntegrationTests", "EricksonLopezMapperIntegrationTests")]
    public void SanitizeAssemblyName_WhenGivenVariousNames_ShouldNormalizeToValidIdentifier(string? input, string expected)
    {
        DependencyInjectionEmitter.SanitizeAssemblyName(input).Should().Be(expected);
    }

    [Fact]
    public void GenerateDISource_WhenOptionsNullOrMissingDi_ShouldReturnNull()
    {
        DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, new DiRegistrationOptions(false, "App"))
            .Should().BeNull();
        DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, new DiRegistrationOptions(true, "App", HasIServiceCollection: false))
            .Should().BeNull();
        DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, (DiRegistrationOptions)null!)
            .Should().BeNull();
    }

    [Fact]
    public void GenerateDISource_WhenScopedTransientAndCustomNamesConfigured_ShouldEmitExactSignatures()
    {
        var method = TestDataBuilders.CreateMethod("Map")
            .WithSourceType("Src")
            .WithTargetType("Dst")
            .Build();

        var classMapper = TestDataBuilders.CreateType("OrderMapper")
            .WithNamespace("App.Mappers")
            .WithStatic(false)
            .AddMethod(method)
            .Build();

        var ifaceWithI = new TypeMapping(
            "App.Mappers",
            "IUserMapper",
            false,
            EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            IsInterface: true);

        var ifaceWithoutI = new TypeMapping(
            "App.Mappers",
            "ContractMapper",
            false,
            EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            IsInterface: true);

        var ifaceLowerAfterI = new TypeMapping(
            "App.Mappers",
            "ItemMapper",
            false,
            EquatableArray<MethodMapping>.Empty,
            Accessibility: "public",
            IsInterface: true);

        var mappings = ImmutableArray.Create(classMapper, ifaceWithI, ifaceWithoutI, ifaceLowerAfterI);

        var scopedOpts = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "123-My.App",
            MethodName: "AddCustomMappers",
            ClassName: "CustomDiExtensions",
            Lifetime: 1,
            IsPublic: false,
            HasIServiceCollection: true);

        var scopedSrc = DependencyInjectionEmitter.GenerateDISource(mappings, scopedOpts)!;
        scopedSrc.Should().Contain("internal static class CustomDiExtensions");
        scopedSrc.Should().Contain("public static IServiceCollection AddCustomMappers(this IServiceCollection services)");
        scopedSrc.Should().Contain("services.TryAddScoped<global::App.Mappers.OrderMapper>();");
        scopedSrc.Should().Contain("services.TryAddScoped<global::App.Mappers.IUserMapper, global::App.Mappers.UserMapperImpl>();");
        scopedSrc.Should().Contain("services.TryAddScoped<global::App.Mappers.ContractMapper, global::App.Mappers.ContractMapperImpl>();");
        scopedSrc.Should().Contain("services.TryAddScoped<global::App.Mappers.ItemMapper, global::App.Mappers.ItemMapperImpl>();");

        var transientOpts = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "App",
            MethodName: "class",
            ClassName: "123Invalid!Class",
            Lifetime: 2,
            IsPublic: true,
            HasIServiceCollection: true);

        var transientSrc = DependencyInjectionEmitter.GenerateDISource(mappings, transientOpts)!;
        transientSrc.Should().Contain("public static class _123InvalidClass");
        transientSrc.Should().Contain("public static IServiceCollection _class(this IServiceCollection services)");
        transientSrc.Should().Contain("services.TryAddTransient<global::App.Mappers.OrderMapper>();");
        transientSrc.Should().Contain("services.TryAddTransient<global::App.Mappers.IUserMapper, global::App.Mappers.UserMapperImpl>();");
    }

    [Fact]
    public void GenerateDISource_WhenMappersAreInaccessibleOrNested_ShouldSkipInaccessibleAndIncludeAccessible()
    {
        var privateMapper = new TypeMapping("Ns", "PrivMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "private");
        var protectedMapper = new TypeMapping("Ns", "ProtMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "protected");
        var privateProtectedMapper = new TypeMapping("Ns", "PrivProtMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "private protected");
        var fileMapper = new TypeMapping("Ns", "FileMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "file");
        var nestedInPrivateOuter = new TypeMapping(
            "Ns", "InnerMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "public",
            ContainingTypeDeclarations: new[] { "private partial class PrivateOuter" }.AsEquatableArray());
        var nestedInFileOuter = new TypeMapping(
            "Ns", "InnerFileMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "public",
            ContainingTypeDeclarations: new[] { "file partial class FileOuter" }.AsEquatableArray());
        var nestedInProtectedOuter = new TypeMapping(
            "Ns", "InnerProtMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "public",
            ContainingTypeDeclarations: new[] { "protected partial class ProtOuter" }.AsEquatableArray());
        var nestedInProtectedInternalOuter = new TypeMapping(
            "Ns", "InnerProtIntMapper", false, EquatableArray<MethodMapping>.Empty, Accessibility: "internal",
            ContainingTypeDeclarations: new[] { "protected internal partial class ProtIntOuter" }.AsEquatableArray());
        var duplicateProtInt = nestedInProtectedInternalOuter;

        var mappings = ImmutableArray.Create(
            privateMapper,
            protectedMapper,
            privateProtectedMapper,
            fileMapper,
            nestedInPrivateOuter,
            nestedInFileOuter,
            nestedInProtectedOuter,
            nestedInProtectedInternalOuter,
            duplicateProtInt);

        var source = DependencyInjectionEmitter.GenerateDISource(mappings, new DiRegistrationOptions(true, "App", HasIServiceCollection: true))!;

        source.Should().NotContain("PrivMapper");
        source.Should().NotContain("ProtMapper");
        source.Should().NotContain("PrivProtMapper");
        source.Should().NotContain("FileMapper");
        source.Should().NotContain("InnerMapper");
        source.Should().NotContain("InnerFileMapper");
        source.Should().NotContain("InnerProtMapper");
        source.Should().Contain("services.TryAddSingleton<global::Ns.ProtIntOuter.InnerProtIntMapper>();");
        source.Split("InnerProtIntMapper").Length.Should().Be(2, "duplicate registrations must be suppressed");
    }

    [Fact]
    public void GenerateDISource_WhenCustomNameIsSymbolsOnly_ShouldFallbackToDefaultNames()
    {
        var opts = new DiRegistrationOptions(
            HasAttribute: true,
            AssemblyName: "123.App",
            MethodName: "---",
            ClassName: "   ",
            Lifetime: 0,
            IsPublic: true,
            HasIServiceCollection: true);

        var src = DependencyInjectionEmitter.GenerateDISource(ImmutableArray<TypeMapping>.Empty, opts)!;
        src.Should().Contain("public static class _123AppMapperServiceCollectionExtensions");
        src.Should().Contain("public static IServiceCollection Add_123AppMappers(this IServiceCollection services)");
    }

    [Fact]
    public void EmitDIRegistration_WhenInvokedEndToEndWithCustomOptionsAndNullServices_ShouldCompileAndGuardNull()
    {
        string source = @"
using System;
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration(
    ClassName = ""CustomMapperRegExtensions"",
    MethodName = ""AddScopedAppMappers"",
    Lifetime = MapperServiceLifetime.Scoped,
    IsPublic = false)]
[assembly: MapperDefaults(StrictMapping = false, EnumMappingStrategy = EnumMappingStrategy.ByValue, EnumIgnoreCase = true)]
" + ServiceCollectionStubs + @"
namespace AppTest
{
    public enum S { A = 1, B = 2 }
    public enum D { A = 1 }
    public class Src { public S Status { get; set; } public int Extra { get; set; } }
    public class Dst { public S Status { get; set; } }

    [Mapper]
    public partial interface IContractlessMapper
    {
        Dst Map(Src s);
    }

    public static class Runner
    {
        public static bool VerifyNullGuardThrows()
        {
            try
            {
                global::EricksonLopez.Mapper.CustomMapperRegExtensions.AddScopedAppMappers(null!);
                return false;
            }
            catch (ArgumentNullException)
            {
                return true;
            }
        }
    }
}
";
        var tree = CSharpSyntaxTree.ParseText(source, path: "CustomDi.cs");
        var comp = CSharpCompilation.Create(
            "99-hyphen.app",
            new[] { tree },
            BaseReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new MapperGenerator());
        driver = driver.RunGeneratorsAndUpdateCompilation(comp, out var outComp, out var genDiags);
        genDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();

        var diTree = outComp.SyntaxTrees.Single(t => t.FilePath.EndsWith("CustomMapperRegExtensions.g.cs", StringComparison.Ordinal));
        var diCode = diTree.ToString();
        diCode.Should().Contain("internal static class CustomMapperRegExtensions");
        diCode.Should().Contain("AddScopedAppMappers");
        diCode.Should().Contain("TryAddScoped<global::AppTest.IContractlessMapper, global::AppTest.ContractlessMapperImpl>()");

        using var ms = new System.IO.MemoryStream();
        var emit = outComp.Emit(ms);
        emit.Success.Should().BeTrue();
        ms.Position = 0;
        var asm = System.Reflection.Assembly.Load(ms.ToArray());
        var runner = asm.GetType("AppTest.Runner")!;
        ((bool)runner.GetMethod("VerifyNullGuardThrows")!.Invoke(null, null)!).Should().BeTrue();
    }
}
