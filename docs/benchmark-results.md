# Benchmark Results & Performance Methodology

> **Canonical Equal-Work Benchmark Suite:** Measured with **BenchmarkDotNet v0.15.8** (`DefaultJob`) under strict equal-work equivalence across Manual hand-written C#, **EricksonLopez.Mapper**, **Riok.Mapperly 4.3.1** (`[UseDeepCloning = true]`), **Mapster** (`10.0.16` in `Directory.Packages.props`), and **AutoMapper** (`17.0.0` in `Directory.Packages.props`).
>
> All raw reports and baselines are committed under [`benchmarks/results/`](../benchmarks/results/baseline.json) (`.NET 10.0.14`, AMD Ryzen 7 9800X3D) and [`benchmarks/results/results/`](../benchmarks/results/results/Benchmarks.MappingBenchmarks-report-github.md) (`.NET 10.0.16`, AMD EPYC 9V45).

---

## 1. Environment & Methodology

```
BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.9974)
AMD Ryzen 7 9800X3D 4.70GHz, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.403
  [Host]     : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4
```

- **Equal-Work Equivalence**: Every mapper executes deep collection cloning (with `Mapperly` configured with `[UseDeepCloning = true]`), identical target allocations (`8,112 B` for `Collection`, `8,256 B` for `Complex`, `32 B` for `Poco`/`Record`, `56 B` for `ValueObjects`, `184 B` for `Polymorphic`, `0 B` for `EnumToString`), and pre-compiled adapters (`Mapster` `.Compile()`).

---

## 2. Core Mapping Benchmarks (`MappingBenchmarks`)

Source report: [`Benchmarks.MappingBenchmarks-report-github.md`](../benchmarks/results/Benchmarks.MappingBenchmarks-report-github.md)

| Method                | Categories | Mean         | Error      | StdDev     | Median       | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------------------- |----------- |-------------:|-----------:|-----------:|-------------:|------:|--------:|-------:|-------:|----------:|------------:|
| Manual_Collection     | Collection | 1,406.155 ns | 15.0575 ns | 13.3481 ns | 1,402.627 ns |  1.00 |    0.01 | 0.1602 | 0.0038 |    8112 B |        1.00 |
| Generator_Collection  | Collection | 1,352.675 ns | 25.7772 ns | 22.8508 ns | 1,353.821 ns |  0.96 |    0.02 | 0.1602 | 0.0038 |    8112 B |        1.00 |
| Mapperly_Collection   | Collection |   214.845 ns |  4.2479 ns |  9.2346 ns |   211.531 ns |  0.15 |    0.01 | 0.1616 |      - |    8112 B |        1.00 |
| Mapster_Collection    | Collection | 1,209.678 ns | 23.3284 ns | 21.8214 ns | 1,203.011 ns |  0.86 |    0.02 | 0.1602 |      - |    8112 B |        1.00 |
| AutoMapper_Collection | Collection | 3,332.843 ns | 37.9120 ns | 31.6583 ns | 3,330.806 ns |  2.37 |    0.03 | 0.3319 |      - |   16656 B |        2.05 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Complex        | Complex    | 1,368.163 ns | 13.8995 ns | 12.3215 ns | 1,364.825 ns |  1.00 |    0.01 | 0.1640 |      - |    8256 B |        1.00 |
| Generator_Complex     | Complex    | 1,260.856 ns | 17.7384 ns | 13.8490 ns | 1,264.289 ns |  0.92 |    0.01 | 0.1640 | 0.0038 |    8256 B |        1.00 |
| Mapperly_Complex      | Complex    |   237.349 ns |  4.7293 ns |  8.6477 ns |   234.871 ns |  0.17 |    0.01 | 0.1645 |      - |    8256 B |        1.00 |
| Mapster_Complex       | Complex    | 1,232.838 ns | 23.3901 ns | 21.8791 ns | 1,227.158 ns |  0.90 |    0.02 | 0.1640 |      - |    8256 B |        1.00 |
| AutoMapper_Complex    | Complex    | 3,216.516 ns | 44.9418 ns | 42.0386 ns | 3,212.715 ns |  2.35 |    0.04 | 0.3319 | 0.0076 |   16800 B |        2.03 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Poco           | Poco       |     2.670 ns |  0.0188 ns |  0.0167 ns |     2.669 ns |  1.00 |    0.01 | 0.0006 |      - |      32 B |        1.00 |
| Generator_Poco        | Poco       |     2.725 ns |  0.0348 ns |  0.0272 ns |     2.717 ns |  1.02 |    0.01 | 0.0006 |      - |      32 B |        1.00 |
| Mapperly_Poco         | Poco       |     2.701 ns |  0.0456 ns |  0.0404 ns |     2.687 ns |  1.01 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapster_Poco          | Poco       |     3.167 ns |  0.0923 ns |  0.0864 ns |     3.138 ns |  1.19 |    0.03 | 0.0006 |      - |      32 B |        1.00 |
| AutoMapper_Poco       | Poco       |    26.021 ns |  0.5405 ns |  0.7399 ns |    26.428 ns |  9.74 |    0.28 | 0.0006 |      - |      32 B |        1.00 |
|                       |            |              |            |            |              |       |         |        |        |           |             |
| Manual_Record         | Record     |     2.725 ns |  0.0423 ns |  0.0375 ns |     2.724 ns |  1.00 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Generator_Record      | Record     |     2.933 ns |  0.0385 ns |  0.0341 ns |     2.928 ns |  1.08 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapperly_Record       | Record     |     2.669 ns |  0.0352 ns |  0.0294 ns |     2.679 ns |  0.98 |    0.02 | 0.0006 |      - |      32 B |        1.00 |
| Mapster_Record        | Record     |     5.579 ns |  0.0385 ns |  0.0321 ns |     5.573 ns |  2.05 |    0.03 | 0.0006 |      - |      32 B |        1.00 |
| AutoMapper_Record     | Record     |    24.760 ns |  0.2038 ns |  0.1907 ns |    24.716 ns |  9.09 |    0.14 | 0.0006 |      - |      32 B |        1.00 |

---

## 3. Value Objects & Strongly Typed IDs (`ValueObjectBenchmarks`)

Source report: [`Benchmarks.ValueObjectBenchmarks-report-github.md`](../benchmarks/results/Benchmarks.ValueObjectBenchmarks-report-github.md)

| Method                  | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------ |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| Manual_ValueObjects     |  3.288 ns | 0.0561 ns | 0.0525 ns |  1.00 |    0.02 | 0.0011 |      56 B |        1.00 |
| Generator_ValueObjects  |  3.100 ns | 0.0775 ns | 0.0725 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapperly_ValueObjects   |  3.099 ns | 0.0794 ns | 0.0743 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapster_ValueObjects    |  3.450 ns | 0.1000 ns | 0.0835 ns |  1.05 |    0.03 | 0.0011 |      56 B |        1.00 |
| AutoMapper_ValueObjects | 25.788 ns | 0.3295 ns | 0.3082 ns |  7.85 |    0.15 | 0.0011 |      56 B |        1.00 |

---

## 4. Polymorphic Inheritance Hierarchy (`PolymorphicBenchmarks`)

Source report: [`Benchmarks.PolymorphicBenchmarks-report-github.md`](../benchmarks/results/Benchmarks.PolymorphicBenchmarks-report-github.md)

| Method                 | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| Manual_Polymorphic     |  23.75 ns | 0.201 ns | 0.179 ns |  1.00 |    0.01 | 0.0037 |     184 B |        1.00 |
| Generator_Polymorphic  |  22.42 ns | 0.197 ns | 0.165 ns |  0.94 |    0.01 | 0.0037 |     184 B |        1.00 |
| Mapperly_Polymorphic   |  26.09 ns | 0.380 ns | 0.337 ns |  1.10 |    0.02 | 0.0037 |     184 B |        1.00 |
| Mapster_Polymorphic    |  48.51 ns | 0.632 ns | 0.591 ns |  2.04 |    0.03 | 0.0036 |     184 B |        1.00 |
| AutoMapper_Polymorphic | 120.51 ns | 1.085 ns | 1.015 ns |  5.08 |    0.06 | 0.0036 |     184 B |        1.00 |

---

## 5. Zero-Allocation `Enum -> string` (`EnumToStringBenchmarks`)

Source report: [`Benchmarks.EnumToStringBenchmarks-report-github.md`](../benchmarks/results/Benchmarks.EnumToStringBenchmarks-report-github.md)

| Method                           | Mean      | Error     | StdDev    | Median    | Ratio | RatioSD | Allocated | Alloc Ratio |
|--------------------------------- |----------:|----------:|----------:|----------:|------:|--------:|----------:|------------:|
| Manual_ZeroAlloc_EnumToString    | 0.0038 ns | 0.0059 ns | 0.0055 ns | 0.0000 ns |     ? |       ? |         - |           ? |
| Generator_ZeroAlloc_EnumToString | 0.1965 ns | 0.0078 ns | 0.0073 ns | 0.1983 ns |     ? |       ? |         - |           ? |
| Mapperly_EnumToString            | 1.1903 ns | 0.0162 ns | 0.0152 ns | 1.1889 ns |     ? |       ? |         - |           ? |

---

## 6. How to Reproduce Benchmarks Locally

```powershell
# Full statistical BenchmarkDotNet run
dotnet run -c Release --project benchmarks/EricksonLopez.Mapper.Benchmarks -- --filter "*" --exporters json

# Verify against baseline with regression gate
pwsh -NoProfile -File ./scripts/verify-benchmark-gate.ps1 -FailOnMissingReports
```

Machine-readable JSON outputs are exported to `BenchmarkDotNet.Artifacts/` and tracked against `benchmarks/results/baseline.json` via `.github/workflows/benchmark-regression-gate.yml`.
