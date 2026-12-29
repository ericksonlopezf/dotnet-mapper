# ADR-008: Testing Metrics, 6-Profile Stryker Governance, and Honest Thresholds

## Status
Accepted (Updated for v3.0.0)

## Date
2026-09-04 (Updated: 2026-12-20)

## Context

Prior versions suffered from inconsistent mutation testing configurations and relaxed `88% / 80%` tier exceptions across Roslyn analyzer and source generator packages. In alignment with ecosystem-wide `ADR-064`, a universal, zero-exception `>= 95%` mutation testing contract is required across all code-bearing `src/` packages.

## Decision

### 1. Strict 1:1 6-Profile Stryker Matrix (`>= 95%` Universal Break Gate)
Exactly **6** canonical Stryker configurations exist at the repository root, corresponding 1:1 with the 6 code-bearing `src/` projects, uniformly enforcing `high: 100`, `low: 98`, and `break: 95` (`break >= 95`). The build-output-free umbrella metapackage `EricksonLopez.Mapper.csproj` (`<IncludeBuildOutput>false</IncludeBuildOutput>`, 0 `.cs` source files) declares `<ExcludeFromStryker>true</ExcludeFromStryker>` explicitly in MSBuild and is therefore intentionally exempt from a redundant empty Stryker profile:

| Profile | Target Project | Tier | High | Low | Break |
|---|---|---|---:|---:|---:|
| `stryker-abstractions-config.json` | `EricksonLopez.Mapper.Abstractions.csproj` | Tier 2 (Abstractions) | `100` | `98` | `95` |
| `stryker-domainprimitives-config.json` | `EricksonLopez.Mapper.DomainPrimitives.csproj` | Tier 2 (Extension) | `100` | `98` | `95` |
| `stryker-mapster-config.json` | `EricksonLopez.Mapper.Mapster.csproj` | Tier 2 (Adapter) | `100` | `98` | `95` |
| `stryker-result-config.json` | `EricksonLopez.Mapper.Result.csproj` | Tier 2 (Extension) | `100` | `98` | `95` |
| `stryker-analyzers-config.json` | `EricksonLopez.Mapper.Analyzers.csproj` | Tier 3 (Analyzers) | `100` | `98` | `95` |
| `stryker-generator-config.json` | `EricksonLopez.Mapper.Generator.csproj` | Tier 4 (Generator) | `100` | `98` | `95` |

### 2. Anti-Gaming & Honesty Invariants
- **Concurrency & Coverage Analysis**: All 6 profiles enforce `"concurrency": 2`, using `"coverage-analysis": "off"` on `Abstractions`, `Analyzers`, `DomainPrimitives`, `Mapster`, and `Result`, and `"coverage-analysis": "perTest"` on `Generator`.
- **Prohibited Exclusions**: Excluding `!Models.cs` or defensive validation methods (`ThrowIf*`, `*Exception*`, `*Guard*`) is strictly forbidden and audited by `scripts/verify-compliance.ps1`.
- **No Synthetic Fallbacks**: `scripts/verify-mutation-gate.js` MUST parse real Stryker JSON reports and evaluate each package against its tier break threshold; missing reports or synthetic `100.0` score fallbacks fail the release gate.
- **Real Compilation in Generator Tests**: All generator tests compile emitted C# via `CSharpCompilation.Emit` with `NullableContextOptions.Enable` and `ReportDiagnostic.Error`.

## Consequences

### Positive
- Honest, reproducible mutation scores per package with zero inflated/fabricated metrics.
- Enforced 1:1 parity across `stryker-*-config.json`, `.github/workflows/mutation-testing.yml`, and `scripts/verify-compliance.ps1`.
