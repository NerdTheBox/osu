```

BenchmarkDotNet v0.15.8, macOS Monterey 12.7.6 (21H1320) [Darwin 21.6.0]
Apple M1, 1 CPU, 8 logical and 8 physical cores
.NET SDK 10.0.201
  [Host]     : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a
  DefaultJob : .NET 10.0.5 (10.0.5, 10.0.526.15411), Arm64 RyuJIT armv8.0-a


```
| Method                          | Mean      | Error     | StdDev     | Median    | Allocated |
|-------------------------------- |----------:|----------:|-----------:|----------:|----------:|
| CarouselBeatmapFilter           | 12.050 ns | 0.0173 ns |  0.0154 ns | 12.048 ns |         - |
| CriteriaMatchingSpecificRuleset |  6.629 ns | 0.1523 ns |  0.2706 ns |  6.628 ns |         - |
| CriteriaMatchingRangeMax        | 45.873 ns | 5.8861 ns | 17.3554 ns | 44.209 ns |         - |
| CriteriaMatchingTerms           | 62.078 ns | 1.6102 ns |  4.6970 ns | 60.788 ns |         - |
| CriteriaMatchingCreator         | 15.785 ns | 0.3261 ns |  0.2891 ns | 15.682 ns |         - |
| CriteriaMatchingBeatmapIDs      | 72.566 ns | 1.2572 ns |  1.4966 ns | 72.126 ns |         - |
