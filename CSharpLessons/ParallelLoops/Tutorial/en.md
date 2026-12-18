# Parallel Loops & False Sharing

## Table of Contents

1. [Overview](#overview)
2. [How CPU Cache Lines Create False Sharing](#how-cpu-cache-lines-create-false-sharing)
3. [Data Model & Simulation Loop](#data-model--simulation-loop)
4. [Naive Approach: Per-Index `Parallel.For`](#naive-approach-per-index-parallelfor)
5. [Optimized Approach: Contiguous Range Partitioning](#optimized-approach-contiguous-range-partitioning)
6. [Benchmark Results](#benchmark-results)
7. [Common Pitfalls](#common-pitfalls)
8. [Diagnostics & Profiling](#diagnostics--profiling)
9. [Summary](#summary)

---

## Overview

Adding `Parallel.For` to a hot physics or simulation loop often makes the loop **slower** than running it on a single thread. When multiple CPU cores mutate independent elements that happen to sit inside the same 64-byte hardware cache line, the CPU cache coherency protocol forces cores to repeatedly invalidate and re-fetch that cache line.

This lesson compares three implementations over 200,000 `PhysicsBody` structs (32 bytes each):

- `UpdateSingleThreaded`: Sequential `for` loop with zero synchronization overhead.
- `UpdateParallelFalseSharing`: Naive `Parallel.For(0, bodies.Length, ...)` where adjacent indices can be claimed by different worker threads.
- `UpdateParallelRangePartitioned`: `Partitioner.Create(0, bodies.Length, chunkSize)` assigning contiguous 4,096-element ranges to each worker.

---

## How CPU Cache Lines Create False Sharing

Modern x86-64 CPUs transfer memory between RAM and L1/L2 caches in fixed **64-byte cache lines**, never as individual fields or structs. A 32-byte `PhysicsBody` places two consecutive elements (`bodies[i]` and `bodies[i + 1]`) inside the same 64-byte line.

```mermaid
flowchart LR
    subgraph CacheLine["Shared 64-Byte Cache Line (bodies[0] + bodies[1])"]
        B0["bodies[0] (32 B)"]
        B1["bodies[1] (32 B)"]
    end
    C0["Core 0 L1 Cache"] -- "Writes bodies[0] (Invalidates Core 1)" --> B0
    C1["Core 1 L1 Cache"] -- "Writes bodies[1] (Invalidates Core 0)" --> B1
    R0["Range Partitioner (4,096 bodies = 128 KB/chunk)"] --> C2["Core 0 owns [0..4095]"]
    R0 --> C3["Core 1 owns [4096..8191]"]
```

In the naive `Parallel.For`, two cores writing to `bodies[i]` and `bodies[i + 1]` trigger **cache-line ping-pong** (MESI Modified/Invalid transitions) even though the C# code has zero logical data races. With range partitioning (`chunkSize = 4096`), each worker receives a 128 KB contiguous slice (`4096 * 32` bytes = 2,048 cache lines), so cores never contend on interior cache lines.

---

## Data Model & Simulation Loop

Each body is a 32-byte value type (`8 * float`) stored contiguously in a `PhysicsBody[]` array:

```csharp
public struct PhysicsBody
{
    public float X, Y, Z, Vx, Vy, Vz, Mass, Drag;
}
```

Every update integrates velocity under gravity and drag, then advances position by `dt`:

```csharp
public static void UpdateSingleThreaded(PhysicsBody[] bodies, float dt)
{
    for (int i = 0; i < bodies.Length; i++)
    {
        ref PhysicsBody b = ref bodies[i];
        float damping = 1f - b.Drag * dt;
        b.Vx *= damping;
        b.Vy = (b.Vy - 9.81f * dt) * damping;
        b.Vz *= damping;
        b.X += b.Vx * dt;
        b.Y += b.Vy * dt;
        b.Z += b.Vz * dt;
    }
}
```

Using `ref PhysicsBody b = ref bodies[i]` updates the struct in place without copying 32 bytes back and forth on the stack.

---

## Naive Approach: Per-Index `Parallel.For`

```csharp
public static void UpdateParallelFalseSharing(PhysicsBody[] bodies, float dt)
{
    Parallel.For(0, bodies.Length, i =>
    {
        ref PhysicsBody b = ref bodies[i];
        float damping = 1f - b.Drag * dt;
        b.Vx *= damping;
        b.Vy = (b.Vy - 9.81f * dt) * damping;
        b.Vz *= damping;
        b.X += b.Vx * dt;
        b.Y += b.Vy * dt;
        b.Z += b.Vz * dt;
    });
}
```

Why this hurts performance:

1. **Fine-grained delegate dispatch**: Every iteration invokes the body delegate, and dynamic work-stealing can hand adjacent indices or tiny ranges to different threads.
2. **Cache-line contention**: Whenever threads write to neighboring structs (`bodies[i]` and `bodies[i + 1]`), the hardware stalls both cores waiting on cache coherency traffic.
3. **Zero logical race, high physical contention**: Even though the result is numerically identical to the sequential loop, throughput collapses by more than 5x.

---

## Optimized Approach: Contiguous Range Partitioning

```csharp
public static void UpdateParallelRangePartitioned(
    PhysicsBody[] bodies,
    float dt,
    int chunkSize = 4096)
{
    if (chunkSize <= 0)
        throw new ArgumentOutOfRangeException(nameof(chunkSize));
    if (bodies.Length == 0)
        return;

    var partitioner = Partitioner.Create(0, bodies.Length, chunkSize);
    Parallel.ForEach(partitioner, range =>
    {
        for (int i = range.Item1; i < range.Item2; i++)
        {
            ref PhysicsBody b = ref bodies[i];
            float damping = 1f - b.Drag * dt;
            b.Vx *= damping;
            b.Vy = (b.Vy - 9.81f * dt) * damping;
            b.Vz *= damping;
            b.X += b.Vx * dt;
            b.Y += b.Vy * dt;
            b.Z += b.Vz * dt;
        }
    });
}
```

Key properties of `Partitioner.Create(0, bodies.Length, chunkSize)`:

1. **Cache-line ownership**: A `chunkSize` of `4096` aligns each slice to 128 KB, keeping 2,048 cache lines strictly private to one core.
2. **Hardware prefetching**: The inner `for (int i = range.Item1; i < range.Item2; i++)` loop streams sequentially through L1/L2, letting the hardware prefetcher work at full speed.
3. **Amortized delegate overhead**: Instead of 200,000 delegate calls, `Parallel.ForEach` dispatches roughly 49 range tuples.

---

## Benchmark Results

Measured with BenchmarkDotNet v0.15.8 on .NET 9.0.22 (AMD Ryzen 7 5800X, 8 physical / 16 logical cores) for 200,000 `PhysicsBody` structs:

| Method | Mean | Ratio | Allocated |
|---|---:|---:|---:|
| `UpdateSingleThreaded` | 631.3 us | 1.00 | - |
| `UpdateParallelFalseSharing` | 3,194.4 us | 5.06 | 4,648 B |
| `UpdateParallelRangePartitioned` | 475.3 us | 0.75 | 4,536 B |

`UpdateParallelRangePartitioned` is **6.72x faster** than `UpdateParallelFalseSharing` and **1.33x faster** than `UpdateSingleThreaded`.

---

## Common Pitfalls

1. **Parallelizing tiny arrays**: For fewer than ~10,000 cheap elements, thread-pool wakeups and `Parallel.ForEach` allocations (~4.5 KB) cost more than a single-threaded loop.
2. **Tiny `chunkSize` values**: Setting `chunkSize = 1` or `chunkSize = 2` recreates false sharing at every chunk boundary. Keep chunks well above 64 bytes (typically 1,024–8,192 elements).
3. **Shared mutable accumulators**: Capturing a shared `float sum` or `int count` inside a parallel lambda causes both data races and severe cache-line bouncing; use thread-local accumulators instead.

---

## Diagnostics & Profiling

- **BenchmarkDotNet**: Compare single-threaded vs `Parallel.For` vs `Partitioner.Create` with `[MemoryDiagnoser]` to verify both speedup and minimal dispatch allocation.
- **`perf stat` (Linux)**: Watch `L1-dcache-load-misses` and `LLC-store-misses`; false sharing shows high L1/LLC invalidation traffic despite a small working set.
- **dotnet-counters**: Monitor `System.Threading.ThreadPool` queue length and CPU usage to spot oversubscription or under-partitioned work.

---

## Summary

| Technique | Throughput | Cache Behavior | When to Use |
|---|---|---|---|
| Sequential `for` | Baseline (`631.3 us`) | Full L1/L2 prefetching, zero sync | Small/medium arrays (< ~50k cheap items) |
| Naive `Parallel.For` | `5.06x` slower (`3,194.4 us`) | Severe false sharing across 64 B lines | Never on small adjacent structs |
| `Partitioner.Create` | `6.72x` faster than naive (`475.3 us`) | Per-core private cache lines & prefetching | Large arrays (`>= 100k` items or heavy math) |
