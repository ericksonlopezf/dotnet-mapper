// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using EricksonLopez.Mapper.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace EricksonLopez.Mapper.Analyzers;

/// <summary>
/// Analyzes mapper declarations to enforce AOT compilation principles,
/// prohibiting reflection and <see langword="dynamic"/> types, and requiring the
/// <see langword="partial"/> modifier on class and record mapper declarations annotated with <c>MapperAttribute</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class MapperAnalyzer : DiagnosticAnalyzer
{
    private const string MapperAttributeMetadataName = "EricksonLopez.Mapper.MapperAttribute";
    private const string UnsafeAccessorAttributeMetadataName = "System.Runtime.CompilerServices.UnsafeAccessorAttribute";

    /// <summary>
    /// Represents the diagnostic descriptor for <c>ELM008</c>, raised when a mapper uses reflection APIs.
    /// </summary>
    public static readonly DiagnosticDescriptor UsesReflection = new(
        id: "ELM008",
        title: "Mapper uses reflection",
        messageFormat: "Mapper uses reflection which violates AOT-First principles",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm008.md");

    /// <summary>
    /// Represents the diagnostic descriptor for <c>ELM009</c>, raised when a mapper uses the <see langword="dynamic"/> keyword.
    /// </summary>
    public static readonly DiagnosticDescriptor UsesDynamic = new(
        id: "ELM009",
        title: "Mapper uses dynamic",
        messageFormat: "Mapper uses dynamic which violates AOT-First principles",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm009.md");

    /// <summary>
    /// Represents the diagnostic descriptor for <c>ELM012</c>, raised when a mapper type is not declared with the <see langword="partial"/> modifier.
    /// </summary>
    public static readonly DiagnosticDescriptor MustBePartial = new(
        id: "ELM012",
        title: "Mapper must be partial",
        messageFormat: "Mapper class '{0}' must be declared as partial",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: "https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/elm012.md");

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(UsesReflection, UsesDynamic, MustBePartial);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(compilationContext =>
        {
            var compilation = compilationContext.Compilation;
            var mapperAttrSymbol = compilation.GetTypeByMetadataName(MapperAttributeMetadataName);
            if (mapperAttrSymbol == null)
            {
                return;
            }

            var unsafeAccessorAttrSymbol = compilation.GetTypeByMetadataName(UnsafeAccessorAttributeMetadataName);
            var typeSymbol = compilation.GetTypeByMetadataName("System.Type");
            var forbiddenTypes = BuildForbiddenTypeSet(compilation);
            var reportedPartialLocations = new ConcurrentDictionary<(SyntaxTree? Tree, Microsoft.CodeAnalysis.Text.TextSpan Span), byte>();

            compilationContext.RegisterSymbolStartAction(symbolContext =>
            {
                var namedType = (INamedTypeSymbol)symbolContext.Symbol;
                if (!HasAttribute(namedType, mapperAttrSymbol))
                {
                    return;
                }

                // ELM012 & ELM008 ([UnsafeAccessor]): Report symbol-level diagnostics at symbol end.
                symbolContext.RegisterSymbolEndAction(endContext =>
                {
                    if (namedType.TypeKind is TypeKind.Class or TypeKind.Interface)
                    {
                        ReportMissingPartialIfNeeded(endContext, namedType, reportedPartialLocations);
                    }

                    CheckMemberUnsafeAccessors(endContext, namedType, unsafeAccessorAttrSymbol);
                });

                // ELM008: Detect reflection operations inside the mapper type.
                symbolContext.RegisterOperationAction(opContext =>
                {
                    AnalyzeReflectionOperation(opContext, typeSymbol, forbiddenTypes, unsafeAccessorAttrSymbol);
                },
                OperationKind.Invocation,
                OperationKind.ObjectCreation,
                OperationKind.PropertyReference,
                OperationKind.FieldReference,
                OperationKind.MethodReference,
                OperationKind.LocalFunction);

                // ELM009: Detect dynamic via semantic type resolution (TypeKind.Dynamic).
                symbolContext.RegisterSyntaxNodeAction(syntaxContext =>
                {
                    var idNode = (IdentifierNameSyntax)syntaxContext.Node;
                    var symbol = syntaxContext.SemanticModel.GetSymbolInfo(idNode, syntaxContext.CancellationToken).Symbol;
                    if (symbol is ITypeSymbol { TypeKind: TypeKind.Dynamic })
                    {
                        syntaxContext.ReportDiagnostic(Diagnostic.Create(UsesDynamic, idNode.GetLocation()));
                    }
                }, SyntaxKind.IdentifierName);

                // ELM009 fallback: catch dynamic operations from external dynamic members when no 'dynamic'/'var' syntax appeared locally.
                symbolContext.RegisterOperationAction(opContext =>
                {
                    AnalyzeDynamicOperation(opContext);
                },
                OperationKind.DynamicInvocation,
                OperationKind.DynamicMemberReference,
                OperationKind.DynamicIndexerAccess,
                OperationKind.DynamicObjectCreation);
            }, SymbolKind.NamedType);
        });
    }

    private static ImmutableHashSet<INamedTypeSymbol> BuildForbiddenTypeSet(Compilation compilation)
    {
        var builder = ImmutableHashSet.CreateBuilder<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        AddIfResolved(builder, compilation.GetTypeByMetadataName("System.Activator"));
        AddIfResolved(builder, compilation.GetTypeByMetadataName("System.Runtime.InteropServices.Marshal"));
        AddIfResolved(builder, compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.RuntimeHelpers"));
        AddIfResolved(builder, compilation.GetTypeByMetadataName("System.Runtime.Serialization.FormatterServices"));
        return builder.ToImmutable();
    }

    private static void AddIfResolved(ImmutableHashSet<INamedTypeSymbol>.Builder builder, INamedTypeSymbol? symbol)
    {
        if (symbol != null)
        {
            builder.Add(symbol);
        }
    }

    private static bool HasAttribute(INamedTypeSymbol symbol, INamedTypeSymbol attributeSymbol)
    {
        foreach (var attr in symbol.GetAttributes())
        {
            if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, attributeSymbol))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsUnsafeAccessorAttribute(AttributeData attr, INamedTypeSymbol? unsafeAccessorAttrSymbol)
    {
        if (unsafeAccessorAttrSymbol != null)
        {
            return SymbolEqualityComparer.Default.Equals(attr.AttributeClass, unsafeAccessorAttrSymbol);
        }
        return RoslynInvariants.GetAttributeClassFullName(attr) == UnsafeAccessorAttributeMetadataName;
    }

    private static void ReportMissingPartialIfNeeded(
        SymbolAnalysisContext context,
        INamedTypeSymbol mapperType,
        ConcurrentDictionary<(SyntaxTree? Tree, Microsoft.CodeAnalysis.Text.TextSpan Span), byte> reportedLocations)
    {
        // Only check the mapper itself when it is a class/record class (TypeKind.Class).
        // Interfaces (TypeKind.Interface) are valid without 'partial' unless nested inside a non-partial type.
        if (mapperType.TypeKind == TypeKind.Class)
        {
            foreach (var syntaxRef in mapperType.DeclaringSyntaxReferences)
            {
                if (syntaxRef.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax typeDecl &&
                    !typeDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
                {
                    ReportPartialOnce(context, typeDecl, reportedLocations);
                    return;
                }
            }
        }

        // Check enclosing containing types if nested.
        for (var current = mapperType.ContainingType; current != null; current = current.ContainingType)
        {
            foreach (var syntaxRef in current.DeclaringSyntaxReferences)
            {
                if (syntaxRef.GetSyntax(context.CancellationToken) is TypeDeclarationSyntax enclosingDecl &&
                    !enclosingDecl.Modifiers.Any(SyntaxKind.PartialKeyword))
                {
                    ReportPartialOnce(context, enclosingDecl, reportedLocations);
                    return;
                }
            }
        }
    }

    private static void ReportPartialOnce(
        SymbolAnalysisContext context,
        TypeDeclarationSyntax typeDecl,
        ConcurrentDictionary<(SyntaxTree? Tree, Microsoft.CodeAnalysis.Text.TextSpan Span), byte> reportedLocations)
    {
        var location = typeDecl.Identifier.GetLocation();
        if (reportedLocations.TryAdd((location.SourceTree, location.SourceSpan), 0))
        {
            context.ReportDiagnostic(Diagnostic.Create(MustBePartial, location, typeDecl.Identifier.Text));
        }
    }

    private static void CheckMemberUnsafeAccessors(
        SymbolAnalysisContext context,
        INamedTypeSymbol namedType,
        INamedTypeSymbol? unsafeAccessorAttrSymbol)
    {
        foreach (var member in namedType.GetMembers())
        {
            if (member.IsImplicitlyDeclared || member is ITypeSymbol)
            {
                continue;
            }

            foreach (var attr in member.GetAttributes())
            {
                if (IsUnsafeAccessorAttribute(attr, unsafeAccessorAttrSymbol))
                {
                    var location = attr.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation()
                                   ?? RoslynInvariants.GetLocation(member);
                    context.ReportDiagnostic(Diagnostic.Create(UsesReflection, location));
                }
            }
        }
    }

    private static void AnalyzeReflectionOperation(
        OperationAnalysisContext opContext,
        INamedTypeSymbol? typeSymbol,
        ImmutableHashSet<INamedTypeSymbol> forbiddenTypes,
        INamedTypeSymbol? unsafeAccessorAttrSymbol)
    {
        switch (opContext.Operation)
        {
            case IInvocationOperation invocation:
                if (IsForbiddenReflectionMethod(invocation.TargetMethod, typeSymbol, forbiddenTypes))
                {
                    opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, invocation.Syntax.GetLocation()));
                }
                break;

            case IObjectCreationOperation objectCreation:
                var createdType = objectCreation.Type;
                if (createdType != null && IsForbiddenReflectionType(createdType, forbiddenTypes))
                {
                    opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, objectCreation.Syntax.GetLocation()));
                }
                break;

            case IPropertyReferenceOperation propRef:
                if (IsForbiddenReflectionProperty(propRef.Property, typeSymbol, forbiddenTypes))
                {
                    opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, propRef.Syntax.GetLocation()));
                }
                break;

            case IFieldReferenceOperation fieldRef:
                if (IsForbiddenReflectionMember(fieldRef.Field, forbiddenTypes))
                {
                    opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, fieldRef.Syntax.GetLocation()));
                }
                break;

            case IMethodReferenceOperation methodRef:
                if (IsForbiddenReflectionMethod(methodRef.Method, typeSymbol, forbiddenTypes))
                {
                    opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, methodRef.Syntax.GetLocation()));
                }
                break;

            case ILocalFunctionOperation localFunc:
                foreach (var attr in localFunc.Symbol.GetAttributes())
                {
                    if (IsUnsafeAccessorAttribute(attr, unsafeAccessorAttrSymbol))
                    {
                        var loc = attr.ApplicationSyntaxReference?.GetSyntax(opContext.CancellationToken).GetLocation()
                                  ?? opContext.Operation.Syntax.GetLocation();
                        opContext.ReportDiagnostic(Diagnostic.Create(UsesReflection, loc));
                    }
                }
                break;
        }
    }

    private static void AnalyzeDynamicOperation(OperationAnalysisContext opContext)
    {
        IOperation? receiver = opContext.Operation switch
        {
            IDynamicInvocationOperation dynInv => dynInv.Operation,
            IDynamicMemberReferenceOperation dynMem => dynMem.Instance,
            IDynamicIndexerAccessOperation dynIdx => dynIdx.Operation,
            _ => null
        };

        // If the receiver is a local/parameter/conversion/default whose type syntax was already reported, avoid duplicate diagnostics.
        if (receiver is ILocalReferenceOperation or IParameterReferenceOperation or IConversionOperation or IDefaultValueOperation)
        {
            return;
        }

        if (opContext.Operation.Type?.TypeKind == TypeKind.Dynamic || receiver?.Type?.TypeKind == TypeKind.Dynamic)
        {
            opContext.ReportDiagnostic(Diagnostic.Create(UsesDynamic, opContext.Operation.Syntax.GetLocation()));
        }
    }

    private static bool IsForbiddenReflectionMethod(
        IMethodSymbol method,
        INamedTypeSymbol? typeSymbol,
        ImmutableHashSet<INamedTypeSymbol> forbiddenTypes)
    {
        if (IsForbiddenReflectionMember(method, forbiddenTypes))
        {
            return true;
        }

        if (typeSymbol != null && SymbolEqualityComparer.Default.Equals(method.ContainingType, typeSymbol))
        {
            // Exclude safe compile-time-friendly methods on System.Type.
            if (method.Name is "GetTypeCode" or "GetHashCode")
            {
                return false;
            }

            return method.Name.StartsWith("Get", StringComparison.Ordinal) ||
                   method.Name is "InvokeMember" or "MakeGenericType" or "MakeArrayType" or "MakeByRefType" or "MakePointerType" or "FindMembers" or "FindInterfaces";
        }

        return false;
    }

    private static bool IsForbiddenReflectionProperty(
        IPropertySymbol property,
        INamedTypeSymbol? typeSymbol,
        ImmutableHashSet<INamedTypeSymbol> forbiddenTypes)
    {
        if (IsForbiddenReflectionMember(property, forbiddenTypes))
        {
            return true;
        }

        if (typeSymbol != null && SymbolEqualityComparer.Default.Equals(property.ContainingType, typeSymbol))
        {
            return IsSystemReflectionNamespace(property.Type.ContainingNamespace);
        }

        return false;
    }

    private static bool IsForbiddenReflectionMember(ISymbol symbol, ImmutableHashSet<INamedTypeSymbol> forbiddenTypes)
    {
        if (IsSystemReflectionNamespace(symbol.ContainingNamespace))
        {
            return true;
        }

        return symbol.ContainingType != null && forbiddenTypes.Contains(symbol.ContainingType);
    }

    private static bool IsForbiddenReflectionType(ITypeSymbol type, ImmutableHashSet<INamedTypeSymbol> forbiddenTypes)
    {
        if (IsSystemReflectionNamespace(type.ContainingNamespace))
        {
            return true;
        }

        return type is INamedTypeSymbol named && forbiddenTypes.Contains(named);
    }

    private static bool IsSystemReflectionNamespace(INamespaceSymbol? ns)
    {
        for (var current = ns; current != null && !current.IsGlobalNamespace; current = current.ContainingNamespace)
        {
            if (current.Name == "Reflection" &&
                current.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true })
            {
                return true;
            }
        }
        return false;
    }
}
