// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

internal sealed class TypePairComparer : IEqualityComparer<(ITypeSymbol Source, ITypeSymbol Target)>
{
    public static readonly TypePairComparer Instance = new();

    public bool Equals((ITypeSymbol Source, ITypeSymbol Target) x, (ITypeSymbol Source, ITypeSymbol Target) y)
        => SymbolEqualityComparer.Default.Equals(x.Source, y.Source)
           && SymbolEqualityComparer.Default.Equals(x.Target, y.Target);

    public int GetHashCode((ITypeSymbol Source, ITypeSymbol Target) obj)
    {
        unchecked
        {
            int h1 = SymbolEqualityComparer.Default.GetHashCode(obj.Source);
            int h2 = SymbolEqualityComparer.Default.GetHashCode(obj.Target);
            return (h1 * 397) ^ h2;
        }
    }
}
