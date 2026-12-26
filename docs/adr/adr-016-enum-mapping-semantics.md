# ADR-016: Enum Mapping Semantics, Flags, and Safety Guarantees

## Status
Accepted (Updated for v3.0.0)

## Date
2026-08-19 (Updated: 2026-12-10)

## Context

Enumerations in distributed .NET systems cross domain, persistence, and API boundaries (`Enum -> Enum`, `[Flags]`, `int <-> Enum`, `Enum <-> string`). Unchecked casts on mismatched underlying values or undefined numeric strings silently corrupt domain state.

## Decision

### 1. `EnumMappingStrategy.ByName` (Default)
- **Zero-Cost Gate 1 Cast**: When all source member names exist in the destination enum with identical constant values (and no `[MapEnumValue]` overrides exist), emits `(TargetEnum)(source.Property)`.
- **Bitwise `[Flags]` Decomposition**: When both source and destination enums carry `[Flags]`, emits a zero-allocation bitwise decomposition checking undefined bits and throwing `ArgumentOutOfRangeException` on unmapped bits.
- **Pattern-Matching `switch` Expression**: When underlying values differ or `[MapEnumValue]` overrides are present, emits an explicit `switch` expression whose fallback arm throws `global::System.ArgumentOutOfRangeException`.
- **`IgnoreCase = true`**: Propagated to both `ByName` matching and `string -> Enum` parsing.
- **`ELM014`**: Emits `Error` under `StrictMapping = true` and `Warning` under `StrictMapping = false` when a source member has no destination equivalent.

### 2. `EnumMappingStrategy.ByValue`
- **`[Flags]` Target Validation**: Validates combined bits against the destination enum's `definedMask`, throwing `InvalidOperationException` on undefined bits.
- **Non-Flags Target Validation**: Emits `global::System.Enum.IsDefined<TDst>((TDst)(val)) ? ... : throw new global::System.InvalidOperationException(...)`.
- **`ELM014`**: Emitted as `Error` under `StrictMapping = true` if source values lack matching target constants.

### 3. `Enum <-> string` and Integral Conversions
- **`Enum -> string`**: Non-flags enums emit an exhaustive `switch` expression returning `nameof(...)` literals (0 B heap allocation); `[Flags]` enums and undefined values call `.ToString()`.
- **`string -> Enum`**: Emits `Enum.Parse<TEnum>(value, ignoreCase)` followed by `Enum.IsDefined<TEnum>` (or `[Flags]` `definedMask` validation), throwing `ArgumentOutOfRangeException` on numeric strings like `"99999"` that do not correspond to defined enum members. Emits suppressible warning `ELM016`.
- **`Integral <-> Enum`**: Direct compile-time casts (`(TargetEnum)(val)` / `(int)(val)`).

### 4. Configuration Precedence
$$\textbf{Method } (\texttt{[EnumMappingStrategy]}, \texttt{[MapEnumValue]}) > \textbf{Class/Interface} > \textbf{Assembly } (\texttt{[assembly: MapperDefaults]})$$

## Consequences

### Positive
- Zero silent corruption of `[Flags]` combinations or out-of-range numeric/string enum inputs.
- Zero heap allocation on standard `Enum -> string` conversions.
