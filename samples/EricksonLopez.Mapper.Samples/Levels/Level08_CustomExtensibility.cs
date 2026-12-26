// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level08_CustomExtensibility : ILevel
{
    public int LevelNumber => 8;

    public string Title => "Custom Extensibility & Seam Replacement";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 08: Custom Extensibility & DI Seam Replacement");
        Console.WriteLine("========================================================================");

        var legacy = new LegacyUserRecord { FullName = "Erickson Lopez" };

        // 1. Stateless converter via [UseConverter(typeof(...))]
        var typeMapper = new TypeConverterUserMapper();
        ModernUserRecord mappedByType = typeMapper.Map(legacy);

        // 2. DI-injected converter via [UseConverter(nameof(_userConverter))]
        var services = new ServiceCollection();
        services.AddSingleton<IConverter<LegacyUserRecord, ModernUserRecord>, DefaultLegacyUserConverter>();
        services.AddSingleton<InjectedConverterUserMapper>();

        // Replace default converter seam cleanly in DI
        services.Replace(ServiceDescriptor.Singleton<IConverter<LegacyUserRecord, ModernUserRecord>, UppercaseLegacyUserConverter>());

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var injectedMapper = provider.GetRequiredService<InjectedConverterUserMapper>();
        ModernUserRecord mappedByReplacedSeam = injectedMapper.Map(legacy);

        // 3. Variance: IConverter<in BasePersonRecord, out DetailedPersonBadge> -> IConverter<EmployeePersonRecord, PersonBadge>
        IConverter<BasePersonRecord, DetailedPersonBadge> baseToDerived = new PersonBadgeConverter();
        IConverter<EmployeePersonRecord, PersonBadge> variantConverter = baseToDerived;
        PersonBadge badge = variantConverter.Convert(new EmployeePersonRecord("Ada Lovelace", "ENG"));

        if (mappedByType.FirstName != "Erickson" ||
            mappedByReplacedSeam.FirstName != "ERICKSON" ||
            badge.Label != "Ada Lovelace")
        {
            throw new InvalidOperationException("Custom extensibility validation failed.");
        }

        Console.WriteLine($"  [UseConverter(Type)]      : {mappedByType.FirstName} {mappedByType.LastName}");
        Console.WriteLine($"  DI Seam Replaced          : {mappedByReplacedSeam.FirstName} {mappedByReplacedSeam.LastName}");
        Console.WriteLine($"  IConverter<in, out> Var.  : {badge.Label}");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

/// <summary>Legacy user source model.</summary>
public sealed class LegacyUserRecord
{
    public string FullName { get; set; } = string.Empty;
}

/// <summary>Modernized user target model.</summary>
public sealed class ModernUserRecord
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}

/// <summary>Default <see cref="IConverter{TSource,TDestination}"/> splitting a full name.</summary>
public sealed class DefaultLegacyUserConverter : IConverter<LegacyUserRecord, ModernUserRecord>
{
    public ModernUserRecord Convert(LegacyUserRecord source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string[] parts = source.FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return new ModernUserRecord
        {
            FirstName = parts.Length > 0 ? parts[0] : string.Empty,
            LastName = parts.Length > 1 ? parts[1] : string.Empty
        };
    }
}

public sealed class UppercaseLegacyUserConverter : IConverter<LegacyUserRecord, ModernUserRecord>
{
    public ModernUserRecord Convert(LegacyUserRecord source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string[] parts = source.FullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return new ModernUserRecord
        {
            FirstName = parts.Length > 0 ? parts[0].ToUpperInvariant() : string.Empty,
            LastName = parts.Length > 1 ? parts[1].ToUpperInvariant() : string.Empty
        };
    }
}

/// <summary>Mapper delegating to a stateless converter type.</summary>
[Mapper]
public partial class TypeConverterUserMapper
{
    /// <summary>Maps via <see cref="DefaultLegacyUserConverter"/>.</summary>
    [UseConverter(typeof(DefaultLegacyUserConverter))]
    public partial ModernUserRecord Map(LegacyUserRecord source);
}

/// <summary>Mapper delegating to an injected <see cref="IConverter{TSource,TDestination}"/> field.</summary>
[Mapper]
public partial class InjectedConverterUserMapper
{
    private readonly IConverter<LegacyUserRecord, ModernUserRecord> _userConverter;

    public InjectedConverterUserMapper(IConverter<LegacyUserRecord, ModernUserRecord> userConverter)
    {
        _userConverter = userConverter ?? throw new ArgumentNullException(nameof(userConverter));
    }

    /// <summary>Maps via the injected <c>_userConverter</c> field.</summary>
    [UseConverter(nameof(_userConverter))]
    public partial ModernUserRecord Map(LegacyUserRecord source);
}

public record BasePersonRecord(string DisplayName);

/// <summary>Derived employee record.</summary>
public sealed record EmployeePersonRecord(string DisplayName, string Department) : BasePersonRecord(DisplayName);

/// <summary>Base badge output.</summary>
public record PersonBadge(string Label);

/// <summary>Derived detailed badge output.</summary>
public sealed record DetailedPersonBadge(string Label, int Length) : PersonBadge(Label);

/// <summary>Converter accepting base input and returning derived output.</summary>
public sealed class PersonBadgeConverter : IConverter<BasePersonRecord, DetailedPersonBadge>
{
    public DetailedPersonBadge Convert(BasePersonRecord source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new DetailedPersonBadge(source.DisplayName, source.DisplayName.Length);
    }
}
