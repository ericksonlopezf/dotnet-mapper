# CI/CD Pipelines & Workflows — `EricksonLopez.Mapper`

This document specifies the automated GitHub Actions workflows, deterministic build governance, quality gates, and supply chain controls verified in `.github/workflows/*.yml`, `Directory.Build.props`, `global.json`, `.github/dependabot.yml`, and `stryker-*-config.json`.

---

## 1. GitHub Actions Workflow Catalog

All third-party actions are pinned to 40-character commit SHAs with explicit least-privilege `permissions`.

| Workflow | File | Real Triggers | Secrets Referenced | Purpose |
|---|---|---|---|---|
| **CI** | `.github/workflows/ci.yml` | `push` / `pull_request` (`main`, `develop`) | `CODECOV_TOKEN`, `SONAR_TOKEN` | Orchestrates reusable build/test (`dotnet-build-test.yml`) and Native AOT smoke validation (`aot-smoke-test.yml`) |
| **Reusable — .NET Build & Test** | `.github/workflows/dotnet-build-test.yml` | `workflow_call` | `CODECOV_TOKEN`, `SONAR_TOKEN`, `GITHUB_TOKEN` | Signs with committed `EricksonLopez.snk`, runs SonarCloud scanner, builds Release, runs tests with Coverlet (`coverlet.runsettings`), and uploads artifacts to Codecov |
| **NativeAOT Smoke Test** | `.github/workflows/aot-smoke-test.yml` | `workflow_call`, `workflow_dispatch` | None | Installs `clang`/`lld`/`zlib1g-dev`, publishes `tests/EricksonLopez.Mapper.AotSmokeTest` for `net10.0` `linux-x64` (`TreatWarningsAsErrors=true`, `TrimmerSingleWarn=false`, `DOTNET_EnableAotCompilationWarningsAsErrors=true`), and runs the native binary |
| **Repository Compliance & Quality Gate** | `.github/workflows/repo-compliance.yml` | `push` (`main`), `pull_request` (`main`), `workflow_dispatch` | None | Runs `./scripts/verify-compliance.ps1 -RootDirectory .`, Release build, unit tests, and `dotnet pack` validation |
| **Benchmark Regression Gate** | `.github/workflows/benchmark-regression-gate.yml` | `pull_request` (`main`, `develop` on `src/**`, `benchmarks/**`), `workflow_dispatch` | None | Runs BenchmarkDotNet `--job short --memory` and enforces `scripts/verify-benchmark-gate.ps1` against `benchmarks/results/baseline.json` (default 5% regression threshold) |
| **Benchmarks** | `.github/workflows/benchmarks.yml` | `workflow_dispatch` | None | Runs BenchmarkDotNet on demand and optionally commits updated reports |
| **Weekly Benchmarks** | `.github/workflows/weekly-benchmarks.yml` | `schedule` (`0 2 * * 0`), `workflow_dispatch` | None | Weekly Sunday `02:00 UTC` BenchmarkDotNet review |
| **Mutation Testing (Stryker)** | `.github/workflows/mutation-testing.yml` | `schedule` (`0 4 * * 1`), `workflow_dispatch`, `workflow_call` | `GITHUB_TOKEN` | Runs Stryker.NET across all 6 `stryker-*-config.json` profiles (`concurrency: 2`, `break: 95%`), reports summaries, and posts `mutation-testing/stryker` commit status |
| **Release Please** | `.github/workflows/release-please.yml` | `push` (`main`) | `RELEASE_PLEASE_TOKEN`, `GITHUB_TOKEN` | Analyzes Conventional Commits via `.release-please-config.json` & `.release-please-manifest.json`, creates Release PRs/tags, and dispatches `publish.yml` |
| **Publish NuGet** | `.github/workflows/publish.yml` | `push` tags (`v*.*.*`), `workflow_dispatch` | `CODECOV_TOKEN` | Evaluates Stryker gate (`scripts/verify-mutation-gate.js`), runs `verify-compliance.ps1`, verifies committed `EricksonLopez.snk` bytes, builds/tests/packs all 7 `.csproj` packages, attests provenance via Sigstore, publishes via NuGet OIDC, and creates GitHub Releases |

---

## 2. Compiler Governance & Supply Chain Controls

- **SDK & Compiler Pinning**: `global.json` pins `10.0.100` (`rollForward: latestFeature`); `Directory.Build.props` enforces `LangVersion=14.0`, `Nullable=enable`, `ImplicitUsings=disable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=10.0-recommended`, `Deterministic=true`, `GenerateDocumentationFile=true` (`CS1591 = 0`), `EnablePackageValidation=true`, and `NuGetAudit=true` (`NuGetAuditMode=all`, `NuGetAuditLevel=low`).
- **Standard 2A Strong-Name Signing**: Repository root commits the full keypair `EricksonLopez.snk` (`596` bytes, `PublicKeyToken=f3a287785b2818a1`) with `<PublicSign>false</PublicSign>` (disabled only under `STRYKER_MUTATION_RUN == 'true'`). Zero `SNK_KEY` secret or `EricksonLopez.pub.snk` file exists; `publish.yml` verifies the committed key bytes (`0x07, 0x02`) prior to packing.
- **NuGet OIDC & Sigstore Attestation**: `publish.yml` authenticates via `NuGet/login@8d196754b4036150537f80ac539e15c2f1028841` (`v1.2.0`, `id-token: write`, `user: ericksonlopezf`) and generates Sigstore provenance via `actions/attest-build-provenance@4d101475d8b20a2381f78447822ac1eab6504dd8` (`v4.2.2`). Verify with `gh attestation verify <package.nupkg> --repo ericksonlopezf/dotnet-mapper`.
- **Dependabot (`.github/dependabot.yml`)**: Weekly Mondays (`09:00 America/New_York`) for `nuget` targeting `main` (grouped `Microsoft.Extensions.*`, `System.*`, `xunit*`, `BenchmarkDotNet*`, `dotnet-stryker*`, `Microsoft.CodeAnalysis*`), and monthly Mondays for `github-actions`.

---

## 3. Pipeline Flow

```mermaid
flowchart LR
    Commit["Commit / PR (main / develop)"] --> CI["ci.yml & repo-compliance.yml"]
    CI --> BuildTest["dotnet-build-test.yml (SonarCloud, Coverlet, Codecov)"]
    CI --> AotSmoke["aot-smoke-test.yml (PublishAot=true, linux-x64)"]
    Commit --> BenchGate["benchmark-regression-gate.yml (PRs touching src/ or benchmarks/)"]
    Commit --> WeeklyStryker["mutation-testing.yml (Mon 04:00 UTC / workflow_call)"]
    Commit --> ReleasePlease["release-please.yml (main push)"]
    ReleasePlease -->|"Merge Release PR / v*.*.* tag"| Publish["publish.yml"]
    Publish --> MutGate["verify-mutation-gate.js (6 profiles >=95% break)"]
    MutGate --> PackSign["SNK Full-Sign Pack (7 Packages)"]
    PackSign --> Sigstore["Sigstore Attestation & NuGet OIDC Push"]
```
