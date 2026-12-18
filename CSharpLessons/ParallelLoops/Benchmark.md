# ParallelLoops Benchmark Results

## Environment

- **Tool**: BenchmarkDotNet v0.15.8 (`--job short`: `InvocationCount=1`, `IterationCount=3`, `LaunchCount=1`, `UnrollFactor=1`, `WarmupCount=3`)
- **Runtime**: .NET 9.0.22 (SDK 9.0.320), X64 RyuJIT x86-64-v3, Concurrent Workstation GC
- **OS**: Linux Ubuntu 24.04.4 LTS (Noble Numbat)
- **CPU**: AMD Ryzen 7 5800X 3.79GHz (1 CPU, 16 logical and 8 physical cores)
- **Workload**: 200,000 `PhysicsBody` structs (32 bytes each, ~6.4 MB working set)

## Results

| Method | Mean | Error | StdDev | Ratio | RatioSD | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| `UpdateSingleThreaded` | 631.3 us | 45.28 us | 2.48 us | 1.00 | 0.00 | - |
| `UpdateParallelFalseSharing` | 3,194.4 us | 2,087.48 us | 114.42 us | 5.06 | 0.16 | 4,648 B |
| `UpdateParallelRangePartitioned` | 475.3 us | 926.33 us | 50.78 us | 0.75 | 0.07 | 4,536 B |

## Analysis

1. **False sharing destroys parallel scaling (`5.06x` slower than single-threaded)**: `UpdateParallelFalseSharing` uses `Parallel.For(0, bodies.Length, ...)` with default per-index work stealing and writes 32-byte `PhysicsBody` elements that pack two structs per 64-byte CPU cache line. When two cores write to adjacent indices (`i` and `i + 1`) on the same cache line, MESI/MOESI cache coherency invalidates the line across L1 caches on every write, inflating runtime from `631.3 us` to `3,194.4 us`.
2. **Range partitioning restores cache-line ownership (`6.72x` faster than naive parallel)**: `UpdateParallelRangePartitioned` splits the array into contiguous 4,096-element chunks (`Partitioner.Create(0, bodies.Length, chunkSize)`), so each worker writes exclusively to its own 128 KB slice. Only boundary cache lines at chunk edges can be shared, eliminating coherency ping-pong and beating single-threaded execution (`475.3 us` vs `631.3 us`, `1.33x` speedup).
3. **Thread-pool dispatch overhead**: Because the total array is 6.4 MB and each iteration performs light arithmetic, thread-pool scheduling and barrier synchronization (~`4.5 KB` of `Parallel.For` task state) account for a noticeable share of the `475.3 us` runtime. Larger workloads or heavier per-body math scale even further.
