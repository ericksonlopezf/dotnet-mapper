// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mapper.Abstractions.Tests;

/// <summary>
/// Standalone deterministic mutation-gate tests targeting default property initializers
/// and whitespace argument guards across <see cref="MapperAttribute"/>, <see cref="MapFactoryAttribute"/>,
/// and <see cref="MapIgnoreAttribute"/> without parameterized xUnit Theory or FsCheck discovery indirection.
/// </summary>
public sealed class AbstractionsMutation95GateTests
{
    private const string ExpectedWhitespaceMessagePrefix = "Value cannot be null or whitespace.";

    [Fact]
    public void MapperAttribute_DefaultConstructor_InitializesStrictMappingToTrue()
    {
        var attribute = new MapperAttribute();

        attribute.StrictMapping.Should().BeTrue();
    }

    [Fact]
    public void MapperAttribute_RepeatedFreshInstances_PreserveDefaultStrictMappingTrue()
    {
        for (var i = 0; i < 4000; i++)
        {
            var fresh = new MapperAttribute();
            if (!fresh.StrictMapping)
            {
                Assert.Fail("MapperAttribute.StrictMapping must default to true.");
            }
        }

        var overridden = new MapperAttribute { StrictMapping = false };
        overridden.StrictMapping.Should().BeFalse();

        var subsequent = new MapperAttribute();
        subsequent.StrictMapping.Should().BeTrue();
    }

    [Fact]
    public void MapFactoryAttribute_EmptyString_ThrowsArgumentExceptionWithExactMessageAndParamName()
    {
        var exception = Assert.Throws<ArgumentException>(() => new MapFactoryAttribute(string.Empty));

        exception.GetType().Should().Be(typeof(ArgumentException));
        exception.ParamName.Should().Be("methodName");
        exception.Message.Should().StartWith(ExpectedWhitespaceMessagePrefix);
    }

    [Fact]
    public void MapFactoryAttribute_WhitespaceOnlyStrings_ThrowArgumentExceptionWithExactMessageAndParamName()
    {
        string[] inputs = [" ", "   ", "\t", "\r\n", " \t\n "];

        foreach (var input in inputs)
        {
            var exception = Assert.Throws<ArgumentException>(() => new MapFactoryAttribute(input));
            exception.GetType().Should().Be(typeof(ArgumentException));
            exception.ParamName.Should().Be("methodName");
            exception.Message.Should().StartWith(ExpectedWhitespaceMessagePrefix);
        }
    }

    [Fact]
    public void MapIgnoreAttribute_EmptyString_ThrowsArgumentExceptionWithExactMessageAndParamName()
    {
        var exception = Assert.Throws<ArgumentException>(() => new MapIgnoreAttribute(string.Empty));

        exception.GetType().Should().Be(typeof(ArgumentException));
        exception.ParamName.Should().Be("destinationName");
        exception.Message.Should().StartWith(ExpectedWhitespaceMessagePrefix);
    }

    [Fact]
    public void MapIgnoreAttribute_WhitespaceOnlyStrings_ThrowArgumentExceptionWithExactMessageAndParamName()
    {
        string[] inputs = [" ", "    ", "\t", "\r\n", " \t "];

        foreach (var input in inputs)
        {
            var exception = Assert.Throws<ArgumentException>(() => new MapIgnoreAttribute(input));
            exception.GetType().Should().Be(typeof(ArgumentException));
            exception.ParamName.Should().Be("destinationName");
            exception.Message.Should().StartWith(ExpectedWhitespaceMessagePrefix);
        }
    }

    [Fact]
    public void AttributeContracts_SustainedVerificationAcrossGuardsAndDefaults_EnforcesAllInvariants()
    {
        for (var i = 0; i < 250; i++)
        {
            var mapper = new MapperAttribute();
            Assert.True(mapper.StrictMapping);

            var factoryEmpty = Assert.Throws<ArgumentException>(() => new MapFactoryAttribute(string.Empty));
            Assert.Equal("methodName", factoryEmpty.ParamName);
            Assert.StartsWith(ExpectedWhitespaceMessagePrefix, factoryEmpty.Message, StringComparison.Ordinal);

            var factorySpaces = Assert.Throws<ArgumentException>(() => new MapFactoryAttribute("   "));
            Assert.Equal("methodName", factorySpaces.ParamName);
            Assert.StartsWith(ExpectedWhitespaceMessagePrefix, factorySpaces.Message, StringComparison.Ordinal);

            var ignoreEmpty = Assert.Throws<ArgumentException>(() => new MapIgnoreAttribute(string.Empty));
            Assert.Equal("destinationName", ignoreEmpty.ParamName);
            Assert.StartsWith(ExpectedWhitespaceMessagePrefix, ignoreEmpty.Message, StringComparison.Ordinal);

            var ignoreSpaces = Assert.Throws<ArgumentException>(() => new MapIgnoreAttribute("   "));
            Assert.Equal("destinationName", ignoreSpaces.ParamName);
            Assert.StartsWith(ExpectedWhitespaceMessagePrefix, ignoreSpaces.Message, StringComparison.Ordinal);
        }

        new MapFactoryAttribute("Create").MethodName.Should().Be("Create");
        new MapIgnoreAttribute("AuditTrail").DestinationName.Should().Be("AuditTrail");
    }
}
