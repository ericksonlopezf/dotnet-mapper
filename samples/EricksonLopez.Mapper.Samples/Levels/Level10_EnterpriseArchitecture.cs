// Copyright © Erickson Lopez. MIT License.
using System;
using System.Text.Json;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Mapper.Samples.Support;
using EricksonLopez.Result;
using Microsoft.Extensions.DependencyInjection;

namespace EricksonLopez.Mapper.Samples.Levels;

public sealed class Level10_EnterpriseArchitecture : ILevel
{
    public int LevelNumber => 10;

    public string Title => "Enterprise Reference Architecture";

    public async Task RunAsync()
    {
        Console.WriteLine("========================================================================");
        Console.WriteLine("  Level 10: Enterprise Reference Architecture");
        Console.WriteLine("========================================================================");

        var services = new ServiceCollection();
        services.AddSingleton<IConverter<LegacyUserRecord, ModernUserRecord>, DefaultLegacyUserConverter>();
        services.AddEricksonLopezMapperSamplesMappers();
        services.AddSingleton<IUserPersistenceStore, InMemoryUserPersistenceStore>();
        services.AddSingleton<EnterpriseProfileQueryHandler>();

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });

        var handler = provider.GetRequiredService<EnterpriseProfileQueryHandler>();
        Result<EnterpriseUserResponse> responseResult = await handler.HandleAsync(Guid.NewGuid()).ConfigureAwait(false);

        if (responseResult.IsFailure)
        {
            throw new InvalidOperationException($"Handler returned unexpected failure: {responseResult.Error.Code}");
        }

        string httpJson = JsonSerializer.Serialize(
            responseResult.Value,
            ShowcaseJsonContext.Default.EnterpriseUserResponse);

        Console.WriteLine($"  Clean Architecture Flow : Persistence -> Domain [MapFactory] -> Presentation DTO");
        Console.WriteLine($"  Sealed Credential Guard : InternalSecretHash excluded via [MapIgnoreSource]");
        Console.WriteLine($"  AOT HTTP Response JSON  : {httpJson}");
        Console.WriteLine();
    }
}

/// <summary>Domain aggregate root protecting invariants via static factory reconstitution.</summary>
public sealed class EnterpriseUserAggregate
{
    public Guid Id { get; }
    public string Email { get; }
    public string InternalSecretHash { get; }

    private EnterpriseUserAggregate(Guid id, string email, string internalSecretHash)
    {
        Id = id;
        Email = email;
        InternalSecretHash = internalSecretHash;
    }

    /// <summary>Reconstitutes an aggregate from persistence state.</summary>
    public static EnterpriseUserAggregate Reconstitute(Guid id, string email, string internalSecretHash)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("User id cannot be empty.", nameof(id));
        }

        return new EnterpriseUserAggregate(id, email.Trim().ToLowerInvariant(), internalSecretHash);
    }
}

/// <summary>Infrastructure persistence record.</summary>
public sealed record EnterpriseUserRecord(Guid Id, string Email, string InternalSecretHash);

/// <summary>Presentation HTTP response DTO (AOT JSON serializable).</summary>
public sealed record EnterpriseUserResponse(Guid Id, string Email);

/// <summary>Application/Infrastructure mapper bridging persistence, domain, and presentation.</summary>
[Mapper]
public partial class EnterpriseUserMapper
{
    /// <summary>Reconstitutes a domain aggregate from persistence via <c>[MapFactory]</c>.</summary>
    [MapFactory(nameof(EnterpriseUserAggregate.Reconstitute))]
    public partial EnterpriseUserAggregate Reconstitute(EnterpriseUserRecord record);

    /// <summary>Projects domain aggregate to public DTO while sealing <c>InternalSecretHash</c>.</summary>
    [MapIgnoreSource(nameof(EnterpriseUserAggregate.InternalSecretHash))]
    public partial EnterpriseUserResponse ToResponse(EnterpriseUserAggregate aggregate);
}

/// <summary>Application persistence port.</summary>
public interface IUserPersistenceStore
{
    /// <summary>Loads a user record asynchronously.</summary>
    Task<Result<EnterpriseUserRecord>> LoadByIdAsync(Guid id);
}

/// <summary>Deterministic in-memory persistence adapter.</summary>
public sealed class InMemoryUserPersistenceStore : IUserPersistenceStore
{
    public Task<Result<EnterpriseUserRecord>> LoadByIdAsync(Guid id)
        => Task.FromResult(Result<EnterpriseUserRecord>.Success(
            new EnterpriseUserRecord(id, "Architect@EricksonLopez.Dev", "argon2id$sealed")));
}

/// <summary>Application query handler composing persistence, domain reconstitution, and DTO projection.</summary>
public sealed class EnterpriseProfileQueryHandler
{
    private readonly IUserPersistenceStore _store;
    private readonly EnterpriseUserMapper _mapper;

    /// <summary>Initializes the handler with injected dependencies.</summary>
    public EnterpriseProfileQueryHandler(IUserPersistenceStore store, EnterpriseUserMapper mapper)
    {
        _store = store;
        _mapper = mapper;
    }

    public Task<Result<EnterpriseUserResponse>> HandleAsync(Guid id)
        => _store.LoadByIdAsync(id)
            .MapAsync(_mapper.Reconstitute)
            .MapAsync(_mapper.ToResponse);
}
