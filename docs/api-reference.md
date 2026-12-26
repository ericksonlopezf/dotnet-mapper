# Official API Reference: `EricksonLopez.Mapper`

> **Source of Truth**: Derived strictly from AST inspection and `PublicAPI.Shipped.txt` across all 7 `src/` projects (`EricksonLopez.Mapper`, `EricksonLopez.Mapper.Abstractions`, `EricksonLopez.Mapper.DomainPrimitives`, `EricksonLopez.Mapper.Result`, `EricksonLopez.Mapper.Mapster`, `EricksonLopez.Mapper.Generator`, and `EricksonLopez.Mapper.Analyzers`).
> **Specification Format**: 12-section Microsoft Learn schema (`FEAT024`).

---

## Table of Contents

1. [`EricksonLopez.Mapper.MapperAttribute`](#ericksonlopezmappermapperattribute)
2. [`EricksonLopez.Mapper.MapPropertyAttribute`](#ericksonlopezmappermappropertyattribute)
3. [`EricksonLopez.Mapper.MapIgnoreAttribute`](#ericksonlopezmappermapignoreattribute)
4. [`EricksonLopez.Mapper.MapIgnoreSourceAttribute`](#ericksonlopezmappermapignoresourceattribute)
5. [`EricksonLopez.Mapper.MapperIgnoreAttribute`](#ericksonlopezmappermapperignoreattribute)
6. [`EricksonLopez.Mapper.MapNullFallbackAttribute`](#ericksonlopezmappermapnullfallbackattribute)
7. [`EricksonLopez.Mapper.MapValueAttribute`](#ericksonlopezmappermapvalueattribute)
8. [`EricksonLopez.Mapper.EnumMappingStrategy` & `EnumMappingStrategyAttribute`](#ericksonlopezmapperenummappingstrategy--enummappingstrategyattribute)
9. [`EricksonLopez.Mapper.MapEnumValueAttribute`](#ericksonlopezmappermapenumvalueattribute)
10. [`EricksonLopez.Mapper.MapperDefaultsAttribute`](#ericksonlopezmappermapperdefaultsattribute)
11. [`EricksonLopez.Mapper.MapFactoryAttribute`](#ericksonlopezmappermapfactoryattribute)
12. [`EricksonLopez.Mapper.MapDerivedTypeAttribute`](#ericksonlopezmappermapderivedtypeattribute)
13. [`EricksonLopez.Mapper.UseConverterAttribute`](#ericksonlopezmapperuseconverterattribute)
14. [`EricksonLopez.Mapper.ValueObjectAttribute`](#ericksonlopezmappervalueobjectattribute)
15. [`EricksonLopez.Mapper.GenerateMapperRegistrationAttribute` & `MapperServiceLifetime`](#ericksonlopezmappergeneratemapperregistrationattribute--mapperservicelifetime)
16. [`EricksonLopez.Mapper.IConverter<in TSource, out TDestination>.Convert`](#ericksonlopezmappericonverterin-tsource-out-tdestinationconvert)
17. [`EricksonLopez.Mapper.DomainPrimitives` Converters](#ericksonlopezmapperdomainprimitives-converters)
18. [`EricksonLopez.Mapper.Result.ResultMappingExtensions.Map`](#ericksonlopezmapperresultresultmappingextensionsmap)
19. [`EricksonLopez.Mapper.Result.ResultMappingExtensions.MapAsync`](#ericksonlopezmapperresultresultmappingextensionsmapasync)
20. [`EricksonLopez.Mapper.Result.ResultMappingExtensions.MapList`](#ericksonlopezmapperresultresultmappingextensionsmaplist)
21. [`EricksonLopez.Mapper.Result.ResultMappingExtensions.MapListAsync`](#ericksonlopezmapperresultresultmappingextensionsmaplistasync)
22. [`EricksonLopez.Mapper.Mapster.MapsterConverter<TSource, TDestination>`](#ericksonlopezmappermapstermapsterconvertertsource-tdestination)
23. [`EricksonLopez.Mapper.Mapster.MapsterMapperExtensions.UseConverter`](#ericksonlopezmappermapstermapstermapperextensionsuseconverter)
24. [Roslyn Generator, Analyzer (`ELM001`–`ELM030`) & CodeFix Providers](#roslyn-generator-analyzer-elm001elm030--codefix-providers)

---

## `EricksonLopez.Mapper.MapperAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface, Inherited = false, AllowMultiple = false)]
public sealed class MapperAttribute : Attribute
{
    public MapperAttribute();
    public bool StrictMapping { get; set; } = true;
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `None` | — | Parameterless attribute constructor; configure `StrictMapping` via named property initializer. | Parameterless entry / type-level contract | N/A |

### 3. Returns
An attribute metadata marker consumed at compile time by `MapperGenerator` and `MapperAnalyzer`.

### 4. Exceptions & Failure Contracts
- **Compile-Time (`ELM012`)**: Raised by `MapperAnalyzer` if the annotated class, record class, interface, or any enclosing type omits `partial`.
- **Compile-Time (`ELM001`)**: Raised when `StrictMapping == true` and any destination member lacks a binding.
- **Runtime**: None (`Attribute` metadata has zero runtime execution overhead).

### 5. Remarks
Supports `partial class`, `static partial class`, `partial record class`, and `partial interface` (emitting a concrete `{Name}Impl : I{Name}`). Thread-safe and 100% Native AOT compatible.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed record Order(int Id, string Code);
public sealed record OrderDto(int Id, string Code);

[Mapper]
public partial class OrderMapper
{
    public partial OrderDto Map(Order source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public sealed record LegacySource(int Id, string Code, string Extra1);
public sealed record SlimTarget(int Id, string Code, string UnmappedTargetNote);

[Mapper(StrictMapping = false)]
public partial interface ILegacySlimMapper
{
    SlimTarget Project(LegacySource source);
}
```

### 8. Best Practices
- Keep `StrictMapping = true` (default) across domain and API boundaries so schema drift fails the build immediately.

### 9. Performance Profile
`0 B` runtime allocation overhead for attribute metadata; generated methods execute inline direct assignments.

### 10. Common Errors
- Omitting `partial` on the mapper or enclosing class (`ELM012` / `CS8795`). Fix: add `partial` or run `MakePartialCodeFixProvider`.

### 11. When to Use
On every type declaring compile-time object mapping methods in `Application`, `Presentation`, or `Infrastructure`.

### 12. When NOT to Use
Do not place `[Mapper]` on domain entities (`Domain` layer) or on types attempting 2-parameter in-place mutation (`ELM028`, `ADR-D05`).

---

## `EricksonLopez.Mapper.MapPropertyAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapPropertyAttribute : Attribute
{
    public MapPropertyAttribute(string sourceName, string destinationName);
    public string SourceName { get; }
    public string DestinationName { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `sourceName` | `string` | Non-null, non-whitespace source property name or dot-separated navigation path (`"Customer.Address.City"`). | Non-null, non-whitespace source property name or dot-separated navigation path (`"Customer.Address.City"`) | None (required) |
| `destinationName` | `string` | Non-null, non-whitespace destination property or constructor parameter name. | Non-null, non-whitespace destination property or constructor parameter name | None (required) |

### 3. Returns
A `MapPropertyAttribute` instance storing `SourceName` and `DestinationName`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `sourceName` or `destinationName` is `null`; throws `ArgumentException` if either is empty or whitespace.
- **Compile-Time**: `ELM027` if a dotted path segment cannot be resolved; `ELM018` warning if duplicate `[MapProperty]` targets the same destination member; `ELM029` warning if conflicting with `[MapIgnore]`.

### 5. Remarks
Supports single-hop renaming and arbitrary-depth dot-path flattening (`"A.B.C"` -> `"Dest"`) with null-safe intermediate dereferencing.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed record Customer(string FullName);
public sealed record CustomerDto(string DisplayName);

[Mapper]
public partial class CustomerMapper
{
    [MapProperty(nameof(Customer.FullName), nameof(CustomerDto.DisplayName))]
    public partial CustomerDto Map(Customer source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public sealed class Address { public string City { get; set; } = string.Empty; }
public sealed class Customer { public Address Address { get; set; } = new(); }
public sealed class Order { public Customer Customer { get; set; } = new(); }
public sealed class OrderDto { public string City { get; set; } = string.Empty; }

[Mapper]
public partial class OrderFlatMapper
{
    [MapProperty("Customer.Address.City", nameof(OrderDto.City))]
    public partial OrderDto Map(Order source);
}
```

### 8. Best Practices
- Use `nameof(...)` for single-level bindings to stay refactoring-safe.

### 9. Performance Profile
`0 B` overhead; resolves to direct property access or conditional null navigation in emitted C#.

### 10. Common Errors
- Swapping argument order (`destinationName, sourceName` instead of `sourceName, destinationName`), triggering `ELM001`.

### 11. When to Use
When source and destination member names differ or when flattening nested hierarchies.

### 12. When NOT to Use
When property names already match (case-insensitively) by convention.

---

## `EricksonLopez.Mapper.MapIgnoreAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapIgnoreAttribute : Attribute
{
    public MapIgnoreAttribute(string destinationName);
    public string DestinationName { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `destinationName` | `string` | Non-null, non-whitespace destination property name to skip. | Non-null, non-whitespace destination property name to skip | None (required) |

### 3. Returns
A `MapIgnoreAttribute` instance exposing `DestinationName`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` on `null` or `ArgumentException` on whitespace `destinationName`.
- **Compile-Time**: Emits `ELM029` warning if `destinationName` does not exist on the destination type or conflicts with `[MapProperty]`.

### 5. Remarks
Suppresses `ELM001` in strict mapping mode for a specific destination member on the decorated method.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class SourceItem { public int Id { get; set; } }
public sealed class TargetItem { public int Id { get; set; } public string ComputedTag { get; set; } = string.Empty; }

[Mapper]
public partial class ItemMapper
{
    [MapIgnore(nameof(TargetItem.ComputedTag))]
    public partial TargetItem Map(SourceItem source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public sealed class OrderEntity { public int Id { get; set; } }
public sealed class OrderAuditDto { public int Id { get; set; } public string InternalCorrelation { get; set; } = string.Empty; public string TraceNote { get; set; } = string.Empty; }

[Mapper]
public partial class OrderAuditMapper
{
    [MapIgnore(nameof(OrderAuditDto.InternalCorrelation))]
    [MapIgnore(nameof(OrderAuditDto.TraceNote))]
    public partial OrderAuditDto Map(OrderEntity source);
}
```

### 8. Best Practices
- Prefer `[MapIgnore]` over disabling `StrictMapping = false` when only specific destination fields are computed later.

### 9. Performance Profile
`0 B` runtime cost; no assignment statement is emitted for the ignored member.

### 10. Common Errors
- Passing a source property name instead of the destination property name (triggers `ELM029` and leaves `ELM001` unresolved).

### 11. When to Use
When a destination DTO property is populated outside the mapper.

### 12. When NOT to Use
To hide sensitive source fields — use `[MapIgnoreSource]` instead.

---

## `EricksonLopez.Mapper.MapIgnoreSourceAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapIgnoreSourceAttribute : Attribute
{
    public MapIgnoreSourceAttribute(string sourceName);
    public string SourceName { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `sourceName` | `string` | Non-null, non-whitespace source property name to exclude from candidate matching. | Non-null, non-whitespace source property name to exclude from candidate matching | None (required) |

### 3. Returns
A `MapIgnoreSourceAttribute` instance exposing `SourceName`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` on `null` or `ArgumentException` on whitespace `sourceName`.
- **Compile-Time**: Emits `ELM029` warning if `sourceName` does not exist on the source type.

### 5. Remarks
Prevents sensitive source properties (such as `PasswordHash` or `InternalSecretHash`) from ever matching a destination member.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class Account { public string Email { get; set; } = string.Empty; public string PasswordHash { get; set; } = string.Empty; }
public sealed class AccountDto { public string Email { get; set; } = string.Empty; }

[Mapper]
public partial class AccountMapper
{
    [MapIgnoreSource(nameof(Account.PasswordHash))]
    public partial AccountDto ToDto(Account source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public sealed class CredentialEntity { public string Username { get; set; } = string.Empty; public string PasswordHash { get; set; } = string.Empty; public string Salt { get; set; } = string.Empty; }
public sealed class PublicProfile { public string Username { get; set; } = string.Empty; }

[Mapper]
public partial class ProfileMapper
{
    [MapIgnoreSource(nameof(CredentialEntity.PasswordHash))]
    [MapIgnoreSource(nameof(CredentialEntity.Salt))]
    public partial PublicProfile ToPublic(CredentialEntity source);
}
```

### 8. Best Practices
- Combine `[MapIgnoreSource]` with strict mapping when projecting persistence entities into public HTTP contracts.

### 9. Performance Profile
`0 B` runtime cost; filtered during compile-time member resolution.

### 10. Common Errors
- Confusing `[MapIgnoreSource]` with `[MapIgnore]`.

### 11. When to Use
When sealing sensitive source fields on a per-method basis.

### 12. When NOT to Use
When a member should be excluded across *every* mapper globally (use `[MapperIgnore]`).

---

## `EricksonLopez.Mapper.MapperIgnoreAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter, AllowMultiple = false, Inherited = true)]
public sealed class MapperIgnoreAttribute : Attribute
{
    public MapperIgnoreAttribute();
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `None` | — | Marker attribute placed directly on a property, field, or constructor parameter. | Parameterless entry / type-level contract | N/A |

### 3. Returns
A `MapperIgnoreAttribute` marker instance.

### 4. Exceptions & Failure Contracts
None at runtime; excludes the decorated member from all compile-time mapping resolution (`Inherited = true` across overrides).

### 5. Remarks
Updated in v3.0.0 (`ABS-001`) to support `Field`, `Parameter`, and `Inherited = true`.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class SessionModel
{
    public string UserId { get; set; } = string.Empty;
    [MapperIgnore]
    public string InternalToken { get; set; } = string.Empty;
}

public sealed class SessionDto { public string UserId { get; set; } = string.Empty; }

[Mapper]
public partial class SessionMapper
{
    public partial SessionDto Map(SessionModel source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public class BaseTrackedEntity
{
    public int Id { get; set; }
    [MapperIgnore]
    public virtual string ChangeTrackerState { get; set; } = string.Empty;
}

public sealed class DerivedEntity : BaseTrackedEntity
{
    public override string ChangeTrackerState { get; set; } = string.Empty;
}
```

### 8. Best Practices
- Apply to transient ORM change-tracking properties or runtime-only secrets on DTO/model classes.

### 9. Performance Profile
`0 B` runtime cost.

### 10. Common Errors
- Placing `[MapperIgnore]` on a mapping method instead of a model member (`CS0592`).

### 11. When to Use
When a property or parameter must never participate in any generated mapping.

### 12. When NOT to Use
In pure `Domain` entities if you prefer keeping domain types free of any mapper package attributes (use `[MapIgnore]`/`[MapIgnoreSource]` on the mapper instead).

---

## `EricksonLopez.Mapper.MapNullFallbackAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapNullFallbackAttribute : Attribute
{
    public MapNullFallbackAttribute(string destinationName, string fallbackExpression);
    public string DestinationName { get; }
    public string FallbackExpression { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `destinationName` | `string` | Non-null, non-whitespace target property or constructor parameter name. | Non-null, non-whitespace target property or constructor parameter name | None (required) |
| `fallbackExpression` | `string` | Non-null, non-whitespace valid single C# expression emitted when source is `null`. | Non-null, non-whitespace valid single C# expression emitted when source is `null` | None (required) |

### 3. Returns
A `MapNullFallbackAttribute` instance exposing `DestinationName` and `FallbackExpression`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` or `ArgumentException` on null/whitespace inputs.
- **Compile-Time**: `ELM026` if `fallbackExpression` fails `SyntaxFactory.ParseExpression` AST validation (`SEC-002`); `ELM029` warning on duplicate declarations for the same destination.

### 5. Remarks
Resolves `ELM004` nullability mismatches deterministically using `??`.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class InputModel { public int? RetryCount { get; set; } }
public sealed class ConfigDto { public int RetryCount { get; set; } }

[Mapper]
public partial class ConfigMapper
{
    [MapNullFallback(nameof(ConfigDto.RetryCount), "3")]
    public partial ConfigDto Map(InputModel source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public sealed class PricingRow { public decimal? Discount { get; set; } public string? Currency { get; set; } }
public sealed class PricingDto { public decimal Discount { get; set; } public string Currency { get; set; } = string.Empty; }

[Mapper]
public partial class PricingMapper
{
    [MapNullFallback(nameof(PricingDto.Discount), "0.00m")]
    [MapNullFallback(nameof(PricingDto.Currency), "\"USD\"")]
    public partial PricingDto Map(PricingRow source);
}
```

### 8. Best Practices
- Escape string fallback expressions cleanly (`"\"USD\""`) and match exact numeric literal suffixes (`0.00m`).

### 9. Performance Profile
`0 B` overhead; compiles to inline `??` null-coalescing expression.

### 10. Common Errors
- Passing malformed C# statements or semicolons in `fallbackExpression`, triggering `ELM026`.

### 11. When to Use
When mapping nullable source properties (`T?`) to non-nullable destination properties (`T`) with safe defaults.

### 12. When NOT to Use
When `null` should remain `null` (make the destination property nullable `T?` instead) or when the member has no source property (use `[MapValue]`).

---

## `EricksonLopez.Mapper.MapValueAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapValueAttribute : Attribute
{
    public MapValueAttribute(string destinationName, string valueExpression);
    public string DestinationName { get; }
    public string ValueExpression { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `destinationName` | `string` | Non-null, non-whitespace destination member name. | Non-null, non-whitespace destination member name | None (required) |
| `valueExpression` | `string` | Non-null, non-whitespace valid single C# expression emitted verbatim. | Non-null, non-whitespace valid single C# expression emitted verbatim | None (required) |

### 3. Returns
A `MapValueAttribute` instance exposing `DestinationName` and `ValueExpression`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` or `ArgumentException` on null/whitespace inputs.
- **Compile-Time**: `ELM026` on malformed C# expressions (`SEC-002`); `ELM029` warning on duplicate `[MapValue]` for the same destination.

### 5. Remarks
Populates destination properties or constructor arguments independently of source properties.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class RawEvent { public string Payload { get; set; } = string.Empty; }
public sealed class TaggedEvent { public string Payload { get; set; } = string.Empty; public string Environment { get; set; } = string.Empty; }

[Mapper]
public partial class EventMapper
{
    [MapValue(nameof(TaggedEvent.Environment), "\"Production\"")]
    public partial TaggedEvent Map(RawEvent source);
}
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.Mapper;

public sealed class AuditSource { public Guid CorrelationId { get; set; } }
public sealed class AuditEntry { public Guid CorrelationId { get; set; } public DateTime RecordedAtUtc { get; set; } }

[Mapper]
public partial class AuditMapper
{
    [MapValue(nameof(AuditEntry.RecordedAtUtc), "System.DateTime.UtcNow")]
    public partial AuditEntry Map(AuditSource source);
}
```

### 8. Best Practices
- Qualify static expressions (`System.DateTime.UtcNow`) so emitted files remain self-contained regardless of caller `using` directives.

### 9. Performance Profile
`0 B` overhead; emits direct inline expression assignment.

### 10. Common Errors
- Omitting escaped quotes on string literals (`"Production"` instead of `"\"Production\""`).

### 11. When to Use
For injecting constant markers, version tags, or deterministic static expressions (`System.DateTime.UtcNow`).

### 12. When NOT to Use
For mapping existing source properties (use `[MapProperty]`) or fallbacks on nullable sources (use `[MapNullFallback]`).

---

## `EricksonLopez.Mapper.EnumMappingStrategy` & `EnumMappingStrategyAttribute`

### 1. Signature
```csharp
public enum EnumMappingStrategy
{
    ByName = 0,
    ByValue = 1
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class EnumMappingStrategyAttribute : Attribute
{
    public EnumMappingStrategyAttribute(EnumMappingStrategy strategy);
    public EnumMappingStrategy Strategy { get; }
    public bool IgnoreCase { get; set; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `strategy` | `EnumMappingStrategy` | Either `EnumMappingStrategy.ByName` (`0`) or `EnumMappingStrategy.ByValue` (`1`). | Must satisfy contract type and state invariants | `1` |

### 3. Returns
An `EnumMappingStrategyAttribute` configuring `Strategy` and optional `IgnoreCase`.

### 4. Exceptions & Failure Contracts
- **Compile-Time (`ELM014`)**: Emitted when a source enum member lacks a matching destination member (Error when `StrictMapping = true`, Warning otherwise).
- **Runtime (`InvalidOperationException` / `ArgumentOutOfRangeException`)**: Emitted `ByValue` checks validate `Enum.IsDefined<TTarget>(...)` (or `[Flags]` mask) and throw `InvalidOperationException` on undefined runtime integers (`BC-012`); `ByName` switches throw `ArgumentOutOfRangeException` on unmapped runtime values.

### 5. Remarks
When all members match by name and underlying numeric value, Gate 1 emits a zero-cost numeric cast. `[Flags]` enums emit zero-allocation bitwise decomposition.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public enum SrcState { pending, active }
public enum DstState { Pending, Active }

[Mapper]
public partial class StateMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    public partial DstState Map(SrcState source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public enum LegacyWireCode { Ok = 200, Failed = 500 }
public enum InternalWireCode { Success = 200, Error = 500 }

[Mapper]
[EnumMappingStrategy(EnumMappingStrategy.ByValue)]
public partial class WireCodeMapper
{
    public partial InternalWireCode Map(LegacyWireCode source);
}
```

### 8. Best Practices
- Prefer `ByName` with `IgnoreCase = true` when names represent contract semantics across independent enums.

### 9. Performance Profile
`0 B` heap allocation; compiles to direct cast, bitwise mask, or inline `switch` expression.

### 10. Common Errors
- Using `ByValue` when two enums share numeric slots (`0, 1`) with opposite meanings.

### 11. When to Use
Whenever mapping between distinct enum types or overriding `[assembly: MapperDefaults]`.

### 12. When NOT to Use
When source and destination share the exact same enum type (direct assignment applies automatically).

---

## `EricksonLopez.Mapper.MapEnumValueAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapEnumValueAttribute : Attribute
{
    public MapEnumValueAttribute(object source, object target);
    public object Source { get; }
    public object Target { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `source` | `object` | Non-null source enum member value. | Non-null source enum member value | None (required) |
| `target` | `object` | Non-null destination enum member value. | Non-null destination enum member value | None (required) |

### 3. Returns
A `MapEnumValueAttribute` instance exposing `Source` and `Target`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `source` or `target` is `null`.
- **Compile-Time**: Unmapped source members trigger `ELM014` under `StrictMapping = true`.

### 5. Remarks
Overrides `ByName` matching for individual renamed enum members.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public enum PaymentState { Initiated, Settled }
public enum OrderState { Created, Completed }

[Mapper]
public partial class PaymentOrderMapper
{
    [MapEnumValue(PaymentState.Initiated, OrderState.Created)]
    [MapEnumValue(PaymentState.Settled, OrderState.Completed)]
    public partial OrderState Map(PaymentState source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public enum ExternalInvoiceStatus { Draft, Voided, Paid }
public enum DomainInvoiceStatus { Draft, Cancelled, Paid }

[Mapper]
public partial class InvoiceStatusMapper
{
    [EnumMappingStrategy(EnumMappingStrategy.ByName, IgnoreCase = true)]
    [MapEnumValue(ExternalInvoiceStatus.Voided, DomainInvoiceStatus.Cancelled)]
    public partial DomainInvoiceStatus Map(ExternalInvoiceStatus source);
}
```

### 8. Best Practices
- Only annotate members whose names diverge; let identical names resolve automatically via `ByName`.

### 9. Performance Profile
`0 B` runtime allocation; emitted as compile-time `switch` arms.

### 10. Common Errors
- Passing raw integer literals instead of strongly-typed enum constants.

### 11. When to Use
When bridging disparate enum member names across external contracts and domain models.

### 12. When NOT to Use
When all enum members match by name or numeric value (`EnumMappingStrategyAttribute` suffices).

---

## `EricksonLopez.Mapper.MapperDefaultsAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
public sealed class MapperDefaultsAttribute : Attribute
{
    public MapperDefaultsAttribute();
    public EnumMappingStrategy EnumMappingStrategy { get; set; } = EnumMappingStrategy.ByName;
    public bool EnumIgnoreCase { get; set; }
    public bool StrictMapping { get; set; } = true;
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `None` | — | Parameterless assembly attribute configured via `StrictMapping`, `EnumMappingStrategy`, and `EnumIgnoreCase`. | Parameterless entry / type-level contract | N/A |

### 3. Returns
Assembly-level default metadata read by `AssemblyAttributeExtractor`.

### 4. Exceptions & Failure Contracts
None at runtime; method- and class-level attributes take precedence over assembly defaults.

### 5. Remarks
Consolidates assembly-wide mapping policy in a single `Support/AssemblyConfig.cs` or `AssemblyInfo.cs`.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

[assembly: MapperDefaults(StrictMapping = true)]
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

[assembly: MapperDefaults(
    StrictMapping = true,
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    EnumIgnoreCase = true)]
```

### 8. Best Practices
- Declare once per assembly and override selectively per mapper method when needed.

### 9. Performance Profile
`0 B` runtime overhead (evaluated purely at compile time).

### 10. Common Errors
- Applying `[assembly: MapperDefaults]` in multiple files within the same assembly (`CS0579`).

### 11. When to Use
In multi-mapper assemblies needing uniform strictness and enum case-insensitivity defaults.

### 12. When NOT to Use
When every mapper in an assembly intentionally differs in strategy.

---

## `EricksonLopez.Mapper.MapFactoryAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class MapFactoryAttribute : Attribute
{
    public MapFactoryAttribute(string methodName);
    public string MethodName { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `methodName` | `string` | Non-null, non-whitespace valid C# identifier of a `public static` factory method on the destination type returning the destination type. | Non-null, non-whitespace valid C# identifier of a `public static` factory method on the destination type returning the destination type | None (required) |

### 3. Returns
A `MapFactoryAttribute` instance exposing `MethodName`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` or `ArgumentException` on null/whitespace `methodName`.
- **Compile-Time**: `ELM026` if `methodName` is not a valid C# identifier; `ELM017` if no matching `public static` factory returning the destination type is found (`BC-003`).

### 5. Remarks
Enforces domain invariants by allowing private constructors while constructing aggregates through validated static factory methods.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed record CreateMoney(decimal Amount, string Currency);

public sealed class Money
{
    public decimal Amount { get; }
    public string Currency { get; }
    private Money(decimal amount, string currency) { Amount = amount; Currency = currency; }
    public static Money Create(decimal amount, string currency) => new(amount, currency);
}

[Mapper]
public partial class MoneyMapper
{
    [MapFactory(nameof(Money.Create))]
    public partial Money Map(CreateMoney source);
}
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.Mapper;

public sealed record UserRow(Guid Id, string Email);

public sealed class UserAggregate
{
    public Guid Id { get; }
    public string Email { get; }
    private UserAggregate(Guid id, string email) { Id = id; Email = email; }
    public static UserAggregate Reconstitute(Guid id, string email)
    {
        if (id == Guid.Empty) throw new ArgumentException("Empty id.", nameof(id));
        return new UserAggregate(id, email.Trim().ToLowerInvariant());
    }
}

[Mapper]
public partial class UserReconstitutionMapper
{
    [MapFactory(nameof(UserAggregate.Reconstitute))]
    public partial UserAggregate Reconstitute(UserRow row);
}
```

### 8. Best Practices
- Always pass `nameof(DestinationType.FactoryMethod)` and match parameter names with source properties or `[MapProperty]`.

### 9. Performance Profile
`0 B` framework overhead; emits direct `DestinationType.FactoryMethod(...)` call.

### 10. Common Errors
- Misspelling the factory method or making it `internal`/`private`, which triggers `ELM017`.

### 11. When to Use
For DDD entities/aggregates with private constructors or multiple ambiguous constructors (`ELM007`).

### 12. When NOT to Use
For plain DTOs with unambiguous public primary constructors.

---

## `EricksonLopez.Mapper.MapDerivedTypeAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = true)]
public sealed class MapDerivedTypeAttribute : Attribute
{
    public MapDerivedTypeAttribute(Type sourceType, Type targetType);
    public Type SourceType { get; }
    public Type TargetType { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `sourceType` | `Type` | Non-null concrete derived source `Type`. | Non-null concrete derived source `Type` | None (required) |
| `targetType` | `Type` | Non-null concrete derived destination `Type` assignable to the method return type. | Non-null concrete derived destination `Type` assignable to the method return type | None (required) |

### 3. Returns
A `MapDerivedTypeAttribute` instance exposing `SourceType` and `TargetType`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `sourceType` or `targetType` is `null`.
- **Compile-Time**: `ELM010` if polymorphic target methods introduce a circular graph (`BC-006`); `ELM011` warning if an abstract base lacks derived type mappings.
- **Runtime**: Throws `InvalidOperationException` if a runtime subtype is not covered by any `[MapDerivedType]` arm.

### 5. Remarks
Emits deterministic C# pattern-matching `switch` expressions with zero runtime reflection.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public abstract record Shape(string Color);
public sealed record Circle(string Color, double Radius) : Shape(Color);
public abstract record ShapeDto(string Color);
public sealed record CircleDto(string Color, double Radius) : ShapeDto(Color);

[Mapper]
public partial class ShapeMapper
{
    [MapDerivedType(typeof(Circle), typeof(CircleDto))]
    public partial ShapeDto Map(Shape source);
    public partial CircleDto MapCircle(Circle source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

public abstract record PaymentEvent(string Reference);
public sealed record CardEvent(string Reference, string Last4) : PaymentEvent(Reference);
public sealed record BankEvent(string Reference, string Iban) : PaymentEvent(Reference);
public abstract record PaymentEventDto(string Reference);
public sealed record CardEventDto(string Reference, string Last4) : PaymentEventDto(Reference);
public sealed record BankEventDto(string Reference, string Iban) : PaymentEventDto(Reference);

[Mapper]
public partial class PaymentEventMapper
{
    [MapDerivedType(typeof(CardEvent), typeof(CardEventDto))]
    [MapDerivedType(typeof(BankEvent), typeof(BankEventDto))]
    public partial PaymentEventDto Map(PaymentEvent source);
    public partial CardEventDto MapCard(CardEvent source);
    public partial BankEventDto MapBank(BankEvent source);
}
```

### 8. Best Practices
- Declare companion mapping methods for every concrete derived subtype in the same mapper type.

### 9. Performance Profile
`0 B` dispatch overhead; compiled directly to C# type-test `switch` branches.

### 10. Common Errors
- Forgetting to declare the concrete subtype mapping method (`MapCircle`), preventing dispatch resolution.

### 11. When to Use
When mapping closed polymorphic entity/DTO inheritance hierarchies.

### 12. When NOT to Use
For non-hierarchical flat models.

---

## `EricksonLopez.Mapper.UseConverterAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false, AllowMultiple = false)]
public sealed class UseConverterAttribute : Attribute
{
    public UseConverterAttribute(Type converterType);
    public UseConverterAttribute(string converterFieldName);
    public Type? ConverterType { get; }
    public string? ConverterFieldName { get; }
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `converterType` | `Type` | Non-null type implementing `IConverter<TSource, TDestination>` with an accessible parameterless constructor. | Non-null type implementing `IConverter<TSource, TDestination>` with an accessible parameterless constructor | None (required) |
| `converterFieldName` | `string` | Non-null, non-whitespace valid C# identifier of an instance field or property holding an `IConverter<TSource, TDestination>`. | Non-null, non-whitespace valid C# identifier of an instance field or property holding an `IConverter<TSource, TDestination>` | None (required) |

### 3. Returns
A `UseConverterAttribute` instance with either `ConverterType` or `ConverterFieldName` populated (`null` for the other per `ABS-001`).

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` or `ArgumentException` on null/whitespace arguments.
- **Compile-Time**: `ELM013` if the converter does not satisfy variance-aware `IConverter<in TSource, out TDestination>` or lacks a parameterless constructor; `ELM026` if `converterFieldName` is an invalid identifier.

### 5. Remarks
When `UseConverterAttribute(Type)` is used, `CodeEmitter` caches a `private static readonly` converter instance to eliminate per-call allocations.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

public sealed class TrimConverter : IConverter<string, string>
{
    public string Convert(string source) => source.Trim();
}

[Mapper]
public partial class TextMapper
{
    [UseConverter(typeof(TrimConverter))]
    public partial string Normalize(string source);
}
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.Mapper;

public sealed record RawInput(string Value);
public sealed record CleanOutput(string Value);

[Mapper]
public partial class InjectedMapper
{
    private readonly IConverter<RawInput, CleanOutput> _converter;

    public InjectedMapper(IConverter<RawInput, CleanOutput> converter)
    {
        _converter = converter ?? throw new ArgumentNullException(nameof(converter));
    }

    [UseConverter(nameof(_converter))]
    public partial CleanOutput Map(RawInput source);
}
```

### 8. Best Practices
- Use `[UseConverter(nameof(_field))]` when the converter needs DI services, and register the mapper with matching lifetime (`Scoped` if the converter is scoped).

### 9. Performance Profile
`0 B` per-call allocation for `[UseConverter(Type)]` via cached `static readonly` field.

### 10. Common Errors
- Using `[UseConverter(typeof(T))]` on a converter with constructor dependencies (`ELM013`).

### 11. When to Use
For custom parsing, formatting, encryption/decryption seams, or non-trivial algorithmic transformations.

### 12. When NOT to Use
For simple property renames or built-in scalar/enum/temporal conversions.

---

## `EricksonLopez.Mapper.ValueObjectAttribute`

### 1. Signature
```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false, AllowMultiple = false)]
public sealed class ValueObjectAttribute : Attribute
{
    public ValueObjectAttribute();
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `None` | — | Parameterless marker attribute on a single-property class or struct. | Parameterless entry / type-level contract | N/A |

### 3. Returns
A `ValueObjectAttribute` marker enabling automatic compile-time wrapping and unwrapping.

### 4. Exceptions & Failure Contracts
- **Compile-Time (`ELM002`)**: Emitted when wrapping into a `[ValueObject]` type that lacks an accessible single-parameter constructor or static `Create(...)` factory.

### 5. Remarks
Inspects the single public instance readable property (`Value`, `Amount`, etc.) and binds it automatically to/from primitives via `new TValueObject(...)` or `TValueObject.Create(...)`.

### 6. Basic Example
```csharp
using System;
using EricksonLopez.Mapper;

[ValueObject]
public readonly record struct CustomerId(Guid Value);

public sealed record Customer(CustomerId Id, string Name);
public sealed record CustomerDto(Guid Id, string Name);

[Mapper]
public partial class CustomerMapper
{
    public partial CustomerDto ToDto(Customer source);
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

[ValueObject]
public readonly record struct MoneyAmount
{
    public decimal Amount { get; }
    private MoneyAmount(decimal amount) => Amount = amount;
    public static MoneyAmount Create(decimal amount) => new(amount);
}

public sealed record InvoiceDto(decimal Total);
public sealed record Invoice(MoneyAmount Total);

[Mapper]
public partial class InvoiceMapper
{
    public partial Invoice ToDomain(InvoiceDto dto);
}
```

### 8. Best Practices
- Model `[ValueObject]` identifiers as `readonly record struct` for zero heap allocations.

### 9. Performance Profile
`0 B` heap allocation for `readonly record struct` value objects.

### 10. Common Errors
- Adding a second public instance property to a `[ValueObject]` type, which prevents single-value resolution.

### 11. When to Use
For DDD value-type identifiers and scalar wrappers owned by your solution.

### 12. When NOT to Use
For multi-property value objects like `Address(Street, City, Zip)` — map those with a companion partial sub-mapper method instead.

---

## `EricksonLopez.Mapper.GenerateMapperRegistrationAttribute` & `MapperServiceLifetime`

### 1. Signature
```csharp
public enum MapperServiceLifetime
{
    Singleton = 0,
    Scoped = 1,
    Transient = 2
}

[AttributeUsage(AttributeTargets.Assembly, Inherited = false, AllowMultiple = false)]
public sealed class GenerateMapperRegistrationAttribute : Attribute
{
    public GenerateMapperRegistrationAttribute();
    public string? MethodName { get; set; }
    public string? ClassName { get; set; }
    public MapperServiceLifetime Lifetime { get; set; } = MapperServiceLifetime.Singleton;
    public bool IsPublic { get; set; } = true;
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `None` | — | Parameterless assembly attribute configured via optional properties (`MethodName`, `ClassName`, `Lifetime`, `IsPublic`). | Parameterless entry / type-level contract | N/A |

### 3. Returns
Causes `DependencyInjectionEmitter` to emit `Add{SanitizedAssemblyName}Mappers(this IServiceCollection services)` (or customized name) in namespace `EricksonLopez.Mapper`.

### 4. Exceptions & Failure Contracts
- **Compile-Time (`ELM028`)**: Emitted if `Microsoft.Extensions.DependencyInjection.IServiceCollection` is not referenced in the compilation.
- **Runtime**: Generated extension method throws `ArgumentNullException` if `services` is `null`.

### 5. Remarks
Registers accessible non-static `[Mapper]` classes and concrete `*Impl` implementations for `[Mapper]` partial interfaces using `TryAddSingleton` / `TryAddScoped` / `TryAddTransient`. Static mappers and `IConverter<,>` implementations are not auto-registered.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration]
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;

[assembly: GenerateMapperRegistration(
    ClassName = "ApplicationMapperServiceCollectionExtensions",
    MethodName = "AddApplicationMappers",
    Lifetime = MapperServiceLifetime.Scoped,
    IsPublic = false)]
```

### 8. Best Practices
- Keep the default assembly-scoped naming (`Add{SanitizedAssemblyName}Mappers`) in multi-assembly Clean Architecture solutions to avoid `CS0121` method ambiguity (`DI-001`).

### 9. Performance Profile
One-time startup `TryAdd*` service registration; `0 B` per-mapping overhead.

### 10. Common Errors
- Forgetting to install `Microsoft.Extensions.DependencyInjection.Abstractions` / `Microsoft.Extensions.DependencyInjection` (`ELM028`).

### 11. When to Use
In any assembly registering non-static mappers with `IServiceCollection`.

### 12. When NOT to Use
In pure static-mapper assemblies or `Domain` libraries that have no DI dependency.

---

## `EricksonLopez.Mapper.IConverter<in TSource, out TDestination>.Convert`

### 1. Signature
```csharp
public interface IConverter<in TSource, out TDestination>
{
    TDestination Convert(TSource source);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `source` | `TSource` | Contravariant source instance to convert. | Must satisfy contract type and state invariants | None (required) |

### 3. Returns
A converted instance of covariant `TDestination`.

### 4. Exceptions & Failure Contracts
Implementations must throw `ArgumentNullException` on unexpected `null` reference inputs or documented domain validation exceptions.

### 5. Remarks
Supports contravariant `in TSource` and covariant `out TDestination` (`ABS-002`), enabling polymorphic assignment and variance-aware `ELM013` resolution.

### 6. Basic Example
```csharp
using System;
using EricksonLopez.Mapper;

public sealed class UppercaseConverter : IConverter<string, string>
{
    public string Convert(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.ToUpperInvariant();
    }
}
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.Mapper;

public record BaseInput(string Name);
public sealed record DerivedInput(string Name, int Age) : BaseInput(Name);
public record BaseOutput(string Display);
public sealed record DerivedOutput(string Display, int Length) : BaseOutput(Display);

public sealed class CovariantConverter : IConverter<BaseInput, DerivedOutput>
{
    public DerivedOutput Convert(BaseInput source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new DerivedOutput(source.Name, source.Name.Length);
    }
}
```

### 8. Best Practices
- Keep implementations stateless and pure whenever possible so they can be cached safely as singletons.

### 9. Performance Profile
Direct virtual/interface dispatch compatible with JIT devirtualization and Native AOT.

### 10. Common Errors
- Mutating shared state inside `Convert` without synchronization.

### 11. When to Use
For custom transformations, DI-injected seams, `DomainPrimitives`, and `Mapster` adapters.

### 12. When NOT to Use
When generated property/constructor mapping already handles the conversion.

---

## `EricksonLopez.Mapper.DomainPrimitives` Converters

### 1. Signature
```csharp
public sealed class DomainPrimitiveToValueConverter<TPrimitive, TValue> : IConverter<TPrimitive, TValue>
    where TPrimitive : struct, IDomainPrimitive<TPrimitive, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    public DomainPrimitiveToValueConverter();
    public TValue Convert(TPrimitive source);
}

public sealed class StrongIdToValueConverter<TStrongId, TValue> : IConverter<TStrongId, TValue>
    where TStrongId : struct, IStrongId<TStrongId, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    public StrongIdToValueConverter();
    public TValue Convert(TStrongId source);
}

public sealed class ValueToDomainPrimitiveConverter<TValue, TPrimitive> : IConverter<TValue, TPrimitive>
    where TPrimitive : struct, IDomainPrimitive<TPrimitive, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    public ValueToDomainPrimitiveConverter();
    public TPrimitive Convert(TValue source);
}

public sealed class ValueToStrongIdConverter<TValue, TStrongId> : IConverter<TValue, TStrongId>
    where TStrongId : struct, IStrongId<TStrongId, TValue>
    where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
{
    public ValueToStrongIdConverter();
    public TStrongId Convert(TValue source);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `source` | `TPrimitive` / `TStrongId` / `TValue` | Struct domain primitive/strong ID or its underlying `notnull` comparable/equatable scalar value. | Must satisfy contract type and state invariants | None (required) |

### 3. Returns
The unwrapped `TValue` (`source.Value`) or wrapped `TPrimitive`/`TStrongId` (`Create(source)`).

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: `ValueToDomainPrimitiveConverter` and `ValueToStrongIdConverter` throw `ArgumentNullException` when `TValue` is a reference type and `source` is `null` (using zero-boxing `Unsafe.As<TValue, object?>`).
- **Domain Validation**: `Create(source)` may throw domain validation exceptions defined by the primitive.

### 5. Remarks
Requires `EricksonLopez.DomainPrimitives.Abstractions` `4.0.0` (`struct` constraint on primitives/IDs). Fully Native AOT compatible and zero-boxing.

### 6. Basic Example
```csharp
using System;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.Mapper.DomainPrimitives;

// Assuming CustomerId : struct, IStrongId<CustomerId, Guid>
public static class StrongIdUsage
{
    public static Guid Unwrap<TStrongId>(TStrongId id)
        where TStrongId : struct, IStrongId<TStrongId, Guid>
        => new StrongIdToValueConverter<TStrongId, Guid>().Convert(id);
}
```

### 7. Advanced Example
```csharp
using System;
using EricksonLopez.DomainPrimitives;
using EricksonLopez.Mapper.DomainPrimitives;

public static class DomainRoundTrip
{
    public static TPrimitive Hydrate<TValue, TPrimitive>(TValue raw)
        where TPrimitive : struct, IDomainPrimitive<TPrimitive, TValue>
        where TValue : notnull, IComparable<TValue>, IEquatable<TValue>
        => new ValueToDomainPrimitiveConverter<TValue, TPrimitive>().Convert(raw);
}
```

### 8. Best Practices
- Register these converters as singletons or use `[UseConverter(typeof(...))]` for explicit boundary conversions.

### 9. Performance Profile
`0 B` heap allocation and zero struct boxing (`!typeof(TValue).IsValueType` branch elided by RyuJIT/AOT).

### 10. Common Errors
- Attempting to pass a `class`-based primitive (rejected at compile time by the `where TPrimitive : struct` constraint).

### 11. When to Use
When bridging `EricksonLopez.DomainPrimitives` v4 value-type IDs and primitives with DTOs or Dapper/EF layers.

### 12. When NOT to Use
For lightweight custom `[ValueObject]` types that do not implement `IDomainPrimitive` or `IStrongId` (the generator handles `[ValueObject]` directly).

---

## `EricksonLopez.Mapper.Result.ResultMappingExtensions.Map`

### 1. Signature
```csharp
public static Result<TDest> Map<TSource, TDest>(
    this Result<TSource> result,
    Func<TSource, TDest> mapFunc);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `result` | `Result<TSource>` | Source `Result<TSource>` struct. | Must satisfy contract type and state invariants | None (required) |
| `mapFunc` | `Func<TSource, TDest>` | Non-null projection delegate (typically a generated mapper method group). | Non-null projection delegate (typically a generated mapper method group) | None (required) |

### 3. Returns
`Result<TDest>.Success(mapFunc(result.Value))` if `result.IsSuccess`; otherwise `Result<TDest>.Failure(result.Error)`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `mapFunc` is `null`.
- **Expected Failure Flow**: Domain errors in `result` propagate as `Result<TDest>.Failure(result.Error)` without throwing or invoking `mapFunc`.

### 5. Remarks
Implements Railway-Oriented Programming (ROP) projection with zero intermediate allocations.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public sealed record Item(int Id);
public sealed record ItemDto(int Id);

public static class ResultMapExample
{
    public static Result<ItemDto> Project(Result<Item> source)
        => source.Map(item => new ItemDto(item.Id));
}
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public sealed record Order(int Id, decimal Total);
public sealed record OrderDto(int Id, decimal Total);

[Mapper]
public static partial class OrderMapper
{
    public static partial OrderDto ToDto(Order source);
}

public static class OrderPipeline
{
    public static Result<OrderDto> Handle(Result<Order> orderResult)
        => orderResult.Map(OrderMapper.ToDto);
}
```

### 8. Best Practices
- Pass static `[Mapper]` method groups (`OrderMapper.ToDto`) directly for optimal code clarity.

### 9. Performance Profile
`0 B` framework overhead; struct `Result<T>` returned by value.

### 10. Common Errors
- Passing a `null` delegate (`ArgumentNullException`).

### 11. When to Use
To project successful `Result<T>` values into DTOs without `if (result.IsFailure)` boilerplate.

### 12. When NOT to Use
When the mapping itself can return a `Result<TDest>` validation failure (use `Result.Bind` from `EricksonLopez.Result`).

---

## `EricksonLopez.Mapper.Result.ResultMappingExtensions.MapAsync`

### 1. Signature
```csharp
public static Task<Result<TDest>> MapAsync<TSource, TDest>(
    this Task<Result<TSource>> resultTask,
    Func<TSource, TDest> mapFunc);

public static ValueTask<Result<TDest>> MapAsync<TSource, TDest>(
    this ValueTask<Result<TSource>> resultTask,
    Func<TSource, TDest> mapFunc);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `resultTask` | `Task<Result<TSource>>` or `ValueTask<Result<TSource>>` | Asynchronous operation returning `Result<TSource>`. `Task` overload rejects `null`. | Must satisfy contract type and state invariants | None (required) |
| `mapFunc` | `Func<TSource, TDest>` | Non-null synchronous projection delegate. | Non-null synchronous projection delegate | None (required) |

### 3. Returns
`Task<Result<TDest>>` or `ValueTask<Result<TDest>>` with mapped value or propagated `Error`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `mapFunc` is `null` (or `resultTask` is `null` on the `Task` overload).
- **Expected Failure Flow**: Propagates `Result.Failure` without executing `mapFunc`.

### 5. Remarks
Awaits with `.ConfigureAwait(false)` to prevent synchronization-context deadlocks.

### 6. Basic Example
```csharp
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class AsyncMapExample
{
    public static Task<Result<string>> ProjectAsync(Task<Result<int>> task)
        => task.MapAsync(x => x.ToString());
}
```

### 7. Advanced Example
```csharp
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class ValueTaskMapExample
{
    public static ValueTask<Result<string>> ProjectCachedAsync(ValueTask<Result<int>> cached)
        => cached.MapAsync(x => $"Item-{x}");
}
```

### 8. Best Practices
- Prefer the `ValueTask<Result<TSource>>` overload for cache-hit hot paths that complete synchronously.

### 9. Performance Profile
`ConfigureAwait(false)` avoids context capture; `ValueTask` overload avoids `Task` allocation on synchronous completion.

### 10. Common Errors
- Awaiting a `ValueTask` more than once before calling `MapAsync`.

### 11. When to Use
In async Application handlers chaining repository `Task<Result<T>>` / `ValueTask<Result<T>>` calls directly into DTOs.

### 12. When NOT to Use
When the transformation function itself is asynchronous.

---

## `EricksonLopez.Mapper.Result.ResultMappingExtensions.MapList`

### 1. Signature
```csharp
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<IEnumerable<TSource>> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<List<TSource>> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<TSource[]> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<IReadOnlyList<TSource>> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<IReadOnlyCollection<TSource>> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<IList<TSource>> result, Func<TSource, TDest> mapFunc);
public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(this Result<ICollection<TSource>> result, Func<TSource, TDest> mapFunc);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `result` | `Result<TCollection>` | Source result encapsulating one of the 7 supported collection types. | Must satisfy contract type and state invariants | None (required) |
| `mapFunc` | `Func<TSource, TDest>` | Non-null item projection delegate. | Non-null item projection delegate | None (required) |

### 3. Returns
`Result<IReadOnlyList<TDest>>` containing pre-sized mapped items, or `Result<IReadOnlyList<TDest>>.Failure(result.Error)`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `mapFunc` is `null`; throws `InvalidOperationException` if `result.IsSuccess` and `result.Value` is `null`.

### 5. Remarks
Dedicated overloads (`List<T>`, `T[]`, `IReadOnlyList<T>`, `IList<T>`) use indexed `for` loops to avoid enumerator boxing and pre-size output `List<TDest>(Count)`.

### 6. Basic Example
```csharp
using System.Collections.Generic;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class ListMapExample
{
    public static Result<IReadOnlyList<string>> ProjectIds(Result<List<int>> ids)
        => ids.MapList(id => id.ToString());
}
```

### 7. Advanced Example
```csharp
using System.Collections.Generic;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class ArrayAndReadOnlyMapExample
{
    public static Result<IReadOnlyList<int>> ProjectLengths(Result<string[]> names)
        => names.MapList(n => n.Length);
}
```

### 8. Best Practices
- Use concrete `Result<List<T>>` or `Result<T[]>` overloads so C# infers `TSource` and `TDest` automatically with indexed loop speed.

### 9. Performance Profile
Single pre-sized `List<TDest>` allocation; zero LINQ `Select`/`ToList` iterator overhead.

### 10. Common Errors
- Returning `Result<List<T>>.Success(null!)`, which throws `InvalidOperationException` (`NullCollectionMessage`).

### 11. When to Use
When projecting collection query results inside `Result<T>`.

### 12. When NOT to Use
For single-item results (use `Map`) or streaming `IAsyncEnumerable<T>`.

---

## `EricksonLopez.Mapper.Result.ResultMappingExtensions.MapListAsync`

### 1. Signature
```csharp
// Task<Result<TCollection>> overloads (7)
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<IEnumerable<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<List<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<TSource[]>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<IReadOnlyList<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<IReadOnlyCollection<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<IList<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this Task<Result<ICollection<TSource>>> resultTask, Func<TSource, TDest> mapFunc);

// ValueTask<Result<TCollection>> overloads (7)
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<IEnumerable<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<List<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<TSource[]>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<IReadOnlyList<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<IReadOnlyCollection<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<IList<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
public static ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(this ValueTask<Result<ICollection<TSource>>> resultTask, Func<TSource, TDest> mapFunc);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `resultTask` | `Task<Result<TCollection>>` or `ValueTask<Result<TCollection>>` | Async task yielding a collection result. `Task` overloads guard against `null`. | Must satisfy contract type and state invariants | None (required) |
| `mapFunc` | `Func<TSource, TDest>` | Non-null item projection delegate. | Non-null item projection delegate | None (required) |

### 3. Returns
`Task<Result<IReadOnlyList<TDest>>>` or `ValueTask<Result<IReadOnlyList<TDest>>>`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: `ArgumentNullException` for `null` `mapFunc` (and `null` `resultTask` on `Task` overloads); `InvalidOperationException` if `Result` succeeded with a `null` collection.

### 5. Remarks
All 14 overloads use `.ConfigureAwait(false)` and delegate to `MapList`.

### 6. Basic Example
```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class AsyncListMapExample
{
    public static Task<Result<IReadOnlyList<string>>> ProjectAsync(Task<Result<List<int>>> task)
        => task.MapListAsync(x => x.ToString());
}
```

### 7. Advanced Example
```csharp
using System.Collections.Generic;
using System.Threading.Tasks;
using EricksonLopez.Mapper.Result;
using EricksonLopez.Result;

public static class CachedListMapExample
{
    public static ValueTask<Result<IReadOnlyList<string>>> ProjectCachedAsync(ValueTask<Result<IReadOnlyList<int>>> valueTask)
        => valueTask.MapListAsync(x => $"#{x}");
}
```

### 8. Best Practices
- Use `ValueTask` overloads for cached read endpoints; pass static mapper method groups to avoid closure allocations.

### 9. Performance Profile
Single pre-sized output list allocation; zero LINQ enumerator overhead.

### 10. Common Errors
- Returning `null` inside a successful `Result<TCollection>`, causing `InvalidOperationException`.

### 11. When to Use
In async query handlers returning `Result<List<T>>`, `Result<IReadOnlyList<T>>`, `Result<T[]>`, or `Result<IEnumerable<T>>`.

### 12. When NOT to Use
For single-item async results (use `MapAsync`).

---

## `EricksonLopez.Mapper.Mapster.MapsterConverter<TSource, TDestination>`

### 1. Signature
```csharp
public sealed class MapsterConverter<TSource, TDestination> : IConverter<TSource, TDestination>
{
    [RequiresUnreferencedCode("Mapster uses reflection internally and is not compatible with AOT or trimmed builds.")]
    [RequiresDynamicCode("Mapster uses reflection internally and is not compatible with AOT or trimmed builds.")]
    public MapsterConverter(TypeAdapterConfig config);

    public TDestination Convert(TSource source);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `config` | `TypeAdapterConfig` | Non-null, isolated Mapster `TypeAdapterConfig` instance (`MAPS-001`). | Non-null, isolated Mapster `TypeAdapterConfig` instance (`MAPS-001`) | None (required) |
| `source` | `TSource` | Non-null source instance (throws `ArgumentNullException` for `null` references or `Nullable<T>` with no value). | Non-null source instance (throws `ArgumentNullException` for `null` references or `Nullable<T>` with no value) | None (required) |

### 3. Returns
`TDestination` mapped via `source.Adapt<TSource, TDestination>(_config)`.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` when `config` is `null` or `source` is `null` (including `Nullable<T>`).
- **AOT Warnings**: Emits `IL2026` and `IL3050` in trimmed/AOT builds by design (`IsAotCompatible=false`, `IsTrimmable=false`).

### 5. Remarks
The parameterless `GlobalSettings` constructor was removed in v3.0.0 (`MAPS-001`) to prevent cross-tenant static config contamination.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.Mapster;
using Mapster;

public sealed record Src(string Name);
public sealed class Dst { public string Name { get; set; } = string.Empty; }

#pragma warning disable IL2026, IL3050
public static class MapsterBridgeUsage
{
    public static Dst ConvertIsolated(Src src)
    {
        var config = new TypeAdapterConfig();
        IConverter<Src, Dst> converter = new MapsterConverter<Src, Dst>(config);
        return converter.Convert(src);
    }
}
#pragma warning restore IL2026, IL3050
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper.Mapster;
using Mapster;

public sealed record LegacyRow(string RawName);
public sealed class ModernDto { public string CleanName { get; set; } = string.Empty; }

#pragma warning disable IL2026, IL3050
public static class ConfiguredMapsterBridge
{
    public static ModernDto ConvertWithRule(LegacyRow row)
    {
        var config = new TypeAdapterConfig();
        config.NewConfig<LegacyRow, ModernDto>()
            .Map(d => d.CleanName, s => s.RawName.Trim().ToUpperInvariant());
        return new MapsterConverter<LegacyRow, ModernDto>(config).Convert(row);
    }
}
#pragma warning restore IL2026, IL3050
```

### 8. Best Practices
- Isolate `TypeAdapterConfig` instances per module/tenant and migrate hot paths to compile-time `[Mapper]` classes.

### 9. Performance Profile
Reflection + dynamic expression compilation overhead inherited from Mapster; non-AOT.

### 10. Common Errors
- Attempting to deploy `EricksonLopez.Mapper.Mapster` inside `<PublishAot>true</PublishAot>` binaries (`IL2026`/`IL3050`).

### 11. When to Use
During phased migrations from Mapster to `EricksonLopez.Mapper` in non-AOT hosts.

### 12. When NOT to Use
In Native AOT / trimmed deployments or greenfield `.NET 10` services.

---

## `EricksonLopez.Mapper.Mapster.MapsterMapperExtensions.UseConverter`

### 1. Signature
```csharp
[RequiresUnreferencedCode("Mapster uses reflection internally and is not compatible with AOT or trimmed builds.")]
[RequiresDynamicCode("Mapster uses reflection internally and is not compatible with AOT or trimmed builds.")]
public static TypeAdapterConfig UseConverter<TSource, TDestination>(
    this TypeAdapterConfig config,
    IConverter<TSource, TDestination> converter);
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `config` | `TypeAdapterConfig` | Non-null Mapster configuration to update. | Non-null Mapster configuration to update | None (required) |
| `converter` | `IConverter<TSource, TDestination>` | Non-null converter instance registered via `MapWith`. | Non-null converter instance registered via `MapWith` | None (required) |

### 3. Returns
The mutated `TypeAdapterConfig` for fluent chaining.

### 4. Exceptions & Failure Contracts
- **Guard Exceptions**: Throws `ArgumentNullException` if `config` or `converter` is `null`.

### 5. Remarks
Lets legacy Mapster pipelines reuse AOT-safe `EricksonLopez.Mapper` `IConverter<TSource, TDestination>` implementations.

### 6. Basic Example
```csharp
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.Mapster;
using Mapster;

#pragma warning disable IL2026, IL3050
public static class UseConverterBasic
{
    public static TypeAdapterConfig Configure(IConverter<string, int> converter)
        => new TypeAdapterConfig().UseConverter(converter);
}
#pragma warning restore IL2026, IL3050
```

### 7. Advanced Example
```csharp
using EricksonLopez.Mapper;
using EricksonLopez.Mapper.Mapster;
using Mapster;

#pragma warning disable IL2026, IL3050
public static class UseConverterAdvanced
{
    public static int RunAdapted(string raw, IConverter<string, int> converter)
    {
        var config = new TypeAdapterConfig().UseConverter(converter);
        return raw.Adapt<int>(config);
    }
}
#pragma warning restore IL2026, IL3050
```

### 8. Best Practices
- Pass explicit `TypeAdapterConfig` instances into `.Adapt<TDest>(config)` instead of relying on `TypeAdapterConfig.GlobalSettings`.

### 9. Performance Profile
Delegates directly to `converter.Convert(src)` inside Mapster's configured adapter pipeline.

### 10. Common Errors
- Passing `null` `config` or `converter` (`ArgumentNullException`).

### 11. When to Use
When plugging `EricksonLopez.Mapper` converters into an existing Mapster configuration during migration.

### 12. When NOT to Use
In Native AOT services (invoke `IConverter` or `[UseConverter]` on `[Mapper]` directly).

---

## Roslyn Generator, Analyzer (`ELM001`–`ELM030`) & CodeFix Providers

### 1. Signature
```csharp
[Generator]
public class MapperGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context);
}

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class MapperAnalyzer : DiagnosticAnalyzer
{
    public static readonly DiagnosticDescriptor UsesReflection; // ELM008
    public static readonly DiagnosticDescriptor UsesDynamic;    // ELM009
    public static readonly DiagnosticDescriptor MustBePartial;  // ELM012
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; }
    public override void Initialize(AnalysisContext context);
}
```

### 2. Parameters
| Parameter | Type | Description | Invariants / Constraints | Default |
|---|---|---|---|---|
| `context` | `IncrementalGeneratorInitializationContext` / `AnalysisContext` | Provided automatically by the Roslyn compiler host (`netstandard2.0`). | Non-null reference required (`ArgumentNullException` if `null`) | None (required) |

### 3. Returns
Compile-time `*.g.cs` files, `{SanitizedAssemblyName}MapperServiceCollectionExtensions.g.cs`, compiler diagnostics (`ELM001`–`ELM030`, excluding retired `ELM019`–`ELM024`), and 6 IDE CodeFixes (`MakePartialCodeFixProvider`, `MapIgnoreCodeFixProvider`, `MapPropertyCodeFixProvider`, `MapNullFallbackCodeFixProvider`, `MapFactoryCodeFixProvider`, `AddPartialMappingMethodCodeFixProvider`).

### 4. Exceptions & Failure Contracts
- Never throws unhandled exceptions to the compiler; reports structured `Diagnostic` descriptors (`ELM001`–`ELM030`) with exact source spans.

### 5. Remarks
Consumed automatically by `EricksonLopez.Mapper` or explicitly via `<ProjectReference ... OutputItemType="Analyzer" ReferenceOutputAssembly="false" />`. See [Diagnostic Rules Reference](rules/index.md) for all active `ELM` rules.

### 6. Basic Example
```xml
<!-- Consuming Roslyn components directly via ProjectReference -->
<ProjectReference Include="..\..\src\EricksonLopez.Mapper.Generator\EricksonLopez.Mapper.Generator.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
<ProjectReference Include="..\..\src\EricksonLopez.Mapper.Analyzers\EricksonLopez.Mapper.Analyzers.csproj"
                  OutputItemType="Analyzer"
                  ReferenceOutputAssembly="false" />
```

### 7. Advanced Example
```xml
<!-- Emit physical *.g.cs files for inspection and debugging -->
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

### 8. Best Practices
- Enable `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` so warnings like `ELM015`, `ELM016`, `ELM018`, `ELM025`, `ELM029`, and `ELM030` are caught during CI.

### 9. Performance Profile
Incremental value-equatable pipeline (`EquatableArray<T>`) skips code regeneration when `[Mapper]` models are unchanged.

### 10. Common Errors
- Referencing `EricksonLopez.Mapper.Generator` or `Analyzers` without `OutputItemType="Analyzer" ReferenceOutputAssembly="false"`, which treats them as runtime dependencies instead of compiler analyzers.

### 11. When to Use
Automatically active in every project referencing `EricksonLopez.Mapper`.

### 12. When NOT to Use
Do not reference `MapperGenerator` or `MapperAnalyzer` as runtime libraries.
