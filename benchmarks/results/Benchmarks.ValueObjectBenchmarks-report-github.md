```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.9974)
AMD Ryzen 7 9800X3D 4.70GHz, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.403
  [Host]     : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 10.0.14 (10.0.14, 10.0.1426.52326), X64 RyuJIT x86-64-v4


```
| Method                  | Mean      | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|------------------------ |----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| Manual_ValueObjects     |  3.288 ns | 0.0561 ns | 0.0525 ns |  1.00 |    0.02 | 0.0011 |      56 B |        1.00 |
| Generator_ValueObjects  |  3.100 ns | 0.0775 ns | 0.0725 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapperly_ValueObjects   |  3.099 ns | 0.0794 ns | 0.0743 ns |  0.94 |    0.03 | 0.0011 |      56 B |        1.00 |
| Mapster_ValueObjects    |  3.450 ns | 0.1000 ns | 0.0835 ns |  1.05 |    0.03 | 0.0011 |      56 B |        1.00 |
| AutoMapper_ValueObjects | 25.788 ns | 0.3295 ns | 0.3082 ns |  7.85 |    0.15 | 0.0011 |      56 B |        1.00 |
