```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 3.63GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.405
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=net10.0  

```
| Method                  | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------ |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| Manual_ValueObjects     |  6.418 ns | 0.1802 ns | 0.2406 ns |  1.00 |    0.05 | 0.0033 |      56 B |        1.00 |
| Generator_ValueObjects  |  6.290 ns | 0.1629 ns | 0.1524 ns |  0.98 |    0.04 | 0.0033 |      56 B |        1.00 |
| Mapperly_ValueObjects   |  6.310 ns | 0.1761 ns | 0.1648 ns |  0.98 |    0.04 | 0.0033 |      56 B |        1.00 |
| Mapster_ValueObjects    |  7.043 ns | 0.1130 ns | 0.1057 ns |  1.10 |    0.04 | 0.0033 |      56 B |        1.00 |
| AutoMapper_ValueObjects | 43.950 ns | 0.2136 ns | 0.1893 ns |  6.86 |    0.25 | 0.0033 |      56 B |        1.00 |
