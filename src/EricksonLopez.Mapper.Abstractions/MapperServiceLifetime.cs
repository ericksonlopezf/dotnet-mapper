// Copyright © Erickson Lopez. MIT License.

namespace EricksonLopez.Mapper;

/// <summary>
/// Specifies the dependency injection service lifetime used when registering generated mappers.
/// </summary>
public enum MapperServiceLifetime
{
    /// <summary>
    /// Registers generated mappers as singletons (one shared instance per service provider).
    /// </summary>
    Singleton = 0,

    /// <summary>
    /// Registers generated mappers as scoped services (one instance per scope).
    /// </summary>
    Scoped = 1,

    /// <summary>
    /// Registers generated mappers as transient services (a new instance is created each time it is requested).
    /// </summary>
    Transient = 2
}
