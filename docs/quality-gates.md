# Quality Gates & Code Analysis Methodology

`EricksonLopez.Mapper` enforces automated quality gates across mutation testing, Roslyn compilation diagnostics, Native AOT / IL trimming verification, and repository governance.

---

## 1. Mutation Testing (`Stryker.NET` 6-Profile Matrix)

Per [ADR-008](adr/adr-008-testing-metrics-and-mutation-exclusions.md), mutation testing executes across **6 canonical profiles** matching the 6 code-bearing `src/` projects (excluding the build-output-free umbrella metapackage `EricksonLopez.Mapper`):

| Target Package | Test Project | Config File (Repo Root) | High | Low | Break |
|---|---|---|---:|---:|---:|
| `EricksonLopez.Mapper.Abstractions` | `EricksonLopez.Mapper.Abstractions.Tests` | `stryker-abstractions-config.json` | `100%` | `98%` | `95%` |
| `EricksonLopez.Mapper.DomainPrimitives` | `EricksonLopez.Mapper.DomainPrimitives.Tests` | `stryker-domainprimitives-config.json` | `100%` | `98%` | `95%` |
| `EricksonLopez.Mapper.Mapster` | `EricksonLopez.Mapper.Mapster.Tests` | `stryker-mapster-config.json` | `100%` | `98%` | `95%` |
| `EricksonLopez.Mapper.Result` | `EricksonLopez.Mapper.Result.Tests` | `stryker-result-config.json` | `100%` | `98%` | `95%` |
| `EricksonLopez.Mapper.Analyzers` | `EricksonLopez.Mapper.Analyzers.Tests` | `stryker-analyzers-config.json` | `100%` | `98%` | `95%` |
| `EricksonLopez.Mapper.Generator` | `EricksonLopez.Mapper.Generator.Tests` | `stryker-generator-config.json` | `100%` | `98%` | `95%` |

### Anti-Gaming Rules
- `concurrency: 2` across all 6 profiles, using `coverage-analysis: off` on `Abstractions`, `Analyzers`, `DomainPrimitives`, `Mapster`, and `Result`, and `coverage-analysis: perTest` on `Generator`.
- No `!Models.cs` exclusions and no `ThrowIf`/`Exception`/`Guard` exclusions in `ignore-methods`.
- `scripts/verify-mutation-gate.js` fails if any report is missing or falls below its tier break threshold (zero synthetic score fallbacks).

---

## 2. Roslyn Diagnostics & CodeFix Gate

Diagnostics span `ELM001`–`ELM030` (with `ELM019`–`ELM024` retired/reserved); see [Diagnostic Rules Reference](rules/index.md).
- Generator tests compile emitted code via `CSharpCompilation.Emit` under `NullableContextOptions.Enable` and `ReportDiagnostic.Error`.
- Documentation snippets are verified in CI by `DocumentationSnippetTests`.

---

## 3. Native AOT & IL Trimming Hard Gate

Enforced by `.github/workflows/aot-smoke-test.yml` on `.NET 10.0 LTS` (`net10.0`):

```bash
dotnet publish tests/EricksonLopez.Mapper.AotSmokeTest/EricksonLopez.Mapper.AotSmokeTest.csproj \
  -c Release -f net10.0 -r linux-x64 -p:PublishAot=true
```

Zero `IL2xxx`/`IL3xxx` warnings are permitted on core packages, and the linked native executable must return `ExitCode = 0` after asserting mapped runtime values.

---

## 4. Supply Chain & Repository Compliance Gate

- **`NuGetAudit`**: `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=low` with zero `NU1901`–`NU1904` suppressions.
- **`PublicApiAnalyzers`**: Enforced across all 6 code-bearing packages (`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`).
- **`scripts/verify-compliance.ps1`**: Enforces kebab-case docs, MIT headers, one-type-per-file, `NoWarn` governance, 6-profile Stryker parity, README package parity, and zero broken relative Markdown links.
- See [CI/CD Pipelines & Workflows](cicd.md) for the complete 10-workflow catalog, triggers, secrets, and supply chain security controls.
