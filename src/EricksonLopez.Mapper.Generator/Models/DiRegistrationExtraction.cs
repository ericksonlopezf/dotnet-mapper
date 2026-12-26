// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

// Excluded from coverage: Pure DTO record boilerplate.
[ExcludeFromCodeCoverage]
internal sealed record DiRegistrationExtraction(
    bool HasAttribute,
    string? MethodName = null,
    string? ClassName = null,
    int Lifetime = 0,
    bool IsPublic = true,
    DiagnosticInfo? MissingServiceCollectionDiagnostic = null);
