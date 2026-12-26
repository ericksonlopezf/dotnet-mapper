// Copyright © Erickson Lopez. MIT License.
using System;
using System.Runtime.CompilerServices;
using EricksonLopez.DomainPrimitives;

namespace EricksonLopez.Mapper.DomainPrimitives;

/// <summary>
/// Provides conversion from an underlying value to an <see cref="IStrongId{TSelf, TValue}"/> instance.
/// </summary>
/// <typeparam name="TValue">The underlying value type.</typeparam>
/// <typeparam name="TStrongId">The strongly-typed identifier type.</typeparam>
public sealed class ValueToStrongIdConverter<TValue, TStrongId> : IConverter<TValue, TStrongId>
    where TStrongId : struct, IStrongId<TStrongId, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public TStrongId Convert(TValue source)
    {
        if (!typeof(TValue).IsValueType && Unsafe.As<TValue, object?>(ref source) is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        return TStrongId.Create(source);
    }
}
