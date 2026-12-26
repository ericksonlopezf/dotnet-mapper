# ADR-013: Diagnostic Strategy and Error Reporting (`ELM001`–`ELM030`)

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-13 (Updated: 2026-12-10)

**Deciders**: EricksonLopez.Mapper Architecture Team

## Context

A source generator and compile-time analyzer must communicate failures and warnings clearly, deterministically, and precisely without crashing Roslyn (`StackOverflowException`, `ArgumentException`) on malformed or incomplete IDE inputs.

## Decision

A formal, stable catalog of diagnostics `ELM001`–`ELM030` is defined (with `ELM019`–`ELM024` permanently retired/reserved). Every diagnostic is reported via Roslyn against a real syntax `Location` so IDE squiggles and `#pragma warning disable ELMxxx` directives work deterministically.

### Complete Diagnostic Catalog

| Diagnostic ID | Title | Severity | Component | Description |
| :--- | :--- | :--- | :--- | :--- |
| `ELM001` | Unmapped Destination Member | Error | Generator | Destination member has no source mapping under `StrictMapping = true`. |
| `ELM002` | Missing Factory or Constructor | Error | Generator | Destination type has no accessible constructors or factory methods. |
| `ELM003` | Unsupported Conversion | Error | Generator | Incompatible source/destination types or recursive VO cycle. |
| `ELM004` | Nullability Mismatch | Error | Generator | Nullable source (or element) mapped to non-nullable destination without `[MapNullFallback]`. |
| `ELM005` | Ambiguous Property Match | Error | Generator | Multiple case-insensitive or diamond interface source properties match. |
| `ELM006` | Missing Constructor Mapping | Error | Generator | Destination lacks supported constructor/setters (e.g., field-only DTO or `ValueTuple`). |
| `ELM007` | Ambiguous Constructor | Error | Generator | Destination has multiple parameterized constructors without `[MapFactory]`. |
| `ELM008` | Mapper Uses Reflection | Error | Analyzer | Mapper uses `System.Reflection`, `Activator`, `Marshal`, `RuntimeHelpers`, `FormatterServices`, or `[UnsafeAccessor]`. |
| `ELM009` | Mapper Uses Dynamic | Error | Analyzer | Mapper uses C# `dynamic` (`TypeKind.Dynamic`). |
| `ELM010` | Circular Mapping Reference | Error | Generator | Cycle detected across intra-mapper or cross-mapper/polymorphic calls. |
| `ELM011` | Incomplete Polymorphism | Warning | Generator | Abstract base target does not cover all known subtypes via `[MapDerivedType]`. |
| `ELM012` | Mapper Must Be Partial | Error | Analyzer | `[Mapper]` class or `record` (or enclosing type) lacks `partial` (interfaces excluded). |
| `ELM013` | Invalid Converter Type | Error | Generator | `[UseConverter]` type/field does not implement variance-aware `IConverter<S, D>` or lacks accessible parameterless ctor. |
| `ELM014` | Enum Member Has No Destination Equivalent | Error / Warning | Generator | Source enum member has no destination equivalent (`Error` if strict, `Warning` if non-strict). |
| `ELM015` | Narrowing Numeric Conversion | Warning | Generator | Narrowing numeric conversion (`long -> int`, `int -> float`, `double -> float`, etc.) risks overflow or precision loss. |
| `ELM016` | String to Enum Parsing Runtime Risk | Warning | Generator | Unconstrained `string -> enum` mapping carries runtime parsing risk (suppressible via `#pragma`). |
| `ELM017` | MapFactory Method Not Found | Error | Generator | `[MapFactory]` method not found or incompatible on destination type. |
| `ELM018` | Duplicate MapProperty Destination | Warning | Generator | Destination member targeted by multiple `[MapProperty]` attributes. |
| `ELM019`–`ELM024` | *(Retired / Reserved)* | N/A | N/A | Permanently retired IDs from pre-v1.0 experiments; never reused. |
| `ELM025` | Decimal to Floating-Point Precision Loss | Warning | Generator | Converting 128-bit `decimal` to `float`/`double`/`Half` destroys base-10 precision. |
| `ELM026` | Invalid Expression or Identifier | Error | Generator | Invalid C# expression or identifier in `[MapValue]`, `[MapNullFallback]`, `[MapFactory]`, or `[UseConverter(string)]`. |
| `ELM027` | Unresolvable Property Path | Error | Generator | Unresolvable dotted path segment in `[MapProperty]`. |
| `ELM028` | Unsupported Mapper Declaration | Error | Generator | 2-param `void` update method (`ADR-D05`), open generic mapper/method, omitted `required` member, or missing `IServiceCollection`. |
| `ELM029` | Invalid or Contradictory Attribute Usage | Warning | Generator | Unknown member in `[MapIgnore]`/`[MapIgnoreSource]`, duplicate `[MapValue]`/`[MapNullFallback]`, or `[MapIgnore]` + `[MapProperty]` conflict. |
| `ELM030` | Temporal Precision Loss | Warning | Generator | Implicit `DateTimeOffset -> DateTime` loses offset and normalizes via `.UtcDateTime`. |

See [docs/rules/index.md](../rules/index.md) for per-rule documentation (`elm001.md`–`elm030.md`).

## Code Fix Providers

`EricksonLopez.Mapper.Analyzers` delivers 6 Roslyn IDE Code Fix Providers:
1. `MakePartialCodeFixProvider` (`ELM012`)
2. `MapIgnoreCodeFixProvider` (`ELM001`)
3. `MapPropertyCodeFixProvider` (`ELM001`)
4. `MapNullFallbackCodeFixProvider` (`ELM004`)
5. `MapFactoryCodeFixProvider` (`ELM007`)
6. `AddPartialMappingMethodCodeFixProvider` (`ELM003`)

## Consequences

### Positive
- 1:1 parity between active descriptors in code and `docs/rules/elm*.md`.
- Cooperative, exception-free Roslyn execution even on incomplete syntax trees.
