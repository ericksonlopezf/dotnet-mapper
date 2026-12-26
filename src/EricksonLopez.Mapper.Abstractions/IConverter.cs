// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mapper;

/// <summary>
/// Defines a custom converter that maps a source instance to a destination instance.
/// </summary>
/// <remarks>
/// Implement this contract to supply custom transformation logic for a specific source and destination type pair.
/// Supports contravariance on <typeparamref name="TSource"/> and covariance on <typeparamref name="TDestination"/>,
/// allowing an <see cref="IConverter{TSource, TDestination}"/> accepting a base source type and returning a derived
/// destination type to be assigned where a derived source type and base destination type are expected.
/// </remarks>
/// <typeparam name="TSource">The contravariant source type to convert from.</typeparam>
/// <typeparam name="TDestination">The covariant destination type to convert to.</typeparam>
public interface IConverter<in TSource, out TDestination>
{
    /// <summary>
    /// Converts the specified source instance to an instance of <typeparamref name="TDestination"/>.
    /// </summary>
    /// <param name="source">The source instance to convert.</param>
    /// <returns>The converted instance of <typeparamref name="TDestination"/>.</returns>
    TDestination Convert(TSource source);
}





