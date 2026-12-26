// Copyright © Erickson Lopez. MIT License.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mapper.Abstractions.Tests;

public class AbiAndCompatibilityTests
{
    private static readonly byte[] ExpectedPublicKeyToken = { 0xf3, 0xa2, 0x87, 0x78, 0x5b, 0x28, 0x18, 0xa1 };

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

    [Fact]
    public void AbstractionsAssembly_WhenInspectedForAbiAndStrongName_ShouldMeetContracts()
    {
        var asm = typeof(MapperAttribute).Assembly;
        var publicTypes = asm.GetExportedTypes().OrderBy(t => t.FullName, StringComparer.Ordinal).ToList();

        publicTypes.Should().NotBeEmpty();

        // Strong-name PublicKeyToken ABI check
        byte[]? token = asm.GetName().GetPublicKeyToken();
        token.Should().NotBeNull();
        token.Should().Equal(ExpectedPublicKeyToken);

        // 100% of custom attributes must be sealed for ABI isolation
        var unsealedAttributes = publicTypes
            .Where(t => typeof(Attribute).IsAssignableFrom(t) && !t.IsSealed)
            .Select(t => t.FullName)
            .ToList();
        unsealedAttributes.Should().BeEmpty();

        // IConverter<in, out> must expose a single Convert method
        var converterType = typeof(IConverter<,>);
        converterType.IsInterface.Should().BeTrue();
        var methods = converterType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        methods.Should().ContainSingle().Which.Name.Should().Be(nameof(IConverter<object, object>.Convert));

        // PublicAPI.Unshipped.txt must have zero entries and all exported types must be in PublicAPI.Shipped.txt
        string root = FindRepoRoot();
        string shippedPath = Path.Combine(root, "src", "EricksonLopez.Mapper.Abstractions", "PublicAPI.Shipped.txt");
        string unshippedPath = Path.Combine(root, "src", "EricksonLopez.Mapper.Abstractions", "PublicAPI.Unshipped.txt");

        var shippedLines = File.ReadAllLines(shippedPath)
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith('#'))
            .ToList();
        var unshippedLines = File.ReadAllLines(unshippedPath)
            .Where(l => !string.IsNullOrWhiteSpace(l) && !l.StartsWith('#'))
            .ToList();

        unshippedLines.Should().BeEmpty("all v3.0.0 Abstractions public APIs must be shipped");

        foreach (var type in publicTypes)
        {
            string searchName = type.IsGenericTypeDefinition
                ? $"{type.Namespace}.{type.Name.Split('`')[0]}<"
                : $"{type.Namespace}.{type.Name}";
            shippedLines.Should().Contain(l => l.Contains(searchName, StringComparison.Ordinal), $"exported type {type.FullName} must be in PublicAPI.Shipped.txt");
        }
    }
}
