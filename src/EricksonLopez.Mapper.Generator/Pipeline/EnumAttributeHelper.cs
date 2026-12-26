// Copyright © Erickson Lopez. MIT License.
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class EnumAttributeHelper
{
    public static void ParseMapEnumValue(AttributeData attr, Dictionary<string, string> explicitEnumValues)
    {
        if (attr.ConstructorArguments.Length < 2) return;
        var srcVal = attr.ConstructorArguments[0].Value;
        var dstVal = attr.ConstructorArguments[1].Value;
        var srcT = attr.ConstructorArguments[0].Type;
        var dstT = attr.ConstructorArguments[1].Type;

        string? srcMemberName = (srcT is INamedTypeSymbol srcEnum && srcVal != null)
            ? srcEnum.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.HasConstantValue && object.Equals(f.ConstantValue, srcVal))?.Name
            : null;
        string? dstMemberName = (dstT is INamedTypeSymbol dstEnum && dstVal != null)
            ? dstEnum.GetMembers().OfType<IFieldSymbol>().FirstOrDefault(f => f.HasConstantValue && object.Equals(f.ConstantValue, dstVal))?.Name
            : null;

        if (srcMemberName == null && srcVal is string sStr) srcMemberName = sStr;
        if (dstMemberName == null && dstVal is string dStr) dstMemberName = dStr;

        if (srcMemberName != null && dstMemberName != null)
        {
            explicitEnumValues[srcMemberName] = dstMemberName;
        }
    }
}
