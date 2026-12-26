// Copyright © Erickson Lopez. MIT License.
using System;
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

[ExcludeFromCodeCoverage]
internal readonly record struct AssemblyDefaults(
    bool StrictMapping = true,
    int EnumMappingStrategy = 0, // ByName
    bool EnumIgnoreCase = false);
