// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mapper.IntegrationTests;

public class Wave0PackagingAndComplianceTests
{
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
        throw new InvalidOperationException("Could not locate repository root containing EricksonLopez.Mapper.slnx.");
    }

    private static (int ExitCode, string Output) RunDotnet(string arguments, string workingDirectory)
    {
        var psi = new ProcessStartInfo("dotnet", arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        psi.Environment["DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER"] = "1";

        var sb = new StringBuilder();
        using var proc = new Process { StartInfo = psi };
        proc.OutputDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
        proc.Start();
        proc.BeginOutputReadLine();
        proc.BeginErrorReadLine();
        bool exited = proc.WaitForExit(120_000);
        if (!exited)
        {
            try { proc.Kill(entireProcessTree: true); } catch { }
            throw new TimeoutException($"dotnet {arguments} timed out after 120s.");
        }
        lock (sb)
        {
            return (proc.ExitCode, sb.ToString());
        }
    }

    [Fact]
    public void PKG_001_SEC_004_FullStrongNameKeypairAndCanonicalPublicKeyToken()
    {
        string root = FindRepoRoot();
        string snkPath = Path.Combine(root, "EricksonLopez.snk");

        File.Exists(snkPath).Should().BeTrue("canonical full .snk keypair must exist in repository root under SNK-STANDARD-2A");
        byte[] snkBytes = File.ReadAllBytes(snkPath);
        snkBytes.Length.Should().BeGreaterThanOrEqualTo(596);
        snkBytes[0].Should().Be(0x07);
        snkBytes[1].Should().Be(0x02);
        snkBytes[2].Should().Be(0x00);
        snkBytes[3].Should().Be(0x00);

        string props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
        props.Should().Contain("<PublicSign>false</PublicSign>");
        props.Should().Contain("EricksonLopez.snk");

        byte[]? token = typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.GetName().GetPublicKeyToken();
        token.Should().NotBeNull();
        token!.Length.Should().Be(8);
        Convert.ToHexStringLower(token).Should().Be("f3a287785b2818a1");
    }

    [Fact]
    public void SEC_001_CI_001_NoSecuritySuppressionsAndVersionManifestValid()
    {
        string root = FindRepoRoot();

        string props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
        string benchmarks = File.ReadAllText(Path.Combine(root, "benchmarks", "EricksonLopez.Mapper.Benchmarks", "EricksonLopez.Mapper.Benchmarks.csproj"));

        foreach (string code in new[] { "NU1901", "NU1902", "NU1903", "NU1904" })
        {
            props.Should().NotContain(code);
            benchmarks.Should().NotContain(code);
        }

        string manifest = File.ReadAllText(Path.Combine(root, ".release-please-manifest.json"));
        manifest.Should().MatchRegex("\"[2-9]\\d*\\.\\d+\\.\\d+\"");
    }

    [Fact]
    public void PublicApiCompatibility_WhenExportedAbstractionsTypesInspected_ShouldBeInPublicApiShipped()
    {
        string root = FindRepoRoot();
        string shipped = File.ReadAllText(Path.Combine(root, "src", "EricksonLopez.Mapper.Abstractions", "PublicAPI.Shipped.txt"));

        var exportedTypes = typeof(EricksonLopez.Mapper.MapperAttribute).Assembly.GetExportedTypes();
        exportedTypes.Should().NotBeEmpty();

        foreach (var type in exportedTypes)
        {
            string searchName = type.IsGenericTypeDefinition
                ? $"{type.Namespace}.{type.Name.Split('`')[0]}<"
                : $"{type.Namespace}.{type.Name}";
            shipped.Should().Contain(searchName, $"exported type {type.FullName} must be tracked in PublicAPI.Shipped.txt");
        }
    }

    [Fact]
    public void PKG_002_PKG_003_PackedNuGetPackagesHaveAnalyzersAndZeroRoslynRuntimeDllLeakage()
    {
        string root = FindRepoRoot();
        string outDir = Path.Combine(Path.GetTempPath(), $"ELM_PackCheck_{Guid.NewGuid():N}");
        Directory.CreateDirectory(outDir);

        string[] srcProjects =
        {
            Path.Combine(root, "src", "EricksonLopez.Mapper", "EricksonLopez.Mapper.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.Abstractions", "EricksonLopez.Mapper.Abstractions.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.Analyzers", "EricksonLopez.Mapper.Analyzers.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.DomainPrimitives", "EricksonLopez.Mapper.DomainPrimitives.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.Generator", "EricksonLopez.Mapper.Generator.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.Mapster", "EricksonLopez.Mapper.Mapster.csproj"),
            Path.Combine(root, "src", "EricksonLopez.Mapper.Result", "EricksonLopez.Mapper.Result.csproj")
        };

        try
        {
            foreach (string proj in srcProjects)
            {
                var (code, output) = RunDotnet($"pack \"{proj}\" --no-build --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false -c Release -o \"{outDir}\" --nologo -v minimal", root);
                if (code != 0)
                {
                    (code, output) = RunDotnet($"pack \"{proj}\" --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false -c Release -o \"{outDir}\" --nologo -v minimal", root);
                }
                code.Should().Be(0, $"dotnet pack failed for {proj}:\n{output}");
            }

            string[] nupkgs = Directory.GetFiles(outDir, "*.nupkg");
            nupkgs.Should().HaveCount(7);

            foreach (string pkgPath in nupkgs)
            {
                using var archive = ZipFile.OpenRead(pkgPath);
                var entryNames = archive.Entries.Select(e => e.FullName).ToList();

                // Zero Roslyn or MEF runtime DLL leakage in any package
                entryNames.Should().NotContain(e =>
                    e.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                    (e.Contains("Microsoft.CodeAnalysis", StringComparison.OrdinalIgnoreCase) ||
                     e.Contains("System.Composition", StringComparison.OrdinalIgnoreCase)),
                    $"package {Path.GetFileName(pkgPath)} leaked Roslyn/MEF runtime assemblies");

                // Pure net10.0 LTS floor: zero legacy lib/net8.0, lib/net9.0, or lib/netstandard2.0 entries in any package
                entryNames.Should().NotContain(e =>
                    e.StartsWith("lib/net8.0/", StringComparison.OrdinalIgnoreCase) ||
                    e.StartsWith("lib/net9.0/", StringComparison.OrdinalIgnoreCase) ||
                    e.StartsWith("lib/netstandard2.0/", StringComparison.OrdinalIgnoreCase),
                    $"package {Path.GetFileName(pkgPath)} must not ship legacy lib/net8.0, lib/net9.0, or lib/netstandard2.0 assets");

                // Non-empty <description> in .nuspec
                var nuspecEntry = archive.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
                using var stream = nuspecEntry.Open();
                var doc = XDocument.Load(stream);
                string? desc = doc.Descendants().FirstOrDefault(x => x.Name.LocalName == "description")?.Value;
                desc.Should().NotBeNullOrWhiteSpace($"package {Path.GetFileName(pkgPath)} must have a description");

                string fileName = Path.GetFileName(pkgPath);
                if (fileName.StartsWith("EricksonLopez.Mapper.3.", StringComparison.OrdinalIgnoreCase))
                {
                    entryNames.Should().Contain("analyzers/dotnet/cs/EricksonLopez.Mapper.Generator.dll");
                    entryNames.Should().Contain("analyzers/dotnet/cs/EricksonLopez.Mapper.Analyzers.dll");
                    entryNames.Should().Contain("lib/net10.0/_._");
                    entryNames.Should().NotContain(e => e.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) && e.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));
                }
                else if (fileName.StartsWith("EricksonLopez.Mapper.Generator.", StringComparison.OrdinalIgnoreCase))
                {
                    entryNames.Should().Contain("analyzers/dotnet/cs/EricksonLopez.Mapper.Generator.dll");
                    entryNames.Should().NotContain(e => e.StartsWith("lib/", StringComparison.OrdinalIgnoreCase));
                }
                else if (fileName.StartsWith("EricksonLopez.Mapper.Analyzers.", StringComparison.OrdinalIgnoreCase))
                {
                    entryNames.Should().Contain("analyzers/dotnet/cs/EricksonLopez.Mapper.Analyzers.dll");
                    entryNames.Should().NotContain(e => e.StartsWith("lib/", StringComparison.OrdinalIgnoreCase));
                }
                else
                {
                    entryNames.Should().Contain(e =>
                        e.StartsWith("lib/net10.0/", StringComparison.OrdinalIgnoreCase) &&
                        e.EndsWith(".dll", StringComparison.OrdinalIgnoreCase),
                        $"runtime package {fileName} must ship lib/net10.0/*.dll");
                }
            }
        }
        finally
        {
            try
            {
                if (Directory.Exists(outDir))
                {
                    Directory.Delete(outDir, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }
    }
}
