# HotReloadDesign Benchmark Results

## Environment

- **Tool**: BenchmarkDotNet v0.15.8 (`--job short`: `IterationCount=3`, `LaunchCount=1`, `WarmupCount=3`)
- **Runtime**: .NET 9.0.22 (SDK 9.0.320), X64 RyuJIT x86-64-v3, Concurrent Workstation GC
- **OS**: Linux Ubuntu 24.04.4 LTS (Noble Numbat)
- **CPU**: AMD Ryzen 7 5800X 3.79GHz (1 CPU, 16 logical and 8 physical cores)
- **Workload**: 20,000 entities, mid-simulation `v1 -> v2` rule reload + 1 simulation step

## Results

| Method | Mean | Ratio | Gen0 | Gen1 | Gen2 | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| `StatefulReloadAndStep` | 1,191.34 us | 1.01 | 97.6563 | 95.7031 | 48.8281 | 1,280,057 B |
| `SeparatedHotReloadAndStep` | 72.52 us | 0.06 | - | - | - | - |

## Analysis

1. **Entangled object-graph reload (`1,191.34 us`, `1,280,057 B`, Gen0/1/2)**: When mutable state and behavior logic live inside the same heap-allocated `StatefulAgent` class, reloading to `v2` allocates a brand-new 20,000-element array and copies every field into new objects, triggering Gen2 collections.
2. **Separated state buffer + stateless system (`72.52 us`, `0 B`, `16.43x` faster)**: `HotReloadWorld` swaps only `_rules` and `_system`, leaving the contiguous `AgentState[]` array untouched in memory with zero heap allocations and zero GC collections.
