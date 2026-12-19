# `ArrayPool<T>.Shared` for Zero-Allocation Scratch Buffers in C#

## Table of Contents

- [Introduction](#introduction)
- [What Actually Happens Under the Hood?](#what-actually-happens-under-the-hood)
- [Step-by-Step Code Walkthrough](#step-by-step-code-walkthrough)
  - [The Naive Approach: Per-Query `new int[]`](#the-naive-approach-per-query-new-int)
  - [The Optimized Approach: `ArrayPool<int>.Shared` + `Span<int>`](#the-optimized-approach-arraypoolintshared--spanint)
- [Benchmark Results](#benchmark-results)
- [Common Pitfalls & When NOT to Use This](#common-pitfalls--when-not-to-use-this)
- [How to Diagnose Scratch-Buffer GC Churn](#how-to-diagnose-scratch-buffer-gc-churn)
- [Summary Comparison](#summary-comparison)

---

## Introduction

Pathfinding queries (BFS, Dijkstra, A*) need temporary scratch arrays for visited distances and frontier queues. Allocating `new int[4096]` twice per search across 1,000 NPC queries allocates **23.96 MB** of short-lived arrays, triggering Gen0 and Gen1 garbage collections and frame-time jitter.

`ArrayPool<T>.Shared` lets you rent reusable arrays from power-of-two size buckets, slice them to exact bounds with `.AsSpan(0, cellCount)`, and return them in a `finally` block with **0 B** steady-state heap allocations.

---

## What Actually Happens Under the Hood?

`ArrayPool<T>.Shared` maintains per-thread local caches and shared power-of-two buckets (`16`, `32`, ..., `4096`, `8192`, ...).
- `Rent(4096)` returns an array of length `>= 4096` (possibly containing **stale data** from a previous renter).
- Slicing `.AsSpan(0, cellCount)` prevents accidentally reading trailing elements beyond `cellCount`.
- Returning in `finally` restores the array to the pool even if an exception occurs.

```mermaid
flowchart LR
    subgraph Naive["Naive: Per-Query new int[] (23.96 MB / 1k queries)"]
        N1["Query i"] --> N2["new int[4096] x 2"]
        N2 --> N3["Gen0 / Gen1 GC sweeps"]
    end

    subgraph Optimized["Optimized: ArrayPool<int>.Shared (0 B)"]
        O1["Rent(4096) from bucket"] --> O2["Slice .AsSpan(0, 4096) + Fill(-1)"]
        O2 --> O3["Run BFS"]
        O3 --> O4["finally: Return(raw)"]
    end
```

---

## Step-by-Step Code Walkthrough

### The Naive Approach: Per-Query `new int[]`

In [GridPathfinder.cs](../Data/GridPathfinder.cs), `FindShortestPathNaive` allocates `new int[cellCount]` for `distances` and `queue` on every call (`23,955,680 B` across 1,000 queries).

### The Optimized Approach: `ArrayPool<int>.Shared` + `Span<int>`

`FindShortestPathPooled` rents both buffers, slices `distances` to `cellCount`, initializes only the active slice via `distances.Fill(-1)`, and guarantees return in `finally`:

```csharp
int[] distancesRaw = ArrayPool<int>.Shared.Rent(cellCount);
int[] queueRaw = ArrayPool<int>.Shared.Rent(cellCount);
try
{
    Span<int> distances = distancesRaw.AsSpan(0, cellCount);
    distances.Fill(-1);
    Span<int> queue = queueRaw.AsSpan(0, cellCount);
    return RunBfs(grid, startIndex, goalIndex, distances, queue);
}
finally
{
    ArrayPool<int>.Shared.Return(distancesRaw);
    ArrayPool<int>.Shared.Return(queueRaw);
}
```

---

## Benchmark Results

Measured with BenchmarkDotNet on .NET 9.0.22 (`--filter "*ArrayPool*" --job short`) for 1,000 BFS queries on a `64x64` grid:

| Method | Mean | StdDev | Gen0 / Gen1 | Allocated |
|---|---:|---:|---:|---:|
| `PathfindNaiveAllocations` | 10.634 ms | 0.4403 ms | 1421.88 / 78.13 | 23,955,680 B |
| `PathfindArrayPoolShared` | **8.995 ms** | **0.0670 ms** | **0 / 0** | **0 B** |

---

## Common Pitfalls & When NOT to Use This

- **Oversized length:** `Rent(1000)` returns a `1024`-element array. Always slice `.AsSpan(0, exactCount)` and never iterate `rented.Length`.
- **Stale data:** Rented arrays are **not** zeroed. Always initialize the slice (`distances.Fill(-1)`) before reading.
- **Double return or use-after-return:** Never touch a rented array after `Return()`, and never return the same array twice.
- **Keep `clearArray: false` for primitives:** `distances.Fill(-1)` clears only the used slice in one pass; `Return(arr, clearArray: true)` clears all `2^k` elements unnecessarily for `int[]`. (Use `clearArray: true` only for arrays of reference types to avoid retaining dead references.)

---

## How to Diagnose Scratch-Buffer GC Churn

1. **Check `[MemoryDiagnoser]`** for high `Gen0`/`Gen1` counts paired with `Allocated` in megabytes.
2. **Use `GC.GetAllocatedBytesForCurrentThread()` in unit tests** after warming up the pool buckets to verify `0 B`.

---

## Summary Comparison

| Criterion | Per-Query `new int[]` | `ArrayPool<int>.Shared` + `Span<int>` |
|---|---|---|
| Heap allocated (1,000 queries) | 23,955,680 B | **0 B (after warmup)** |
| GC collections (Gen0 / Gen1) | 1421.88 / 78.13 | **0 / 0** |
| Mean time & jitter (`StdDev`) | 10.634 ms (0.4403 ms) | **8.995 ms (0.0670 ms)** |
| Lifetime | Single call | Rent -> `try/finally` Return |
