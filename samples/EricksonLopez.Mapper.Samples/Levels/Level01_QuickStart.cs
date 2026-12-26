// Copyright © Erickson Lopez. MIT License.
using System;
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level01_QuickStart : ILevel
{
    public int LevelNumber => 1;

    public string Title => "Quick Start";

    public Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 01: Quick Start");
        Console.WriteLine("========================================================================");

        var order = new QuickOrder
        {
            Id = Guid.NewGuid(),
            Customer = new QuickCustomer
            {
                Address = new QuickAddress { City = "San Francisco" }
            },
            TotalAmount = 499.95m
        };

        var mapper = new QuickOrderMapper();
        QuickOrderSummaryDto summary = mapper.ToDto(order);

        if (summary.Id != order.Id ||
            summary.City != "San Francisco" ||
            summary.Amount != 499.95m)
        {
            throw new InvalidOperationException("QuickStart mapping produced unexpected values.");
        }

        Console.WriteLine($"  Mapped Order {summary.Id} -> City='{summary.City}', Amount={summary.Amount:C}");
        Console.WriteLine();
        return Task.CompletedTask;
    }
}

/// <summary>Quick Start source order.</summary>
public sealed class QuickOrder
{
    public Guid Id { get; set; }
    public QuickCustomer Customer { get; set; } = new();
    public decimal TotalAmount { get; set; }
}

/// <summary>Quick Start nested customer.</summary>
public sealed class QuickCustomer
{
    public QuickAddress Address { get; set; } = new();
}

/// <summary>Quick Start nested address.</summary>
public sealed class QuickAddress
{
    public string City { get; set; } = string.Empty;
}

/// <summary>Quick Start destination DTO.</summary>
public sealed class QuickOrderSummaryDto
{
    public Guid Id { get; set; }
    public string City { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

/// <summary>Quick Start compile-time mapper.</summary>
[Mapper]
public partial class QuickOrderMapper
{
    /// <summary>Maps a <see cref="QuickOrder"/> to a <see cref="QuickOrderSummaryDto"/>.</summary>
    [MapProperty("Customer.Address.City", nameof(QuickOrderSummaryDto.City))]
    [MapProperty(nameof(QuickOrder.TotalAmount), nameof(QuickOrderSummaryDto.Amount))]
    public partial QuickOrderSummaryDto ToDto(QuickOrder source);
}
