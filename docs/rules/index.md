# Diagnostic Rules Reference (`ELM001`–`ELM030`)

This directory contains the canonical reference documentation for every diagnostic emitted by `EricksonLopez.Mapper.Generator` and `EricksonLopez.Mapper.Analyzers`.

## Active Diagnostic Rules

| Rule ID | Title | Default Severity | Emitter | Documentation |
|---|---|---|---|---|
| `ELM001` | Unmapped destination member | Error | Generator | [elm001.md](elm001.md) |
| `ELM002` | Missing factory or constructor | Error | Generator | [elm002.md](elm002.md) |
| `ELM003` | Unsupported conversion | Error | Generator | [elm003.md](elm003.md) |
| `ELM004` | Nullability mismatch | Error | Generator | [elm004.md](elm004.md) |
| `ELM005` | Ambiguous property match | Error | Generator | [elm005.md](elm005.md) |
| `ELM006` | Missing constructor mapping | Error | Generator | [elm006.md](elm006.md) |
| `ELM007` | Ambiguous constructor | Error | Generator | [elm007.md](elm007.md) |
| `ELM008` | Mapper uses reflection | Error | Analyzer | [elm008.md](elm008.md) |
| `ELM009` | Mapper uses dynamic | Error | Analyzer | [elm009.md](elm009.md) |
| `ELM010` | Circular mapping reference | Error | Generator | [elm010.md](elm010.md) |
| `ELM011` | Incomplete polymorphism on abstract base type | Warning | Generator | [elm011.md](elm011.md) |
| `ELM012` | Mapper must be partial | Error | Analyzer | [elm012.md](elm012.md) |
| `ELM013` | Invalid converter type | Error | Generator | [elm013.md](elm013.md) |
| `ELM014` | Enum member has no destination equivalent | Error / Warning | Generator | [elm014.md](elm014.md) |
| `ELM015` | Narrowing numeric conversion potential data loss | Warning | Generator | [elm015.md](elm015.md) |
| `ELM016` | String to enum parsing runtime exception risk | Warning | Generator | [elm016.md](elm016.md) |
| `ELM017` | MapFactory method not found | Error | Generator | [elm017.md](elm017.md) |
| `ELM018` | Duplicate MapProperty destination member | Warning | Generator | [elm018.md](elm018.md) |
| `ELM025` | Decimal to floating-point precision loss | Warning | Generator | [elm025.md](elm025.md) |
| `ELM026` | Invalid expression or identifier | Error | Generator | [elm026.md](elm026.md) |
| `ELM027` | Unresolvable property path | Error | Generator | [elm027.md](elm027.md) |
| `ELM028` | Unsupported mapper declaration or missing dependency | Error | Generator | [elm028.md](elm028.md) |
| `ELM029` | Invalid or contradictory attribute usage | Warning | Generator | [elm029.md](elm029.md) |
| `ELM030` | Temporal precision loss | Warning | Generator | [elm030.md](elm030.md) |

## Retired / Permanently Reserved IDs (`ELM019`–`ELM024`)

Diagnostic IDs **`ELM019`** through **`ELM024`** belonged to experimental features that were retired during non-goal consolidation (`ADR-000`, `ADR-D01`–`ADR-D12`). In accordance with [ADR-013](../adr/adr-013-diagnostic-strategy.md), these IDs are **permanently reserved** and will never be reused by future versions.
