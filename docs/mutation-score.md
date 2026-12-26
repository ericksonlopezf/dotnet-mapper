# Mutation Testing Score & Governance (`Stryker.NET`)

> **Governance Contract ([ADR-008](adr/adr-008-testing-metrics-and-mutation-exclusions.md)):**
> All release gate checks in [`scripts/verify-mutation-gate.js`](../scripts/verify-mutation-gate.js) evaluate **real** Stryker JSON reports against the 6 canonical root profiles with **zero** synthetic `100.0` fallbacks and a **universal `>= 95.00%` break threshold** across all 6 profiles (`0` tier exceptions).

---

## 1. Canonical 6-Profile Stryker Matrix & Measured Scores

| Package | Tier | Config File | Test Project | High / Low / Break | Measured Score (Killed / Total) | Gate Status |
|---|---:|---|---|---:|---:|---|
| `EricksonLopez.Mapper.Abstractions` | Tier 2 | `stryker-abstractions-config.json` | `EricksonLopez.Mapper.Abstractions.Tests` | `100 / 98 / 95%` | **`100.00%`** (`79 / 79`) | `PASS (>= 95.00%)` |
| `EricksonLopez.Mapper.DomainPrimitives` | Tier 2 | `stryker-domainprimitives-config.json` | `EricksonLopez.Mapper.DomainPrimitives.Tests` | `100 / 98 / 95%` | **`100.00%`** (`10 / 10`) | `PASS (>= 95.00%)` |
| `EricksonLopez.Mapper.Result` | Tier 2 | `stryker-result-config.json` | `EricksonLopez.Mapper.Result.Tests` | `100 / 98 / 95%` | **`100.00%`** (`68 / 68`) | `PASS (>= 95.00%)` |
| `EricksonLopez.Mapper.Mapster` | Tier 2 | `stryker-mapster-config.json` | `EricksonLopez.Mapper.Mapster.Tests` | `100 / 98 / 95%` | **`100.00%`** (`11 / 11`) | `PASS (>= 95.00%)` |
| `EricksonLopez.Mapper.Analyzers` | Tier 3 | `stryker-analyzers-config.json` | `EricksonLopez.Mapper.Analyzers.Tests` | `100 / 98 / 95%` | **`95.61%`** (`806 / 843`) | `PASS (>= 95.00%)` |
| `EricksonLopez.Mapper.Generator` | Tier 4 | `stryker-generator-config.json` | `EricksonLopez.Mapper.Generator.Tests` | `100 / 98 / 95%` | **`96.80%`** (`2,903 / 2,999`) | `PASS (>= 95.00%)` |

> **Umbrella Package Exclusion:** `EricksonLopez.Mapper.csproj` (`<IncludeBuildOutput>false</IncludeBuildOutput>`, 0 `.cs` source files) sets `<ExcludeFromStryker>true</ExcludeFromStryker>` per [ADR-008](adr/adr-008-testing-metrics-and-mutation-exclusions.md).

---

## 2. Running Mutation Tests Locally

```powershell
# Run Stryker for a specific profile
dotnet stryker --config-file stryker-abstractions-config.json

# Validate generated reports against ADR-008 thresholds
node scripts/verify-mutation-gate.js
```

See [Quality Gates](quality-gates.md) for the complete verification workflow.
