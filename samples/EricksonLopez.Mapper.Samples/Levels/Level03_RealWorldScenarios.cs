// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level03_RealWorldScenarios : ILevel
{
    public int LevelNumber => 3;

    public string Title => "Real-World Domain Scenarios";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 03: Real-World Domain Scenarios");
        Console.WriteLine("========================================================================");

        var order = new DomainOrder
        {
            OrderId = Guid.NewGuid(),
            Channel = OrderChannel.Marketplace,
            OrderedAt = new DateTime(2026, 6, 15, 14, 30, 0, DateTimeKind.Unspecified),
            Region = new DomainRegion { Country = new DomainCountry { IsoCode = "US" } },
            LineArray =
            [
                new DomainOrderLine { Sku = "SKU-01", Quantity = 2, UnitPrice = 45.00m },
                new DomainOrderLine { Sku = "SKU-02", Quantity = 1, UnitPrice = 120.00m }
            ],
            Lines =
            [
                new DomainOrderLine { Sku = "SKU-01", Quantity = 2, UnitPrice = 45.00m },
                new DomainOrderLine { Sku = "SKU-02", Quantity = 1, UnitPrice = 120.00m }
            ],
            Tags = ["priority", "express", "priority"],
            Attributes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                ["warehouse"] = 4,
                ["zone"] = 12
            }
        };

        var mapper = new DomainOrderMapper();
        DomainOrderDto dto = mapper.MapOrder(order);

        if (dto.OrderId != order.OrderId.ToString() ||
            dto.Channel != "Marketplace" ||
            dto.OrderedDate != new DateOnly(2026, 6, 15) ||
            dto.OrderedOffset != new DateTimeOffset(2026, 6, 15, 14, 30, 0, TimeSpan.Zero) ||
            dto.CountryIso != "US" ||
            dto.Lines.Length != 2 ||
            dto.ImmutableLines.Length != 2 ||
            dto.UniqueTags.Count != 2 ||
            dto.FrozenTags.Count != 2 ||
            dto.FrozenAttributes["WAREHOUSE"] != 4L)
        {
            throw new InvalidOperationException("Real-world order mapping validation failed.");
        }

        Console.WriteLine($"  Order {dto.OrderId} [{dto.Channel}] Country={dto.CountryIso}");
        Console.WriteLine($"  Date={dto.OrderedDate}, UTC Offset={dto.OrderedOffset:O}");
        Console.WriteLine($"  Lines={dto.Lines.Length}, UniqueTags={dto.UniqueTags.Count}, FrozenAttrs={dto.FrozenAttributes.Count}");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

/// <summary>Order acquisition channel.</summary>
public enum OrderChannel
{
    /// <summary>Direct storefront.</summary>
    Direct,
    /// <summary>External marketplace.</summary>
    Marketplace
}

/// <summary>Country metadata.</summary>
public sealed class DomainCountry
{
    public string IsoCode { get; set; } = string.Empty;
}

/// <summary>Region wrapper.</summary>
public sealed class DomainRegion
{
    public DomainCountry Country { get; set; } = new();
}

/// <summary>Order line item entity.</summary>
public sealed class DomainOrderLine
{
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

/// <summary>Order line item DTO.</summary>
public sealed record DomainOrderLineDto(string Sku, long Quantity, decimal UnitPrice);

/// <summary>Domain order entity.</summary>
public sealed class DomainOrder
{
    public Guid OrderId { get; set; }
    public OrderChannel Channel { get; set; }
    public DateTime OrderedAt { get; set; }
    public DomainRegion Region { get; set; } = new();
    public DomainOrderLine[] LineArray { get; set; } = [];
    public List<DomainOrderLine> Lines { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public Dictionary<string, int> Attributes { get; set; } = new();
}

public sealed class DomainOrderDto
{
    public string OrderId { get; set; } = string.Empty;
    public string Channel { get; set; } = string.Empty;
    public DateOnly OrderedDate { get; set; }
    public DateTimeOffset OrderedOffset { get; set; }
    public string CountryIso { get; set; } = string.Empty;
    public DomainOrderLineDto[] Lines { get; set; } = [];
    public ImmutableArray<DomainOrderLineDto> ImmutableLines { get; set; }
    public HashSet<string> UniqueTags { get; set; } = new();
    public FrozenSet<string> FrozenTags { get; set; } = FrozenSet<string>.Empty;
    public FrozenDictionary<string, long> FrozenAttributes { get; set; } = FrozenDictionary<string, long>.Empty;
}

/// <summary>Domain order mapper linking nested sub-mappers and collection conversions.</summary>
[Mapper]
public partial class DomainOrderMapper
{
    /// <summary>Projects a <see cref="DomainOrder"/> into a <see cref="DomainOrderDto"/>.</summary>
    [MapProperty(nameof(DomainOrder.OrderedAt), nameof(DomainOrderDto.OrderedDate))]
    [MapProperty(nameof(DomainOrder.OrderedAt), nameof(DomainOrderDto.OrderedOffset))]
    [MapProperty("Region.Country.IsoCode", nameof(DomainOrderDto.CountryIso))]
    [MapProperty(nameof(DomainOrder.LineArray), nameof(DomainOrderDto.Lines))]
    [MapProperty(nameof(DomainOrder.Lines), nameof(DomainOrderDto.ImmutableLines))]
    [MapProperty(nameof(DomainOrder.Tags), nameof(DomainOrderDto.UniqueTags))]
    [MapProperty(nameof(DomainOrder.Tags), nameof(DomainOrderDto.FrozenTags))]
    [MapProperty(nameof(DomainOrder.Attributes), nameof(DomainOrderDto.FrozenAttributes))]
    public partial DomainOrderDto MapOrder(DomainOrder source);

    /// <summary>Companion sub-mapper for <see cref="DomainOrderLine"/>.</summary>
    public partial DomainOrderLineDto MapLine(DomainOrderLine source);
}
