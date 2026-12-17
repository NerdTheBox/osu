```

BenchmarkDotNet v0.15.8, macOS Monterey 12.7.6 (21H1320) [Darwin 21.6.0]
Apple M1, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.201
  [Host]     : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a


```
| Method                         | Mean     | Error     | StdDev    | Median   | Gen0   | Gen1   | Allocated |
|------------------------------- |---------:|----------:|----------:|---------:|-------:|-------:|----------:|
| BenchmarkToModDifficultyAdjust | 3.462 μs | 0.2747 μs | 0.7880 μs | 3.154 μs | 0.5646 | 0.0038 |   3.48 KB |
