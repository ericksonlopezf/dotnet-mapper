// Copyright © Erickson Lopez. MIT License.
using System;
using System.Text.Json;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Samples.Support;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level02_CompleteConfiguration : ILevel
{
    public int LevelNumber => 2;

    public string Title => "Complete Configuration & AOT Serialization";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 02: Complete Configuration & AOT Serialization");
        Console.WriteLine("========================================================================");

        // 1. Property renaming, exclusions, strict=false, [MapperIgnore], [MapNullFallback], [MapValue]
        var userEntity = new ConfigUserEntity
        {
            InternalKey = "usr-001",
            FirstName = "Ada",
            PasswordHash = "argon2id$redacted",
            InternalSessionToken = "secret-session",
            IsActive = true,
            RetryLimit = null,
            DiscountRate = null
        };

        var userMapper = new ConfiguredUserMapper();
        ConfigUserContract contract = userMapper.MapToContract(userEntity);

        if (contract.ExternalId != "usr-001" ||
            contract.RetryLimit != 3 ||
            contract.DiscountRate != 0.05m ||
            contract.Environment != "Production" ||
            !string.IsNullOrEmpty(contract.UnmappedNote))
        {
            throw new InvalidOperationException("ConfiguredUserMapper failed validation.");
        }

        // 2. [ValueObject] wrap & unwrap
        var customerId = new ConfigCustomerId(Guid.NewGuid());
        var account = new ConfigAccountEntity { Id = customerId, OwnerName = "Ada Lovelace" };
        var voMapper = new ConfigValueObjectMapper();
        ConfigAccountDto accountDto = voMapper.ToDto(account);
        ConfigAccountEntity roundTrip = voMapper.ToEntity(accountDto);

        if (accountDto.Id != customerId.Value || roundTrip.Id != customerId)
        {
            throw new InvalidOperationException("[ValueObject] wrap/unwrap mismatch.");
        }

        // 3. [EnumMappingStrategy] (ByName+IgnoreCase inherited from MapperDefaults & explicit ByValue), [MapEnumValue], [Flags]
        var enumMapper = new ConfigEnumMapper();
        TargetPaymentStatus byDefaults = enumMapper.MapInheritedByName(SourcePaymentStatus.authorized);
        TargetPaymentStatus byExplicitMap = enumMapper.MapWithExplicitOverrides(SourcePaymentStatus.Voided);
        TargetNumericRole byValue = enumMapper.MapByValue(SourceNumericRole.Administrator);
        TargetAccessPermissions mappedFlags = enumMapper.MapFlags(SourceAccessPermissions.Read | SourceAccessPermissions.Write);

        if (byDefaults != TargetPaymentStatus.Authorized ||
            byExplicitMap != TargetPaymentStatus.Cancelled ||
            byValue != TargetNumericRole.Administrator ||
            mappedFlags != (TargetAccessPermissions.Read | TargetAccessPermissions.Write))
        {
            throw new InvalidOperationException("Enum mapping strategy validation failed.");
        }

        // 4. Native AOT System.Text.Json serialization via JsonSerializerContext
        string json = JsonSerializer.Serialize(contract, ShowcaseJsonContext.Default.ConfigUserContract);
        ConfigUserContract? deserialized = JsonSerializer.Deserialize(json, ShowcaseJsonContext.Default.ConfigUserContract);

        if (deserialized is null || deserialized.ExternalId != contract.ExternalId)
        {
            throw new InvalidOperationException("Native AOT JSON round-trip failed.");
        }

        Console.WriteLine($"  Contract Mapped   : ExternalId={contract.ExternalId}, Retries={contract.RetryLimit}, Env={contract.Environment}");
        Console.WriteLine($"  ValueObject Mapped: CustomerId={roundTrip.Id.Value}");
        Console.WriteLine($"  Enum Strategies   : {byDefaults}, {byExplicitMap}, {byValue}, Flags={mappedFlags}");
        Console.WriteLine($"  AOT JSON Payload  : {json}");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

public sealed class ConfigUserEntity
{
    public string FirstName { get; set; } = string.Empty;
    public string InternalKey { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    [MapperIgnore]
    public string InternalSessionToken { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int? RetryLimit { get; set; }
    public decimal? DiscountRate { get; set; }
}

public sealed class ConfigUserContract
{
    public string FirstName { get; set; } = string.Empty;
    public string ExternalId { get; set; } = string.Empty;
    public string UnmappedNote { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int RetryLimit { get; set; }
    public decimal DiscountRate { get; set; }
    public string Environment { get; set; } = string.Empty;
    public DateTime MappedAtUtc { get; set; }
}

/// <summary>Configured mapper exercising [Mapper(StrictMapping = false)] and member attributes.</summary>
[Mapper(StrictMapping = false)]
public partial class ConfiguredUserMapper
{
    /// <summary>Maps a <see cref="ConfigUserEntity"/> to a <see cref="ConfigUserContract"/>.</summary>
    [MapProperty(nameof(ConfigUserEntity.InternalKey), nameof(ConfigUserContract.ExternalId))]
    [MapIgnoreSource(nameof(ConfigUserEntity.PasswordHash))]
    [MapIgnore(nameof(ConfigUserContract.UnmappedNote))]
    [MapNullFallback(nameof(ConfigUserContract.RetryLimit), "3")]
    [MapNullFallback(nameof(ConfigUserContract.DiscountRate), "0.05m")]
    [MapValue(nameof(ConfigUserContract.Environment), "\"Production\"")]
    [MapValue(nameof(ConfigUserContract.MappedAtUtc), "System.DateTime.UtcNow")]
    public partial ConfigUserContract MapToContract(ConfigUserEntity source);
}

/// <summary>Strongly-typed customer identifier marked with [ValueObject].</summary>
[ValueObject]
public readonly record struct ConfigCustomerId(Guid Value);

/// <summary>Account entity using a [ValueObject] identifier.</summary>
public sealed class ConfigAccountEntity
{
    public ConfigCustomerId Id { get; set; }
    public string OwnerName { get; set; } = string.Empty;
}

/// <summary>Account DTO exposing raw primitive identifier.</summary>
public sealed class ConfigAccountDto
{
    public Guid Id { get; set; }
    public string OwnerName { get; set; } = string.Empty;
}

/// <summary>ValueObject wrap/unwrap mapper.</summary>
[Mapper]
public partial class ConfigValueObjectMapper
{
    /// <summary>Unwraps <see cref="ConfigCustomerId"/> to <see cref="Guid"/>.</summary>
    public partial ConfigAccountDto ToDto(ConfigAccountEntity source);

    /// <summary>Wraps <see cref="Guid"/> into <see cref="ConfigCustomerId"/>.</summary>
    public partial ConfigAccountEntity ToEntity(ConfigAccountDto source);
}

/// <summary>Source payment status with lowercase casing.</summary>
public enum SourcePaymentStatus
{
    /// <summary>Authorized payment.</summary>
    authorized,
    /// <summary>Voided payment.</summary>
    Voided
}

/// <summary>Target payment status.</summary>
public enum TargetPaymentStatus
{
    /// <summary>Authorized status.</summary>
    Authorized,
    /// <summary>Cancelled status.</summary>
    Cancelled
}

/// <summary>Source role keyed by integer values.</summary>
public enum SourceNumericRole
{
    /// <summary>Guest role.</summary>
    Guest = 1,
    /// <summary>Admin role.</summary>
    Administrator = 99
}

/// <summary>Target role keyed by matching integer values.</summary>
public enum TargetNumericRole
{
    /// <summary>Guest role.</summary>
    Guest = 1,
    /// <summary>Admin role.</summary>
    Administrator = 99
}

/// <summary>Source flags enum.</summary>
[Flags]
public enum SourceAccessPermissions
{
    /// <summary>No access.</summary>
    None = 0,
    /// <summary>Read access.</summary>
    Read = 1,
    /// <summary>Write access.</summary>
    Write = 2
}

/// <summary>Target flags enum.</summary>
[Flags]
public enum TargetAccessPermissions
{
    /// <summary>No access.</summary>
    None = 0,
    /// <summary>Read access.</summary>
    Read = 1,
    /// <summary>Write access.</summary>
    Write = 2
}

[Mapper]
public partial class ConfigEnumMapper
{
    /// <summary>Maps using [assembly: MapperDefaults] (ByName + EnumIgnoreCase = true).</summary>
    [MapEnumValue(SourcePaymentStatus.Voided, TargetPaymentStatus.Cancelled)]
    public partial TargetPaymentStatus MapInheritedByName(SourcePaymentStatus source);

    /// <summary>Maps using explicit method-level [EnumMappingStrategy] and [MapEnumValue].</summary>
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapEnumValue(SourcePaymentStatus.Voided, TargetPaymentStatus.Cancelled)]
    public partial TargetPaymentStatus MapWithExplicitOverrides(SourcePaymentStatus source);

    /// <summary>Maps using numeric [EnumMappingStrategy(EnumMappingStrategy.ByValue)].</summary>
    [EnumMappingStrategy(EnumMappingStrategy.ByValue)]
    public partial TargetNumericRole MapByValue(SourceNumericRole source);

    /// <summary>Maps [Flags] enums using bitwise decomposition.</summary>
    public partial TargetAccessPermissions MapFlags(SourceAccessPermissions source);
}
