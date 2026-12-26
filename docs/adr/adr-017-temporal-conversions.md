# ADR-017: Built-in Temporal Conversions and Timezone Safety

## Status
Accepted (Updated for v3.0.0)

## Date
2026-09-04 (Updated: 2026-12-10)

## Context

Implicitly constructing `new DateTimeOffset(dateTime)` when `dateTime.Kind == DateTimeKind.Unspecified` uses `TimeZoneInfo.Local`, causing non-deterministic timezone drift across servers and throwing `ArgumentOutOfRangeException` near `DateTime.MinValue`/`MaxValue` in non-UTC timezones. Conversely, converting `DateTimeOffset -> DateTime` discards offset information.

## Decision

Support explicit, single-evaluation, AOT-safe temporal conversions:

1. **`DateTime -> DateOnly`**: `global::System.DateOnly.FromDateTime({0})`.
2. **`DateOnly -> DateTime`**: `({0}).ToDateTime(global::System.TimeOnly.MinValue)`.
3. **`DateTimeOffset -> DateOnly`**: `global::System.DateOnly.FromDateTime(({0}).DateTime)`.
4. **`DateOnly -> DateTimeOffset`**: `new global::System.DateTimeOffset(({0}).ToDateTime(global::System.TimeOnly.MinValue, global::System.DateTimeKind.Utc))`.
5. **`DateTime -> DateTimeOffset`**: Evaluates the source expression **once** into `_dt{n}` and branches on `.Kind`:
   - `DateTimeKind.Unspecified` $\rightarrow$ `new DateTimeOffset(_dt, TimeSpan.Zero)` (deterministic UTC).
   - `DateTimeKind.Utc` $\rightarrow$ `new DateTimeOffset(_dt)`.
   - `DateTimeKind.Local` $\rightarrow$ `new DateTimeOffset(_dt.ToUniversalTime())` (avoids local timezone `MinValue`/`MaxValue` overflow).
6. **`DateTimeOffset -> DateTime`**: Emits `({0}).UtcDateTime` and raises compile-time warning **[`ELM030`](../rules/elm030.md)** (`TemporalPrecisionLoss`) alerting developers that offset metadata is discarded.

## Consequences

### Positive
- Deterministic UTC normalization free of server-local timezone drift and double-getter side effects.
- Explicit compile-time warning (`ELM030`) on offset loss.
