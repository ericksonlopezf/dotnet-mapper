// Copyright © Erickson Lopez. MIT License.
using System;
using System.Runtime.CompilerServices;
using EricksonLopez.DomainPrimitives;

namespace EricksonLopez.Mapper.DomainPrimitives;

/// <summary>
/// Provides conversion from a primitive value to an <see cref="IDomainPrimitive{TSelf, TValue}"/> instance.
/// </summary>
/// <typeparam name="TValue">The primitive value type.</typeparam>
/// <typeparam name="TPrimitive">The domain primitive type.</typeparam>
public sealed class ValueToDomainPrimitiveConverter<TValue, TPrimitive> : IConverter<TValue, TPrimitive>
    where TPrimitive : struct, IDomainPrimitive<TPrimitive, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    public TPrimitive Convert(TValue source)
    {
        if (!typeof(TValue).IsValueType && Unsafe.As<TValue, object?>(ref source) is null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        return TPrimitive.Create(source);
    }
}
