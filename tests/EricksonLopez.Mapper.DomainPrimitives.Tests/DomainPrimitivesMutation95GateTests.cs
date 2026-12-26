// Copyright © Erickson Lopez. MIT License.
using System;
using AwesomeAssertions;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.DomainPrimitives.Validation;
using Xunit;

namespace EricksonLopez.Mapper.DomainPrimitives.Tests;

/// <summary>
/// Standalone deterministic mutation-gate tests verifying null-reference guard semantics
/// and value-type conversion contracts on <see cref="ValueToDomainPrimitiveConverter{TValue, TPrimitive}"/>
/// and <see cref="ValueToStrongIdConverter{TValue, TStrongId}"/>.
/// </summary>
public sealed class DomainPrimitivesMutation95GateTests
{
    private readonly record struct UncheckedTag(string Value) : IDomainPrimitive<UncheckedTag, string>
    {
        public bool IsDefault => string.IsNullOrEmpty(Value);

        public static string PrimitiveName => "UncheckedTag";

        public static UncheckedTag Create(string value) => new(value);

        public static bool TryCreate(string value, out UncheckedTag result, out PrimitiveError validationError)
        {
            result = new UncheckedTag(value);
            validationError = default;
            return true;
        }

        public int CompareTo(UncheckedTag other) => string.Compare(Value, other.Value, StringComparison.Ordinal);
    }

    private sealed class ReferenceKey : IComparable<ReferenceKey>, IEquatable<ReferenceKey>
    {
        public ReferenceKey(string code)
        {
            Code = code;
        }

        public string Code { get; }

        public int CompareTo(ReferenceKey? other)
            => other is null ? 1 : string.Compare(Code, other.Code, StringComparison.Ordinal);

        public bool Equals(ReferenceKey? other)
            => other is not null && string.Equals(Code, other.Code, StringComparison.Ordinal);

        public override bool Equals(object? obj) => Equals(obj as ReferenceKey);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Code);
    }

    private readonly record struct ReferenceKeyPrimitive(ReferenceKey Value) : IDomainPrimitive<ReferenceKeyPrimitive, ReferenceKey>
    {
        public bool IsDefault => Value is null;

        public static string PrimitiveName => "ReferenceKeyPrimitive";

        public static ReferenceKeyPrimitive Create(ReferenceKey value) => new(value);

        public static bool TryCreate(ReferenceKey value, out ReferenceKeyPrimitive result, out PrimitiveError validationError)
        {
            result = new ReferenceKeyPrimitive(value);
            validationError = default;
            return true;
        }

        public int CompareTo(ReferenceKeyPrimitive other)
        {
            if (Value is null)
            {
                return other.Value is null ? 0 : -1;
            }

            return Value.CompareTo(other.Value);
        }
    }

    private readonly record struct TenantCodeId(string Value) : IStrongId<TenantCodeId, string>
    {
        public bool IsDefault => string.IsNullOrEmpty(Value);

        public static string PrimitiveName => "TenantCodeId";

        public static TenantCodeId Empty => new(string.Empty);

        public static TenantCodeId Create() => new("DEFAULT");

        public static TenantCodeId Create(string value) => new(value);

        public static bool TryCreate(string value, out TenantCodeId result, out PrimitiveError validationError)
        {
            result = new TenantCodeId(value);
            validationError = default;
            return true;
        }

        public int CompareTo(TenantCodeId other) => string.Compare(Value, other.Value, StringComparison.Ordinal);
    }

    private readonly record struct RetryCount(int Value) : IDomainPrimitive<RetryCount, int>
    {
        public bool IsDefault => Value == 0;

        public static string PrimitiveName => "RetryCount";

        public static RetryCount Create(int value) => new(value);

        public static bool TryCreate(int value, out RetryCount result, out PrimitiveError validationError)
        {
            result = new RetryCount(value);
            validationError = default;
            return true;
        }

        public int CompareTo(RetryCount other) => Value.CompareTo(other.Value);
    }

    [Fact]
    public void Convert_NullStringOnValueToDomainPrimitiveConverter_ThrowsArgumentNullException()
    {
        var converter = new ValueToDomainPrimitiveConverter<string, UncheckedTag>();

        var exception = Assert.Throws<ArgumentNullException>(() => converter.Convert(null!));

        exception.ParamName.Should().Be("source");
    }

    [Fact]
    public void Convert_NullStringViaIConverterInterface_ThrowsArgumentNullException()
    {
        IConverter<string, UncheckedTag> converter = new ValueToDomainPrimitiveConverter<string, UncheckedTag>();

        var exception = Assert.Throws<ArgumentNullException>(() => converter.Convert(null!));

        exception.ParamName.Should().Be("source");
    }

    [Fact]
    public void Convert_NullCustomReferenceTypeOnValueToDomainPrimitiveConverter_ThrowsArgumentNullException()
    {
        var converter = new ValueToDomainPrimitiveConverter<ReferenceKey, ReferenceKeyPrimitive>();

        var exception = Assert.Throws<ArgumentNullException>(() => converter.Convert(null!));

        exception.ParamName.Should().Be("source");

        var valid = converter.Convert(new ReferenceKey("K-100"));
        valid.Value.Code.Should().Be("K-100");
    }

    [Fact]
    public void Convert_SustainedNullAndValidChecksAcrossReferenceAndValueTypes_EnforcesNullGuardDeterministically()
    {
        var primitiveConverter = new ValueToDomainPrimitiveConverter<string, UncheckedTag>();
        var strongIdConverter = new ValueToStrongIdConverter<string, TenantCodeId>();
        var intConverter = new ValueToDomainPrimitiveConverter<int, RetryCount>();

        for (var i = 0; i < 4000; i++)
        {
            var count = intConverter.Convert(i);
            if (count.Value != i)
            {
                Assert.Fail("Expected value-type domain primitive conversion to round-trip.");
            }
        }

        for (var i = 0; i < 250; i++)
        {
            var dpEx = Assert.Throws<ArgumentNullException>(() => primitiveConverter.Convert(null!));
            Assert.Equal("source", dpEx.ParamName);

            var sidEx = Assert.Throws<ArgumentNullException>(() => strongIdConverter.Convert(null!));
            Assert.Equal("source", sidEx.ParamName);
        }

        primitiveConverter.Convert("active").Value.Should().Be("active");
        strongIdConverter.Convert("TENANT-1").Value.Should().Be("TENANT-1");
        intConverter.Convert(0).Value.Should().Be(0);
    }
}
