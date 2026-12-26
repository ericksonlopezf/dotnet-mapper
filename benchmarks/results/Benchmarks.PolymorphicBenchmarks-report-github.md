```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.9974)
AMD Ryzen 7 9800X3D 4.70GHz, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.403
  [Host]     : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4


```
| Method                 | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| Manual_Polymorphic     |  23.75 ns | 0.201 ns | 0.179 ns |  1.00 |    0.01 | 0.0037 |     184 B |        1.00 |
| Generator_Polymorphic  |  22.42 ns | 0.197 ns | 0.165 ns |  0.94 |    0.01 | 0.0037 |     184 B |        1.00 |
| Mapperly_Polymorphic   |  26.09 ns | 0.380 ns | 0.337 ns |  1.10 |    0.02 | 0.0037 |     184 B |        1.00 |
| Mapster_Polymorphic    |  48.51 ns | 0.632 ns | 0.591 ns |  2.04 |    0.03 | 0.0036 |     184 B |        1.00 |
| AutoMapper_Polymorphic | 120.51 ns | 1.085 ns | 1.015 ns |  5.08 |    0.06 | 0.0036 |     184 B |        1.00 |
