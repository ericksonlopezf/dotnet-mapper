// Copyright © Erickson Lopez. MIT License.
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace EricksonLopez.Mapper.Generator.Pipeline;

internal static class AssemblyAttributeExtractor
{
    public static Models.AssemblyDefaults ExtractAssemblyDefaults(IAssemblySymbol assembly)
    {
        bool isStrict = true;
        int defaultEnumStrategy = 0;
        bool defaultEnumIgnoreCase = false;

        var assemblyDefaults = assembly.GetAttributes().FirstOrDefault(a =>
            RoslynInvariants.GetAttributeClassName(a) is "MapperDefaultsAttribute");

        if (assemblyDefaults != null)
        {
            foreach (var namedArg in assemblyDefaults.NamedArguments)
            {
                switch (namedArg.Key)
                {
                    case "StrictMapping" when namedArg.Value.Value is bool s:
                        isStrict = s;
                        break;
                    case "EnumMappingStrategy" when namedArg.Value.Value is int es:
                        defaultEnumStrategy = es;
                        break;
                    case "EnumIgnoreCase" when namedArg.Value.Value is bool eic:
                        defaultEnumIgnoreCase = eic;
                        break;
                }
            }
        }

        return new Models.AssemblyDefaults(isStrict, defaultEnumStrategy, defaultEnumIgnoreCase);
    }

    public static Models.DiRegistrationExtraction? TryExtractDiAttribute(
        AttributeListSyntax attrList,
        SemanticModel semanticModel,
        CancellationToken cancellationToken)
    {
        foreach (var attrSyntax in attrList.Attributes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var symbolInfo = semanticModel.GetSymbolInfo(attrSyntax, cancellationToken);
            var attrType = (symbolInfo.Symbol as IMethodSymbol)?.ContainingType
                ?? semanticModel.GetTypeInfo(attrSyntax, cancellationToken).Type as INamedTypeSymbol;

            if (attrType?.ToDisplayString() != "EricksonLopez.Mapper.GenerateMapperRegistrationAttribute")
            {
                continue;
            }

            var matchingAttr = semanticModel.Compilation.Assembly.GetAttributes().FirstOrDefault(a =>
                a.ApplicationSyntaxReference?.SyntaxTree == attrSyntax.SyntaxTree &&
                a.ApplicationSyntaxReference?.Span == attrSyntax.Span);

            string? methodName = null;
            string? className = null;
            int lifetime = 0;
            bool isPublic = true;

            if (matchingAttr != null)
            {
                foreach (var namedArg in matchingAttr.NamedArguments)
                {
                    switch (namedArg.Key)
                    {
                        case "MethodName" when namedArg.Value.Value is string mn:
                            methodName = mn;
                            break;
                        case "ClassName" when namedArg.Value.Value is string cn:
                            className = cn;
                            break;
                        case "Lifetime" when namedArg.Value.Value is int lt:
                            lifetime = lt;
                            break;
                        case "IsPublic" when namedArg.Value.Value is bool pub:
                            isPublic = pub;
                            break;
                    }
                }
            }

            var diag = DiagnosticLocationHelper.CreateDiagnostic(
                DiagnosticDescriptors.UnsupportedMapperDeclaration,
                attrSyntax.GetLocation(),
                "[GenerateMapperRegistration] requires a reference to 'Microsoft.Extensions.DependencyInjection.Abstractions' (IServiceCollection not found in compilation).");

            return new Models.DiRegistrationExtraction(true, methodName, className, lifetime, isPublic, diag);
        }

        return null;
    }
}
