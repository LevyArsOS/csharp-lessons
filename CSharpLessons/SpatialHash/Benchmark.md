# SpatialHash Benchmark Results

## Environment

- **Tool**: BenchmarkDotNet v0.15.8 (`--job short`: `IterationCount=3`, `LaunchCount=1`, `WarmupCount=3`)
- **Runtime**: .NET 9.0.22 (SDK 9.0.320), X64 RyuJIT x86-64-v3, Concurrent Workstation GC
- **OS**: Linux Ubuntu 24.04.4 LTS (Noble Numbat)
- **CPU**: AMD Ryzen 7 5800X 3.79GHz (1 CPU, 16 logical and 8 physical cores)
- **Workload**: 5,000 `CircleBody` structs (radius `4..9`, `1000x1000` arena, `50x50` uniform grid with `cellSize = 20`)

## Results

| Method | Mean | Error | StdDev | Ratio | RatioSD | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| `BruteForce` | 10,782.3 us | 5,145.9 us | 282.06 us | 1.00 | 0.03 | - |
| `UniformGrid` | 759.9 us | 169.3 us | 9.28 us | 0.07 | 0.00 | - |

## Analysis

1. **Quadratic pair explosion (`10,782.3 us`)**: `BruteForce` evaluates $\frac{5000 \times 4999}{2} = 12,497,500$ distance checks every frame. Even with contiguous `CircleBody[]` storage, $O(n^2)$ arithmetic dominates frame time.
2. **Intrusive spatial grid (`759.9 us`, `14.19x` faster, `0 B` allocated)**: `UniformSpatialGrid` clears `_cellHeads` via `Array.Fill(_cellHeads, -1)`, inserts all 5,000 bodies into `_cellHeads` / `_bodyNext` in $O(n)$, and tests only local $3 \times 3$ neighbor cells (`j > i`). Zero heap allocations occur per frame because all index arrays are pre-allocated once.
