// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mapper;

/// <summary>
/// Excludes a property, field, or constructor parameter from participating in mapping operations when declared directly on the model member.
/// </summary>
/// <remarks>
/// Can be placed directly on source or destination model members (including overridden members) to exclude them across all mappers.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false, Inherited = true)]
public sealed class MapperIgnoreAttribute : Attribute
{
}
