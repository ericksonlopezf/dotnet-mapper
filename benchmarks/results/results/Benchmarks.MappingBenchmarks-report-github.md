```

BenchmarkDotNet v0.15.8, Linux Ubuntu 26.04.1 LTS (Resolute Raccoon)
AMD EPYC 9V45 3.63GHz, 1 CPU, 4 logical and 2 physical cores
.NET SDK 10.0.405
  [Host]    : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4
  .NET 10.0 : .NET 10.0.16 (10.0.16, 10.0.1626.57010), X64 RyuJIT x86-64-v4

Job=.NET 10.0  Runtime=.NET 10.0  Toolchain=net10.0  

```
| Method                | Categories | Mean         | Error       | StdDev      | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|---------------------- |----------- |-------------:|------------:|------------:|------:|--------:|-------:|-------:|----------:|------------:|
| Manual_Collection     | Collection | 2,217.774 ns |  43.0740 ns |  42.3044 ns |  1.00 |    0.03 | 0.4845 | 0.0114 |    8112 B |        1.00 |
| Generator_Collection  | Collection | 2,087.864 ns |  47.5004 ns | 140.0560 ns |  0.94 |    0.07 | 0.4845 | 0.0134 |    8112 B |        1.00 |
| Mapperly_Collection   | Collection |   386.367 ns |   7.4948 ns |  11.4453 ns |  0.17 |    0.01 | 0.4845 |      - |    8112 B |        1.00 |
| Mapster_Collection    | Collection | 1,959.331 ns |  39.0373 ns |  65.2226 ns |  0.88 |    0.03 | 0.4845 |      - |    8112 B |        1.00 |
| AutoMapper_Collection | Collection | 5,346.133 ns | 106.2592 ns | 159.0437 ns |  2.41 |    0.08 | 0.9918 |      - |   16656 B |        2.05 |
|                       |            |              |             |             |       |         |        |        |           |             |
| Manual_Complex        | Complex    | 2,571.509 ns |  51.3992 ns |  73.7153 ns |  1.00 |    0.04 | 0.4921 |      - |    8256 B |        1.00 |
| Generator_Complex     | Complex    | 2,306.803 ns |  45.4195 ns |  87.5080 ns |  0.90 |    0.04 | 0.4921 | 0.0114 |    8256 B |        1.00 |
| Mapperly_Complex      | Complex    |   540.313 ns |  10.5429 ns |  17.9026 ns |  0.21 |    0.01 | 0.4930 |      - |    8256 B |        1.00 |
| Mapster_Complex       | Complex    | 2,378.672 ns |  46.3010 ns |  76.0738 ns |  0.93 |    0.04 | 0.4921 |      - |    8256 B |        1.00 |
| AutoMapper_Complex    | Complex    | 5,479.264 ns | 105.1541 ns |  98.3612 ns |  2.13 |    0.07 | 0.9995 | 0.0305 |   16800 B |        2.03 |
|                       |            |              |             |             |       |         |        |        |           |             |
| Manual_Poco           | Poco       |     6.113 ns |   0.1689 ns |   0.2075 ns |  1.00 |    0.05 | 0.0019 |      - |      32 B |        1.00 |
| Generator_Poco        | Poco       |     6.206 ns |   0.1618 ns |   0.1514 ns |  1.02 |    0.04 | 0.0019 |      - |      32 B |        1.00 |
| Mapperly_Poco         | Poco       |     6.269 ns |   0.1341 ns |   0.1254 ns |  1.03 |    0.04 | 0.0019 |      - |      32 B |        1.00 |
| Mapster_Poco          | Poco       |     6.900 ns |   0.1540 ns |   0.1440 ns |  1.13 |    0.04 | 0.0019 |      - |      32 B |        1.00 |
| AutoMapper_Poco       | Poco       |    39.630 ns |   0.1453 ns |   0.1134 ns |  6.49 |    0.21 | 0.0019 |      - |      32 B |        1.00 |
|                       |            |              |             |             |       |         |        |        |           |             |
| Manual_Record         | Record     |     6.216 ns |   0.1334 ns |   0.1248 ns |  1.00 |    0.03 | 0.0019 |      - |      32 B |        1.00 |
| Generator_Record      | Record     |     6.684 ns |   0.1784 ns |   0.1909 ns |  1.08 |    0.04 | 0.0019 |      - |      32 B |        1.00 |
| Mapperly_Record       | Record     |     6.074 ns |   0.1356 ns |   0.1268 ns |  0.98 |    0.03 | 0.0019 |      - |      32 B |        1.00 |
| Mapster_Record        | Record     |    10.465 ns |   0.2090 ns |   0.1955 ns |  1.68 |    0.04 | 0.0019 |      - |      32 B |        1.00 |
| AutoMapper_Record     | Record     |    37.445 ns |   0.2792 ns |   0.2475 ns |  6.03 |    0.12 | 0.0019 |      - |      32 B |        1.00 |
