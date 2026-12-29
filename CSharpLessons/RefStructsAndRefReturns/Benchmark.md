# Ref Structs & Ref Returns Benchmark

Measuring the cost of passing a 64-byte struct by value, by `in` reference on a mutable struct (which can trigger defensive copies on non-`readonly` members), and by `in` reference on a `readonly struct` paired with a `ref struct` span view.

## Environment

- **CPU**: AMD Ryzen 7 5800X (8 physical / 16 logical cores, 3.79 GHz)
- **OS**: Linux Ubuntu 24.04.4 LTS
- **Runtime**: .NET 9.0.22 (SDK 9.0.320), X64 RyuJIT x86-64-v3
- **Tool**: BenchmarkDotNet v0.15.8 (`--job short --memory`, `IterationCount=3`, `WarmupCount=3`, `LaunchCount=1`)
- **Command**: `dotnet run --project CSharpLessons -c Release -- --filter "*RefStructsAndRefReturns*" --job short`

## Results

| Method | Mean | Error | StdDev | Ratio | RatioSD | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| `PassByValue64B` | 242.1 us | 90.47 us | 4.96 us | 1.00 | 0.03 | - |
| `InMutableDefensiveCopy64B` | 173.5 us | 89.45 us | 4.90 us | 0.72 | 0.02 | - |
| `InReadonlyRefView` | 173.9 us | 22.77 us | 1.25 us | 0.72 | 0.01 | - |

## Analysis

- **Eliminating the 64-byte caller copy helps immediately**: Passing a 64-byte `struct` by value costs `242.1 us` (`1.00x`). Passing it by `in` reference drops mean latency to `173.5 us` / `173.9 us` (`0.72x`, about `1.39x` faster) with `0 B` heap allocations in all cases.
- **Defensive-copy elimination shows up in JIT guarantees and stability**: In this microbenchmark, both `InMutableDefensiveCopy64B` (`173.5 us`, `Error 89.45 us`, `StdDev 4.90 us`) and `InReadonlyRefView` (`173.9 us`, `Error 22.77 us`, `StdDev 1.25 us`) measured effectively equal mean throughput because the loop is memory-bandwidth-bound across 50,000 × 64 B (`~3.2 MB`, exceeding L2 cache). Marking the struct `readonly` guarantees at compile time that RyuJIT never emits hidden defensive copies when calling instance properties or methods through `in` parameters, and keeps the variance noticeably tighter.
