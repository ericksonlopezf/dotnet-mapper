// Copyright © Erickson Lopez. MIT License.
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Models;

// Excluded from coverage: Pure DTO record boilerplate.
[ExcludeFromCodeCoverage]
internal readonly record struct DiagnosticsModel(EquatableArray<DiagnosticInfo> Diagnostics)
{
    public static DiagnosticsModel Empty => new(EquatableArray<DiagnosticInfo>.Empty);

    public bool HasErrors
    {
        get
        {
            foreach (var diag in Diagnostics)
            {
                if (diag.DefaultSeverity == (int)DiagnosticSeverity.Error)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
