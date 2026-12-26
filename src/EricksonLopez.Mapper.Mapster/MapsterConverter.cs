// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using EricksonLopez.Mapper;
using Mapster;

namespace EricksonLopez.Mapper.Mapster;

/// <summary>
/// Provides an adapter that delegates object conversion to Mapster's mapping engine.
/// </summary>
/// <remarks>
/// Native AOT / Trimming Warning: Mapster uses reflection and dynamic code generation internally.
/// This adapter is not compatible with Native AOT or trimmed builds.
/// The package declares <c>IsAotCompatible=false</c> and <c>IsTrimmable=false</c> to document this constraint.
/// Use a source-generated <see cref="IConverter{TSource,TDestination}"/> for AOT scenarios.
/// </remarks>
/// <typeparam name="TSource">The source object type to convert from.</typeparam>
/// <typeparam name="TDestination">The destination object type to convert to.</typeparam>
public sealed class MapsterConverter<TSource, TDestination> : IConverter<TSource, TDestination>
{
    private const string AotWarningMessage = "Mapster uses reflection internally and is not compatible with AOT or trimmed builds.";
    private readonly TypeAdapterConfig _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="MapsterConverter{TSource, TDestination}"/> class with the specified Mapster configuration.
    /// </summary>
    /// <param name="config">The Mapster configuration instance to use for mapping.</param>
    /// <exception cref="ArgumentNullException"><paramref name="config"/> is <see langword="null"/>.</exception>
    [RequiresUnreferencedCode(AotWarningMessage)]
    [RequiresDynamicCode(AotWarningMessage)]
    public MapsterConverter(TypeAdapterConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public TDestination Convert(TSource source)
    {
        if (!typeof(TSource).IsValueType)
        {
            if (Unsafe.As<TSource, object?>(ref source) is null)
            {
                throw new ArgumentNullException(nameof(source));
            }
        }
        else if (Nullable.GetUnderlyingType(typeof(TSource)) is not null
                 && EqualityComparer<TSource>.Default.Equals(source, default!))
        {
            throw new ArgumentNullException(nameof(source));
        }

        return source.Adapt<TSource, TDestination>(_config)!;
    }
}
