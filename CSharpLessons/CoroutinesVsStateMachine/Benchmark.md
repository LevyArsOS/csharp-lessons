# CoroutinesVsStateMachine Benchmark Results

## Environment

- **Tool**: BenchmarkDotNet v0.15.8 (`--job short`: `IterationCount=3`, `LaunchCount=1`, `WarmupCount=3`)
- **Runtime**: .NET 9.0.22 (SDK 9.0.320), X64 RyuJIT x86-64-v3, Concurrent Workstation GC
- **OS**: Linux Ubuntu 24.04.4 LTS (Noble Numbat)
- **CPU**: AMD Ryzen 7 5800X 3.79GHz (1 CPU, 16 logical and 8 physical cores)
- **Workload**: 5,000 concurrent multi-phase ability sequences (`Windup -> ActiveStrike -> Recovery -> Cooldown -> Completed`) x 60 ticks

## Results

| Method | Mean | Ratio | Gen0 | Gen1 | Allocated | Alloc Ratio |
|---|---:|---:|---:|---:|---:|---:|
| `CoroutinesCreateAndStep` | 996.3 us | 1.00 | 56.6406 | 40.0391 | 937.52 KB | 1.00 |
| `StructStateMachineCreateAndStep` | 324.5 us | 0.33 | 4.3945 | - | 78.15 KB | 0.08 |

## Analysis

1. **Heap coroutine overhead (`996.3 us`, `937.52 KB`, Gen1 collections)**: Each `CoroutineSequenceInstance` allocates an instance, a compiler-synthesized `<Run>d__` iterator state machine class, and one `WaitDelay` object per `yield return`. That triggers ~12x more allocation and Gen1 promotions.
2. **Contiguous struct state machine (`324.5 us`, `78.15 KB`, `3.07x` faster)**: `StructSequenceRunner` stores all 5,000 `AbilitySequenceState` structs inline inside a single `78.15 KB` array, eliminating Gen1 GC entirely (`-91.66%` allocated bytes on creation) and allocating `0 B` during `StepAll` and `Reset`.
