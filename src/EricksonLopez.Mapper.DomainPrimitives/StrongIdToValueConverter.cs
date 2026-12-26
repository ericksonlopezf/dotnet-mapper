// Copyright © Erickson Lopez. MIT License.
using System;
using EricksonLopez.DomainPrimitives;

namespace EricksonLopez.Mapper.DomainPrimitives;

/// <summary>
/// Provides conversion from an <see cref="IStrongId{TSelf, TValue}"/> instance to its underlying value.
/// </summary>
/// <typeparam name="TStrongId">The strongly-typed identifier value type.</typeparam>
/// <typeparam name="TValue">The underlying value type.</typeparam>
public sealed class StrongIdToValueConverter<TStrongId, TValue> : IConverter<TStrongId, TValue>
    where TStrongId : struct, IStrongId<TStrongId, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    /// <inheritdoc/>
    public TValue Convert(TStrongId source) => source.Value;
}
