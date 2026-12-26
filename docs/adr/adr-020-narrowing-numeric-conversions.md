# ADR-020: Narrowing Numeric Conversions and Checked Overflow Policy

## Status
Accepted (Updated for v3.0.0)

## Date
2026-09-04 (Updated: 2026-12-10)

## Context

Silent bit truncation when narrowing integers (e.g., `long.MaxValue` cast unchecked to `(int)` producing `-1`) causes insidious data corruption, while converting 128-bit `decimal` to binary floating-point (`float`/`double`/`Half`) destroys base-10 monetary precision.

## Decision

1. **Checked Integer Narrowing**:
   - All narrowing conversions targeting integral types (e.g., `long -> int`, `int -> short`, `ulong -> long`, `double -> int`) emit **`checked(({targetType})({source}))`**, throwing `System.OverflowException` at runtime rather than silently wrapping or truncating bits.
   - Emits compile-time warning **[`ELM015`](../rules/elm015.md)** (including precision-losing `int/uint -> float` and `long/ulong -> double` conversions).
2. **Binary Floating-Point Narrowing**:
   - Narrowing conversions targeting binary floating-point types (`double -> float`, `float -> Half`) emit `({targetType})({source})` and warning `ELM015`.
3. **`decimal` to Binary Floating-Point (`ELM025`)**:
   - Converting `decimal` to `float`, `double`, or `Half` emits `({targetType})({source})` alongside dedicated warning **[`ELM025`](../rules/elm025.md)** (`DecimalToFloatingPointPrecisionLoss`).
4. **Strict Opt-In**:
   - Projects disallowing narrowing or precision loss can elevate `ELM015` / `ELM025` to errors via `<WarningsAsErrors>ELM015;ELM025</WarningsAsErrors>` or `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.

## Consequences

### Positive
- Eliminates silent two's-complement bit truncation on integer narrowing.
- Distinct diagnostic (`ELM025`) alerts teams to financial precision loss from `decimal -> float/double/Half`.

### Negative
- Runtime callers passing out-of-range values to narrowing integer mappings receive `OverflowException` instead of truncated values.
