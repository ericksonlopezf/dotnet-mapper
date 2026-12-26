```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.9974)
AMD Ryzen 7 9800X3D 4.70GHz, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.403
  [Host]     : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4


```
| Method                           | Mean      | Error     | StdDev    | Median    | Ratio | RatioSD | Allocated | Alloc Ratio |
|--------------------------------- |----------:|----------:|----------:|----------:|------:|--------:|----------:|------------:|
| Manual_ZeroAlloc_EnumToString    | 0.0038 ns | 0.0059 ns | 0.0055 ns | 0.0000 ns |     ? |       ? |         - |           ? |
| Generator_ZeroAlloc_EnumToString | 0.1965 ns | 0.0078 ns | 0.0073 ns | 0.1983 ns |     ? |       ? |         - |           ? |
| Mapperly_EnumToString            | 1.1903 ns | 0.0162 ns | 0.0152 ns | 1.1889 ns |     ? |       ? |         - |           ? |
