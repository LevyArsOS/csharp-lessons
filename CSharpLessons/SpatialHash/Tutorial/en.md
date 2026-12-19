# Spatial Hash & Zero-Allocation Uniform Grid

## Table of Contents

1. [Overview](#overview)
2. [Why $O(n^2)$ Broadphase Breaks Down](#why-on2-broadphase-breaks-down)
3. [Intrusive `cellHeads[]` & `bodyNext[]` Architecture](#intrusive-cellheads--bodynext-architecture)
4. [Naive Approach: All-Pairs Brute Force](#naive-approach-all-pairs-brute-force)
5. [Optimized Approach: `UniformSpatialGrid`](#optimized-approach-uniformspatialgrid)
6. [Benchmark Results](#benchmark-results)
7. [Common Pitfalls](#common-pitfalls)
8. [Diagnostics & Profiling](#diagnostics--profiling)
9. [Summary](#summary)

---

## Overview

Broadphase collision detection filters out distant objects before expensive narrowphase checks. Testing every pair of $N = 5,000$ circles takes $12,497,500$ checks per frame, while naive spatial hashes using `Dictionary<(int, int), List<int>>` allocate bucket lists and box keys every frame.

This lesson compares:

- `CollisionBroadphase.CountPairsBruteForce`: Nested $O(n^2)$ loop over `ReadOnlySpan<CircleBody>`.
- `UniformSpatialGrid`: Pre-allocated uniform 2D grid using two flat `int[]` arrays (`_cellHeads` and `_bodyNext`) with **0 B** per-frame heap allocation.

---

## Why $O(n^2)$ Broadphase Breaks Down

When bodies move every frame, broadphase runs every tick. Doubling $N$ quadruples the work in brute force ($N = 5,000 \rightarrow 12.5\text{M}$ checks; $N = 10,000 \rightarrow 50\text{M}$ checks). A uniform grid partitions the 2D arena into square cells of size `cellSize >= 2 * maxRadius`, guaranteeing that any two overlapping circles live in the same cell or one of the 8 adjacent cells ($3 \times 3$ neighborhood).

---

## Intrusive `cellHeads[]` & `bodyNext[]` Architecture

Instead of allocating `List<int>` per cell, `UniformSpatialGrid` stores an intrusive singly linked list inside two flat arrays:

```mermaid
flowchart LR
    H["cellHeads[cell] = headBodyId (or -1)"] --> B4["bodyNext[4] = 1"]
    B4 --> B1["bodyNext[1] = 0"]
    B1 --> B0["bodyNext[0] = -1 (end)"]
    Q["Body i checks 3x3 cells (cx-1..cx+1, cy-1..cy+1)"] --> H
```

Rebuilding the entire grid takes one `Array.Fill(_cellHeads, -1)` plus one $O(n)$ pass setting `_bodyNext[i] = _cellHeads[cell]; _cellHeads[cell] = i;`.

---

## Naive Approach: All-Pairs Brute Force

```csharp
for (int i = 0; i < bodies.Length - 1; i++)
{
    float xi = bodies[i].X;
    float yi = bodies[i].Y;
    float ri = bodies[i].Radius;

    for (int j = i + 1; j < bodies.Length; j++)
    {
        float dx = bodies[j].X - xi;
        float dy = bodies[j].Y - yi;
        float rSum = ri + bodies[j].Radius;
        if (dx * dx + dy * dy <= rSum * rSum)
        {
            count++;
            checksum += (long)i * 100003L + j;
        }
    }
}
```

The code is simple and allocates zero bytes, but wastes >99% of its time comparing bodies on opposite sides of the arena.

---

## Optimized Approach: `UniformSpatialGrid`

```csharp
public void Rebuild(ReadOnlySpan<CircleBody> bodies)
{
    Array.Fill(_cellHeads, -1);
    for (int i = 0; i < bodies.Length; i++)
    {
        int cx = ClampCell((int)MathF.Floor(bodies[i].X * _invCellSize), _cols);
        int cy = ClampCell((int)MathF.Floor(bodies[i].Y * _invCellSize), _rows);
        int cell = cy * _cols + cx;
        _bodyNext[i] = _cellHeads[cell];
        _cellHeads[cell] = i;
    }
}
```

During `CountPairs`, each body `i` inspects its clamped $3 \times 3$ cell window and only checks pairs where `j > i`. Filtering `j > i` prevents double-counting `(i, j)` and `(j, i)` without needing a `HashSet<(int, int)>`.

---

## Benchmark Results

Measured with BenchmarkDotNet v0.15.8 on .NET 9.0.22 (AMD Ryzen 7 5800X, 5,000 `CircleBody` structs):

| Method | Mean | Ratio | Allocated |
|---|---:|---:|---:|
| `BruteForce` | 10,782.3 us | 1.00 | - |
| `UniformGrid` | 759.9 us | 0.07 | - |

`UniformGrid` is **14.19x faster** than `BruteForce` with **0 B** allocated per query frame.

---

## Common Pitfalls

1. **Setting `cellSize < 2 * maxRadius`**: A large circle whose center sits in cell `(cx, cy)` can overlap a circle centered two cells away, silently missing collisions in a $3 \times 3$ query.
2. **Degenerate clustering**: If all 5,000 bodies stack inside a single cell, the $3 \times 3$ scan degrades back to $O(n^2)$ inside that cell.
3. **Forgetting `j > i` deduplication**: Without `j > i`, pairs in the same or adjacent cells are reported twice.

---

## Diagnostics & Profiling

- **`GC.GetAllocatedBytesForCurrentThread()`**: Assert `0` bytes allocated across `Rebuild` + `CountPairs` after JIT warmup.
- **BenchmarkDotNet `[MemoryDiagnoser]`**: Confirms `Allocated: -` alongside the `14.19x` latency reduction.

---

## Summary

| Approach | Complexity | Per-Frame Allocations | Mean (5,000 bodies) |
|---|---|---|---|
| `BruteForce` | $O(n^2)$ | 0 B | 10,782.3 us |
| `UniformGrid` (intrusive `head[]` / `next[]`) | $O(n + \text{cells})$ | 0 B | 759.9 us (`14.19x` faster) |
