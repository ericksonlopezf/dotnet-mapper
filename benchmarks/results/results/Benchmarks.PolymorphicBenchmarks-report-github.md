```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 3.63GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.405
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=net10.0  

```
| Method                 | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|----------------------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| Manual_Polymorphic     |  45.35 ns | 0.553 ns | 0.517 ns |  1.00 |    0.02 | 0.0110 |     184 B |        1.00 |
| Generator_Polymorphic  |  45.61 ns | 0.415 ns | 0.389 ns |  1.01 |    0.01 | 0.0110 |     184 B |        1.00 |
| Mapperly_Polymorphic   |  51.75 ns | 0.933 ns | 0.872 ns |  1.14 |    0.02 | 0.0110 |     184 B |        1.00 |
| Mapster_Polymorphic    |  86.79 ns | 1.663 ns | 1.555 ns |  1.91 |    0.04 | 0.0110 |     184 B |        1.00 |
| AutoMapper_Polymorphic | 183.36 ns | 2.068 ns | 1.833 ns |  4.04 |    0.06 | 0.0110 |     184 B |        1.00 |
