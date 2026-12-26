// Copyright © Erickson Lopez. MIT License.
using System;

namespace EricksonLopez.Mapper;

/// <summary>
/// Instructs the source generator to emit Microsoft.Extensions.DependencyInjection extension methods registering all accessible non-static mappers.
/// </summary>
/// <remarks>
/// Applied at assembly level to generate an <c>Add{SanitizedAssemblyName}Mappers</c> extension method on <c>IServiceCollection</c>.
/// </remarks>
[AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
public sealed class GenerateMapperRegistrationAttribute : Attribute
{
    /// <summary>
    /// Gets or sets the custom extension method name. When <see langword="null"/> or whitespace, defaults to <c>Add{SanitizedAssemblyName}Mappers</c>.
    /// </summary>
    public string? MethodName { get; set; }

    /// <summary>
    /// Gets or sets the custom static extension class name. When <see langword="null"/> or whitespace, defaults to <c>{SanitizedAssemblyName}MapperServiceCollectionExtensions</c>.
    /// </summary>
    public string? ClassName { get; set; }

    /// <summary>
    /// Gets or sets the service lifetime used to register generated mappers. Defaults to <see cref="MapperServiceLifetime.Singleton"/>.
    /// </summary>
    public MapperServiceLifetime Lifetime { get; set; } = MapperServiceLifetime.Singleton;

    /// <summary>
    /// Gets or sets a value indicating whether the generated extension class is <see langword="public"/> (<see langword="true"/>) or <see langword="internal"/> (<see langword="false"/>). Defaults to <see langword="true"/>.
    /// </summary>
    public bool IsPublic { get; set; } = true;
}
