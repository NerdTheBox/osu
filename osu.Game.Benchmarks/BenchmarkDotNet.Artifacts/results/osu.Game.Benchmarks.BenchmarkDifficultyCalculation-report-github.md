```

BenchmarkDotNet v0.15.8, macOS Monterey 12.7.6 (21H1320) [Darwin 21.6.0]
Apple M1, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.201
  [Host]     : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a


```
| Method                             | Mean        | Error     | StdDev     | Median       | Gen0       | Gen1       | Gen2       | Allocated |
|----------------------------------- |------------:|----------:|-----------:|-------------:|-----------:|-----------:|-----------:|----------:|
| CalculateDifficultyOsu             |    15.16 ms |  0.776 ms |   2.226 ms |    14.817 ms |   953.1250 |   437.5000 |   125.0000 |   5.08 MB |
| CalculateDifficultyTaiko           |    10.96 ms |  0.945 ms |   2.787 ms |     9.983 ms |   937.5000 |   375.0000 |    93.7500 |   5.12 MB |
| CalculateDifficultyCatch           |    13.67 ms |  0.693 ms |   1.886 ms |    13.919 ms |  1000.0000 |   406.2500 |    93.7500 |   5.66 MB |
| CalculateDifficultyMania           |    12.98 ms |  1.103 ms |   3.252 ms |    12.414 ms |  1062.5000 |   375.0000 |    93.7500 |   5.84 MB |
| CalculateDifficultyOsuHundredTimes | 1,691.02 ms | 90.825 ms | 263.499 ms | 1,640.450 ms | 96000.0000 | 44000.0000 | 13000.0000 | 507.88 MB |
