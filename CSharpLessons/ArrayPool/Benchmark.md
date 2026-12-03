# ArrayPool Benchmark

## Environment
- Runtime: .NET 9.0.22 (X64 RyuJIT x86-64-v3), Linux Ubuntu 24.04.4 LTS, AMD Ryzen 7 5800X
- Command: `dotnet run --project CSharpLessons -c Release -- --filter "*ArrayPool*" --job short`
- Workload: 1,000 BFS shortest-path queries on a `64x64` (`4,096`-cell) maze grid

## Results

| Method | Mean | StdDev | Ratio | Gen0 / Gen1 | Allocated |
|---|---:|---:|---:|---:|---:|
| `PathfindNaiveAllocations` | 10.634 ms | 0.4403 ms | 1.00 | 1421.88 / 78.13 | 23,955,680 B |
| `PathfindArrayPoolShared` | **8.995 ms** | **0.0670 ms** | **0.85** (1.18x faster) | **0 / 0** | **0 B** |

## Key Takeaways
- Allocating `new int[4096]` twice per query across 1,000 queries generates **23,955,680 B** (~23.96 MB) of managed heap garbage and triggers ~1,422 Gen0 and ~78 Gen1 collections per 1,000 runs.
- Renting from `ArrayPool<int>.Shared`, slicing `.AsSpan(0, cellCount)`, and returning in `finally` eliminates **100% of heap allocations (`0 B`)** and cuts jitter (`StdDev` drops 6.6x from `0.4403 ms` to `0.0670 ms`).
