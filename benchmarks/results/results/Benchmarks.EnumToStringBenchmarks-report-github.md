```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 3.63GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.405
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=net10.0  

```
| Method                           | Mean      | Error     | StdDev    | Median    | Ratio | RatioSD | Allocated | Alloc Ratio |
|--------------------------------- |----------:|----------:|----------:|----------:|------:|--------:|----------:|------------:|
| Manual_ZeroAlloc_EnumToString    | 0.0096 ns | 0.0124 ns | 0.0116 ns | 0.0048 ns |     ? |       ? |         - |           ? |
| Generator_ZeroAlloc_EnumToString | 0.3073 ns | 0.0174 ns | 0.0163 ns | 0.3061 ns |     ? |       ? |         - |           ? |
| Mapperly_EnumToString            | 1.2170 ns | 0.0516 ns | 0.0483 ns | 1.2105 ns |     ? |       ? |         - |           ? |
