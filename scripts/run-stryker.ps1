# Copyright (c) Erickson Lopez. MIT License.
param(
    [ValidateSet("All", "Abstractions", "Analyzers", "DomainPrimitives", "Generator", "Mapster", "Result")]
    [string]$Package = "All",
    [string]$MutationLevel = "Standard",
    [string]$OutputRoot = "StrykerOutput/local"
)

$ErrorActionPreference = "Stop"

$profiles = @(
    @{ Name = "Abstractions"; Config = "stryker-abstractions-config.json"; TestDir = "tests/EricksonLopez.Mapper.Abstractions.Tests" },
    @{ Name = "DomainPrimitives"; Config = "stryker-domainprimitives-config.json"; TestDir = "tests/EricksonLopez.Mapper.DomainPrimitives.Tests" },
    @{ Name = "Result"; Config = "stryker-result-config.json"; TestDir = "tests/EricksonLopez.Mapper.Result.Tests" },
    @{ Name = "Mapster"; Config = "stryker-mapster-config.json"; TestDir = "tests/EricksonLopez.Mapper.Mapster.Tests" },
    @{ Name = "Analyzers"; Config = "stryker-analyzers-config.json"; TestDir = "tests/EricksonLopez.Mapper.Analyzers.Tests" },
    @{ Name = "Generator"; Config = "stryker-generator-config.json"; TestDir = "tests/EricksonLopez.Mapper.Generator.Tests" }
)

if ($Package -ne "All") {
    $profiles = $profiles | Where-Object { $_.Name -eq $Package }
}

dotnet tool restore | Out-Null

$repoRoot = (Resolve-Path ".").Path
$absOutputRoot = [System.IO.Path]::GetFullPath((Join-Path $repoRoot $OutputRoot))

foreach ($p in $profiles) {
    $pkgOut = Join-Path $absOutputRoot $p.Name.ToLowerInvariant()
    $cfgPath = Join-Path $repoRoot $p.Config
    $testDir = Join-Path $repoRoot $p.TestDir
    Write-Host "`nRunning Stryker.NET for $($p.Name) using $($p.Config)..." -ForegroundColor Cyan

    $strykerExit = 0
    $prevStrykerRun = $env:STRYKER_MUTATION_RUN
    Push-Location $testDir
    try {
        $env:STRYKER_MUTATION_RUN = "true"

        dotnet tool run dotnet-stryker `
            --config-file $cfgPath `
            --mutation-level $MutationLevel `
            --output $pkgOut
        $strykerExit = $LASTEXITCODE
    } finally {
        if ($null -eq $prevStrykerRun) {
            Remove-Item Env:STRYKER_MUTATION_RUN -ErrorAction SilentlyContinue
        } else {
            $env:STRYKER_MUTATION_RUN = $prevStrykerRun
        }
        Pop-Location
    }

    node scripts/record-stryker-result.js $pkgOut $p.Name $cfgPath
    $recordExit = $LASTEXITCODE
    if ($strykerExit -ne 0 -or $recordExit -ne 0) {
        throw "Stryker failed for $($p.Name) (strykerExit=$strykerExit, recordExit=$recordExit)"
    }
}