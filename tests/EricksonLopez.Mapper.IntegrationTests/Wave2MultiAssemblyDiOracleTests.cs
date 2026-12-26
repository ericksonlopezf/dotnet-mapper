// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace EricksonLopez.Mapper.IntegrationTests;

public class Wave2MultiAssemblyDiOracleTests
{
    private sealed class CollectibleLoadContext : AssemblyLoadContext
    {
        private readonly Dictionary<string, Assembly> _loadedByName = new(StringComparer.Ordinal);

        public CollectibleLoadContext() : base(isCollectible: true) { }

        public Assembly LoadFromBytes(byte[] peBytes)
        {
            using var ms = new MemoryStream(peBytes);
            var asm = LoadFromStream(ms);
            if (asm.GetName().Name is string name)
            {
                _loadedByName[name] = asm;
            }
            return asm;
        }

        protected override Assembly? Load(AssemblyName assemblyName)
        {
            if (assemblyName.Name != null && _loadedByName.TryGetValue(assemblyName.Name, out var asm))
            {
                return asm;
            }
            return null;
        }
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "EricksonLopez.Mapper.slnx")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root.");
    }

    private static IIncrementalGenerator CreateMapperGenerator()
    {
        string root = FindRepoRoot();
        string config =
#if DEBUG
            "Debug";
#else
            "Release";
#endif
        string genPath = Path.Combine(
            root, "src", "EricksonLopez.Mapper.Generator", "bin", config, "netstandard2.0", "EricksonLopez.Mapper.Generator.dll");

        if (!File.Exists(genPath))
        {
            string altConfig = config == "Release" ? "Debug" : "Release";
            genPath = Path.Combine(
                root, "src", "EricksonLopez.Mapper.Generator", "bin", altConfig, "netstandard2.0", "EricksonLopez.Mapper.Generator.dll");
        }

        var genAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(genPath);
        var genType = genAsm.GetType("EricksonLopez.Mapper.Generator.MapperGenerator")!;
        return (IIncrementalGenerator)Activator.CreateInstance(genType)!;
    }

    private static ImmutableArray<MetadataReference> BuildPlatformReferences()
    {
        var refs = new Dictionary<string, MetadataReference>(StringComparer.OrdinalIgnoreCase);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string tpa)
        {
            foreach (string path in tpa.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                {
                    string fileName = Path.GetFileName(path);
                    refs.TryAdd(fileName, MetadataReference.CreateFromFile(path));
                }
            }
        }

        foreach (var asmName in new[]
        {
            typeof(MapperAttribute).Assembly.GetName().Name!,
            typeof(IServiceCollection).Assembly.GetName().Name!,
            typeof(ServiceCollectionDescriptorExtensions).Assembly.GetName().Name!,
            typeof(ServiceCollection).Assembly.GetName().Name!
        })
        {
            string dllPath = Path.Combine(AppContext.BaseDirectory, $"{asmName}.dll");
            if (File.Exists(dllPath))
            {
                refs[$"{asmName}.dll"] = MetadataReference.CreateFromFile(dllPath);
            }
        }

        return refs.Values.ToImmutableArray();
    }

    private static (byte[] PeBytes, ImmutableArray<Diagnostic> AllDiagnostics) CompileWithGenerator(
        string assemblyName,
        string source,
        IEnumerable<MetadataReference> extraRefs,
        IIncrementalGenerator generator)
    {
        var refs = BuildPlatformReferences().AddRange(extraRefs);
        var syntaxTree = CSharpSyntaxTree.ParseText(source, path: $"{assemblyName}.cs");

        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { syntaxTree },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);

        using var ms = new MemoryStream();
        var emitResult = outputCompilation.Emit(ms);
        var allDiagnostics = genDiagnostics.AddRange(emitResult.Diagnostics);
        emitResult.Success.Should().BeTrue(
            $"Compilation of {assemblyName} failed: {string.Join(Environment.NewLine, allDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error))}");

        return (ms.ToArray(), allDiagnostics);
    }

    [Fact]
    public void DI_001_QG04_MultiAssemblyRegistration_ValidatesScopesPreventsDuplicatesAndSkipsInaccessibleMappers()
    {
        var generator = CreateMapperGenerator();

        string appSource = @"
using System;
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration(Lifetime = MapperServiceLifetime.Scoped)]

namespace Company.Application;

public interface ITenantContext
{
    string TenantId { get; }
}

public sealed class TenantContext : ITenantContext
{
    public string TenantId { get; } = Guid.NewGuid().ToString(""N"");
}

public class OrderEntity { public int Id { get; set; } }
public class OrderDto { public int Id { get; set; } public string TenantId { get; set; } = string.Empty; }

[Mapper]
public partial class AppOrderMapper
{
    private readonly ITenantContext _tenantContext;

    public AppOrderMapper(ITenantContext tenantContext)
    {
        _tenantContext = tenantContext;
    }

    [MapValue(""TenantId"", ""_tenantContext.TenantId"")]
    public partial OrderDto Map(OrderEntity source);
}
";

        string infraSource = @"
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration]

namespace Company.Infrastructure;

public class CustomerEntity { public string Name { get; set; } = string.Empty; }
public class CustomerDto { public string Name { get; set; } = string.Empty; }

[Mapper]
public partial class InfraCustomerMapper
{
    public partial CustomerDto Map(CustomerEntity source);
}

[Mapper]
internal partial class InternalInfraMapper
{
    public partial CustomerDto Map(CustomerEntity source);
}

public partial class OuterContainer
{
    [Mapper]
    private partial class HiddenNestedMapper
    {
        public partial CustomerDto Map(CustomerEntity source);
    }
}
";

        var (appBytes, appDiags) = CompileWithGenerator("Company.Application", appSource, Array.Empty<MetadataReference>(), generator);
        appDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        appDiags.Where(d => d.Id is "CS0121" or "CS0122").Should().BeEmpty();

        var (infraBytes, infraDiags) = CompileWithGenerator("Company.Infrastructure", infraSource, Array.Empty<MetadataReference>(), generator);
        infraDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        infraDiags.Where(d => d.Id is "CS0121" or "CS0122").Should().BeEmpty();

        string hostSource = @"
using EricksonLopez.Mapper;
using Microsoft.Extensions.DependencyInjection;

namespace Company.HostApi;

public static class HostBootstrap
{
    public static void RegisterAll(IServiceCollection services)
    {
        services.AddScoped<global::Company.Application.ITenantContext, global::Company.Application.TenantContext>();

        // Zero CS0121 ambiguity across assemblies, and TryAdd* prevents duplicates on repeat invocation.
        services.AddCompanyApplicationMappers();
        services.AddCompanyApplicationMappers();
        services.AddCompanyInfrastructureMappers();
    }
}
";
        var appRef = MetadataReference.CreateFromImage(appBytes);
        var infraRef = MetadataReference.CreateFromImage(infraBytes);

        var (hostBytes, hostDiags) = CompileWithGenerator("Company.HostApi", hostSource, new[] { appRef, infraRef }, generator);
        hostDiags.Where(d => d.Severity == DiagnosticSeverity.Error).Should().BeEmpty();
        hostDiags.Where(d => d.Id is "CS0121" or "CS0122").Should().BeEmpty();

        var alc = new CollectibleLoadContext();
        try
        {
            var appAsm = alc.LoadFromBytes(appBytes);
            var infraAsm = alc.LoadFromBytes(infraBytes);
            var hostAsm = alc.LoadFromBytes(hostBytes);

            var services = new ServiceCollection();
            var registerMethod = hostAsm.GetType("Company.HostApi.HostBootstrap")!.GetMethod("RegisterAll")!;
            registerMethod.Invoke(null, new object[] { services });

            var appOrderMapperType = appAsm.GetType("Company.Application.AppOrderMapper")!;
            var infraCustomerMapperType = infraAsm.GetType("Company.Infrastructure.InfraCustomerMapper")!;

            // TryAdd* idempotency: exactly 1 descriptor per mapper despite calling AddCompanyApplicationMappers twice.
            services.Count(d => d.ServiceType == appOrderMapperType).Should().Be(1);
            services.Count(d => d.ServiceType == infraCustomerMapperType).Should().Be(1);
            services.Single(d => d.ServiceType == appOrderMapperType).Lifetime.Should().Be(ServiceLifetime.Scoped);
            services.Single(d => d.ServiceType == infraCustomerMapperType).Lifetime.Should().Be(ServiceLifetime.Singleton);

            using var provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });

            using var scope1 = provider.CreateScope();
            using var scope2 = provider.CreateScope();

            var mapper1 = scope1.ServiceProvider.GetRequiredService(appOrderMapperType);
            var mapper2 = scope2.ServiceProvider.GetRequiredService(appOrderMapperType);
            ReferenceEquals(mapper1, mapper2).Should().BeFalse("Scoped mappers must produce distinct instances per scope");

            var orderEntityType = appAsm.GetType("Company.Application.OrderEntity")!;
            var orderEntity = Activator.CreateInstance(orderEntityType)!;
            orderEntityType.GetProperty("Id")!.SetValue(orderEntity, 77);
            var orderDto1 = appOrderMapperType.GetMethod("Map")!.Invoke(mapper1, new[] { orderEntity })!;
            var orderDto2 = appOrderMapperType.GetMethod("Map")!.Invoke(mapper2, new[] { orderEntity })!;

            string tenant1 = (string)orderDto1.GetType().GetProperty("TenantId")!.GetValue(orderDto1)!;
            string tenant2 = (string)orderDto2.GetType().GetProperty("TenantId")!.GetValue(orderDto2)!;
            tenant1.Should().NotBeNullOrWhiteSpace();
            tenant2.Should().NotBeNullOrWhiteSpace();
            tenant1.Should().NotBe(tenant2);

            var infra1 = provider.GetRequiredService(infraCustomerMapperType);
            var infra2 = provider.GetRequiredService(infraCustomerMapperType);
            ReferenceEquals(infra1, infra2).Should().BeTrue();
        }
        finally
        {
            alc.Unload();
        }
    }
}
