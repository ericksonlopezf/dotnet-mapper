# Contributing to EricksonLopez.Mapper

Thank you for contributing to `EricksonLopez.Mapper`! This guide provides all necessary instructions for setting up your local environment, building the solution, running tests, executing quality gates, and submitting pull requests.

---

## Code of Conduct

All contributors and maintainers are expected to abide by our [Code of Conduct](CODE_OF_CONDUCT.md) (Contributor Covenant v2.1).

---

## Local Development Setup

### Prerequisites

- [**.NET 10.0 SDK**](https://dotnet.microsoft.com/download/dotnet/10.0) (`10.0.x` or later — CI workflows pin to `10.0.x`)

  > **Note:** `global.json` pins the `.NET 10.0` SDK (`10.0.100` with `rollForward: latestFeature`, `allowPrerelease: false`). All runtime libraries, tests, samples, benchmarks, and the `aot-smoke-test.yml` Native AOT CI gate target pure `net10.0` (`netstandard2.0` is used exclusively by `EricksonLopez.Mapper.Analyzers` and `EricksonLopez.Mapper.Generator` for Roslyn host compatibility).

- An IDE with Roslyn support: [Visual Studio 2022](https://visualstudio.microsoft.com/) (v17.10+), [JetBrains Rider](https://www.jetbrains.com/rider/), or [VS Code](https://code.visualstudio.com/) with C# Dev Kit
- For NativeAOT local validation (Linux/macOS or WSL2): `clang`, `lld`, `zlib1g-dev`

> **Note:** No Docker, databases, or external infrastructure services are required. The entire ecosystem is build-time only.

### Building the Solution

Build the complete solution using `Release` configuration:

```bash
dotnet build EricksonLopez.Mapper.slnx -c Release
```

> **Global Compiler Settings:** `Directory.Build.props` centrally enforces `<ImplicitUsings>disable</ImplicitUsings>`, `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` (`CS1591 = 0`), `<LangVersion>14.0</LangVersion>`, `<IsAotCompatible>true</IsAotCompatible>`, and `<IsTrimmable>true</IsTrimmable>` across runtime libraries (`EricksonLopez.Mapper.Mapster` opts out via `IsAotCompatible=false` / `EX-AOT-PARTIAL`; `Generator` and `Analyzers` target `netstandard2.0`). All `src/` files enforce `Count == 1` top-level type per file, MIT headers (`Erickson Lopez` ASCII), Roy Osherove test naming (`Method_Scenario_Result`), and 100% English technical prose.

---

## Running Tests

### Complete Test Suite

Run all test projects across all target frameworks:

```bash
dotnet test EricksonLopez.Mapper.slnx -c Release
```

The solution includes 8 test projects:

| Project | Test Scope | Target Framework(s) |
|---|---|---|
| `EricksonLopez.Mapper.Abstractions.Tests` | Core attribute semantics & converter contracts | `net10.0` |
| `EricksonLopez.Mapper.Generator.Tests` | Roslyn incremental generator snapshot verification | `net10.0` |
| `EricksonLopez.Mapper.Analyzers.Tests` | DiagnosticAnalyzers (`ELM008`, `ELM009`, `ELM012`) & CodeFixes | `net10.0` |
| `EricksonLopez.Mapper.IntegrationTests` | End-to-end mapping integration scenarios | `net10.0` |
| `EricksonLopez.Mapper.DomainPrimitives.Tests` | Value Object & Strong ID converter integration | `net10.0` |
| `EricksonLopez.Mapper.Mapster.Tests` | Mapster adapter bridge verification | `net10.0` |
| `EricksonLopez.Mapper.Result.Tests` | Result monad mapping extensions | `net10.0` |
| `EricksonLopez.Mapper.AotSmokeTest` | NativeAOT compilation and execution smoke test | `net10.0` |

---

## Quality Gates

### 1. NativeAOT Smoke Test

Validate that changes do not introduce reflection or trim warnings under NativeAOT compilation:

```bash
dotnet publish tests/EricksonLopez.Mapper.AotSmokeTest/EricksonLopez.Mapper.AotSmokeTest.csproj \
  --configuration Release \
  --runtime linux-x64 \
  --self-contained \
  -p:PublishAot=true \
  -p:TreatWarningsAsErrors=true
```

### 2. Mutation Testing (Stryker.NET)

Stryker measures test effectiveness across the ecosystem. Local tools are managed via `dotnet-tools.json`:

```bash
# Restore local dotnet tools
dotnet tool restore

# Run Stryker for a specific package (config files are at repository root)
dotnet stryker --config-file stryker-generator-config.json   # Generator
dotnet stryker --config-file stryker-config.json              # Core
dotnet stryker --config-file stryker-abstractions-config.json # Abstractions

# Or execute the complete multi-project mutation test suite via PowerShell
pwsh ./scripts/run-stryker.ps1
```

**Mutation Thresholds** (configured in each `stryker-*.json` at repository root):
- **High (Target):** >=98%
- **Low (Warning):** >=95%
- **Break (CI Gate):** <95% (fails publish pipeline)

### 3. Benchmarks & Performance Verification

If modifying the generator or hot paths, run the benchmark suite to verify zero-overhead performance:

```bash
dotnet run --project benchmarks/EricksonLopez.Mapper.Benchmarks -c Release -- --filter "*" --job short
```

---

## Pull Request Guidelines

1. **Issue First**: Open an issue or discussion to align on intent before submitting large changes.
2. **Branching**: Branch off `develop` (or `main`) using descriptive branch names: `feature/name`, `fix/name`, or `docs/name`.
3. **Conventional Commits**: All commit messages must follow the [Conventional Commits](https://www.conventionalcommits.org/) standard (`feat:`, `fix:`, `docs:`, `perf:`, `refactor:`, `test:`, `chore:`). Breaking changes must use `feat!:` or include a `BREAKING CHANGE:` footer.
4. **Public API Tracking & Compliance**: If modifying public APIs in code-bearing packages, update `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`, run `./scripts/verify-compliance.ps1 -RepoPath .`, and verify `dotnet run --project samples/EricksonLopez.Mapper.Samples/EricksonLopez.Mapper.Samples.csproj -c Release -- --all`.
5. **Architectural Decisions**: If proposing structural changes, submit an Architecture Decision Record in `docs/adr/`.
6. **PR Checklist**: Review and complete all checkboxes in the [Pull Request Template](.github/PULL_REQUEST_TEMPLATE.md).
