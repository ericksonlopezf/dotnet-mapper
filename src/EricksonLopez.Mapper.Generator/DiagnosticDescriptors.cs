// Copyright © Erickson Lopez. MIT License.
using System;
using Microsoft.CodeAnalysis;

namespace EricksonLopez.Mapper.Generator;

internal static class DiagnosticDescriptors
{
    private const string DocsBaseUrl = "https://github.com/ericksonlopezf/dotnet-mapper/blob/main/docs/rules/";

    public static readonly DiagnosticDescriptor UnmappedDestinationMember = new(
        id: "ELM001",
        title: "Unmapped destination member",
        messageFormat: "Destination member '{0}' has no source mapping",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm001.md");

    public static readonly DiagnosticDescriptor MissingFactoryOrConstructor = new(
        id: "ELM002",
        title: "Missing factory or constructor",
        messageFormat: "Destination type '{0}' has no public constructors or factory methods",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm002.md");

    public static readonly DiagnosticDescriptor UnsupportedConversion = new(
        id: "ELM003",
        title: "Unsupported conversion",
        messageFormat: "Cannot convert from '{0}' to '{1}' for member '{2}'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm003.md");

    public static readonly DiagnosticDescriptor NullabilityMismatch = new(
        id: "ELM004",
        title: "Nullability mismatch",
        messageFormat: "Possible null reference assignment for member '{0}' from '{1}' to '{2}'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm004.md");

    public static readonly DiagnosticDescriptor AmbiguousPropertyMatch = new(
        id: "ELM005",
        title: "Ambiguous property match",
        messageFormat: "Multiple source properties match destination member '{0}' case-insensitively",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm005.md");

    public static readonly DiagnosticDescriptor MissingConstructorMapping = new(
        id: "ELM006",
        title: "Missing constructor mapping",
        messageFormat: "Destination type '{0}' does not have a supported constructor or public setters",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm006.md");

    public static readonly DiagnosticDescriptor AmbiguousConstructor = new(
        id: "ELM007",
        title: "Ambiguous constructor",
        messageFormat: "Destination type '{0}' has multiple parameterized constructors, declare explicitly which constructor to use",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm007.md");

    public static readonly DiagnosticDescriptor CircularReference = new(
        id: "ELM010",
        title: "Circular mapping reference",
        messageFormat: "Circular mapping detected involving method '{0}'. This will cause a StackOverflow at runtime.",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm010.md");

    public static readonly DiagnosticDescriptor AbstractBaseIncompletePolymorphism = new(
        id: "ELM011",
        title: "Incomplete polymorphism on abstract base type",
        messageFormat: "Base type '{0}' is abstract and may cause a runtime error if a derived type is not matched. Ensure all derived types are mapped.",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm011.md");

    public static readonly DiagnosticDescriptor InvalidConverterType = new(
        id: "ELM013",
        title: "Invalid converter type",
        messageFormat: "Type '{0}' does not implement 'IConverter<{1}, {2}>'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm013.md");

    public static readonly DiagnosticDescriptor EnumMappingMissingDestinationMember = new(
        id: "ELM014",
        title: "Enum member has no destination equivalent",
        messageFormat: "Enum member '{0}' in source enum '{1}' has no corresponding member in destination enum '{2}'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm014.md");

    public static readonly DiagnosticDescriptor NarrowingConversionPotentialDataLoss = new(
        id: "ELM015",
        title: "Narrowing numeric conversion potential data loss",
        messageFormat: "Narrowing numeric conversion from '{0}' to '{1}' for member '{2}' may result in overflow or precision loss",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm015.md");

    public static readonly DiagnosticDescriptor StringToEnumRuntimeRisk = new(
        id: "ELM016",
        title: "String to enum parsing runtime exception risk",
        messageFormat: "Direct string-to-enum parsing for member '{0}' can fail at runtime if source string does not match any member of '{1}'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm016.md");

    /// <summary>
    /// ELM017 — DIAG-007 fix: [MapFactory("MethodName")] referenced a factory method that does not
    /// exist on the target type. Previously this was silently ignored (falling through to constructors).
    /// Now emits an Error so the user is informed of the invalid configuration at compile time.
    /// </summary>
    public static readonly DiagnosticDescriptor MapFactoryMethodNotFound = new(
        id: "ELM017",
        title: "MapFactory method not found",
        messageFormat: "Factory method '{0}' was not found as a public static method returning '{1}' on the target type. Verify the method name and accessibility.",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm017.md");

    /// <summary>
    /// ELM018 — SEM-003 fix: Duplicate [MapProperty] destination declarations silently overwrote
    /// each other. Now emits a Warning so the developer knows the second declaration takes precedence.
    /// </summary>
    public static readonly DiagnosticDescriptor DuplicateMapPropertyDestination = new(
        id: "ELM018",
        title: "Duplicate MapProperty destination member",
        messageFormat: "Destination member '{0}' is targeted by multiple [MapProperty] attributes. Only the last declaration (source: '{1}') will be used. Remove the redundant attribute to resolve the ambiguity.",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm018.md");

    /// <summary>
    /// ELM025 — ISSUE-CORRUPT-03 fix: Converting 128-bit decimal to binary floating point (double/float)
    /// permanently destroys exact base-10 monetary precision. Emits a Warning alerting the developer.
    /// </summary>
    public static readonly DiagnosticDescriptor DecimalToFloatingPointPrecisionLoss = new(
        id: "ELM025",
        title: "Decimal to floating-point conversion destroys financial precision",
        messageFormat: "Conversion from 128-bit 'decimal' to binary floating-point '{0}' for member '{1}' permanently destroys exact base-10 monetary precision. Consider using an explicit converter or custom mapping.",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm025.md");

    /// <summary>
    /// ELM026 — SEC-002 fix: Invalid C# expression or member identifier supplied in a mapping attribute
    /// ([MapValue], [MapNullFallback], [MapFactory], [UseConverter]). Blocks unsafe source emission.
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidExpressionOrIdentifier = new(
        id: "ELM026",
        title: "Invalid expression or identifier",
        messageFormat: "Invalid expression or identifier in [{0}]: '{1}'",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm026.md");

    /// <summary>
    /// ELM027 — RES-001 fix: A dotted property path segment in [MapProperty] could not be resolved.
    /// </summary>
    public static readonly DiagnosticDescriptor UnresolvablePropertyPath = new(
        id: "ELM027",
        title: "Unresolvable property path",
        messageFormat: "Unresolvable property path segment '{0}' in [MapProperty(\"{1}\", \"{2}\")]",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm027.md");

    /// <summary>
    /// ELM028 — GEN-003 / RES-002 fix: Unsupported mapper declaration (open generic mapper/method,
    /// invalid method arity/void update method, unmapped required member, or missing dependency).
    /// </summary>
    public static readonly DiagnosticDescriptor UnsupportedMapperDeclaration = new(
        id: "ELM028",
        title: "Unsupported mapper declaration",
        messageFormat: "{0}",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm028.md");

    /// <summary>
    /// ELM029 — RES-003 fix: Invalid or contradictory mapping attribute usage (unknown member in
    /// [MapIgnore]/[MapIgnoreSource], duplicate [MapValue]/[MapNullFallback], or [MapIgnore] + [MapProperty] conflict).
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidOrContradictoryAttribute = new(
        id: "ELM029",
        title: "Invalid or contradictory attribute usage",
        messageFormat: "{0}",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm029.md");

    /// <summary>
    /// ELM030 — CONV-006 fix: Implicit conversion from DateTimeOffset to DateTime loses offset information
    /// and normalizes via .UtcDateTime.
    /// </summary>
    public static readonly DiagnosticDescriptor TemporalPrecisionLoss = new(
        id: "ELM030",
        title: "Temporal precision loss",
        messageFormat: "Implicit conversion from DateTimeOffset to DateTime for member '{0}' loses offset information; normalizing via .UtcDateTime",
        category: "EricksonLopez.Mapper",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: DocsBaseUrl + "elm030.md");
}





