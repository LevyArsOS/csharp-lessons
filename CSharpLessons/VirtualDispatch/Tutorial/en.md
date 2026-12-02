# Virtual Dispatch vs. Static Generic Struct Batches in C#

## Table of Contents

- [Introduction](#introduction)
- [What Actually Happens Under the Hood?](#what-actually-happens-under-the-hood)
- [Step-by-Step Code Walkthrough](#step-by-step-code-walkthrough)
  - [1. Shuffled `EnemyBase[]` Virtual Calls (Naive)](#1-shuffled-enemybase-virtual-calls-naive)
  - [2. Contiguous `EnemyData[]` Enum Switch](#2-contiguous-enemydata-enum-switch)
  - [3. Homogeneous Generic Struct Batches (`where TBehavior : struct`)](#3-homogeneous-generic-struct-batches-where-tbehavior--struct)
- [Benchmark Results](#benchmark-results)
- [Common Pitfalls & When NOT to Use This](#common-pitfalls--when-not-to-use-this)
- [How to Diagnose Virtual Dispatch Overhead](#how-to-diagnose-virtual-dispatch-overhead)
- [Summary Comparison](#summary-comparison)

---

## Introduction

Classic object-oriented game code stores enemies in a polymorphic array `EnemyBase[]` and calls `enemies[i].Step(dt)` inside the frame loop. While clean and extensible, a heterogeneous array of `MeleeEnemy`, `RangedEnemy`, `TankEnemy`, and `SwarmEnemy` instances creates three compounding bottlenecks: pointer chasing across scattered heap objects, indirect vtable lookups (or failed Guarded Devirtualization), and blocked JIT inlining.

This lesson compares shuffled `virtual` dispatch against contiguous `EnemyData[]` enum-switch dispatch and homogeneous `where TBehavior : struct, IEnemyBehavior` batches across **20,000 entities**.

---

## What Actually Happens Under the Hood?

1. **Polymorphic `EnemyBase[]`:** Each element is an 8-byte reference pointing to a heap object with a 16-byte header (`SyncBlock` + `MethodTable*`). Every `Step(dt)` dereferences the object pointer, loads its `MethodTable`, reads the vtable slot, and executes an indirect `call`. When 4 concrete types are interleaved, the CPU's Branch Target Buffer (BTB) and RyuJIT's Guarded Devirtualization miss frequently.
2. **Homogeneous `UpdateBatch<TBehavior>`:** Because `TBehavior` is constrained to `struct`, RyuJIT generates dedicated machine code for each concrete behavior (`MeleeBehavior`, `RangedBehavior`, etc.) and **inlines `Step()` directly into the loop** with zero branches and zero pointer chasing.

```mermaid
flowchart LR
    subgraph Naive["Naive: Shuffled EnemyBase[]"]
        N1["enemies[i] ref"] --> N2["Heap object + MethodTable*"]
        N2 --> N3["Vtable indirect call (BTB miss)"]
    end

    subgraph Optimized["Optimized: Homogeneous Generic Struct Batch"]
        O1["Contiguous Span of EnemyData"] --> O2["UpdateBatch<MeleeBehavior>"]
        O2 --> O3["JIT-inlined direct loop (0 branches)"]
    end
```

---

## Step-by-Step Code Walkthrough

### 1. Shuffled `EnemyBase[]` Virtual Calls (Naive)

In [EnemyBase.cs](../Data/EnemyBase.cs), four `sealed` subclasses override `public abstract float Step(float dt)`. Even with `sealed`, storing mixed subtypes in `EnemyBase[]` prevents static devirtualization.

### 2. Contiguous `EnemyData[]` Enum Switch

In [EnemyData.cs](../Data/EnemyData.cs), `EnemyData` packs all fields into a flat value type with an `EnemyKind` tag. Iterating `Span<EnemyData>` eliminates heap pointer chasing (`77.51 us` vs `102.75 us`), though the `switch` on `s.Kind` still branches per entity.

### 3. Homogeneous Generic Struct Batches (`where TBehavior : struct`)

Grouping entities by archetype into separate contiguous slices lets `UpdateBatch<TBehavior>` eliminate both pointer chasing and per-entity branching:

```csharp
public static double UpdateBatch<TBehavior>(Span<EnemyData> enemies, float dt)
    where TBehavior : struct, IEnemyBehavior
{
    double threat = 0.0;
    TBehavior behavior = default;
    for (int i = 0; i < enemies.Length; i++)
    {
        threat += behavior.Step(ref enemies[i], dt);
    }
    return threat;
}
```

---

## Benchmark Results

Measured with BenchmarkDotNet on .NET 9.0.22 (`--filter "*VirtualDispatch*" --job short`) for 20,000 entities:

| Method | Mean | StdDev | Speedup | Allocated |
|---|---:|---:|---:|---:|
| `ShuffledVirtualDispatch` | 102.75 us | 15.344 us | 1.00x | 0 B |
| `ContiguousEnumSwitch` | 77.51 us | 5.728 us | 1.33x | 0 B |
| `HomogeneousGenericStructBatches` | **52.67 us** | **0.457 us** | **1.95x** | 0 B |

---

## Common Pitfalls & When NOT to Use This

- **Do NOT eliminate `virtual` in cold UI, quest, or editor code:** Polymorphic hierarchies are far easier to extend when an object updates once per click or per second.
- **Avoid boxing `IEnemyBehavior`:** Calling a non-generic `IEnemyBehavior` parameter boxes `struct` behaviors. Always use `<TBehavior> where TBehavior : struct, IEnemyBehavior`.
- **Beware of `EnemyData` bloat:** Keep shared state structs compact; if archetypes have wildly different fields, separate them into distinct archetype arrays.

---

## How to Diagnose Virtual Dispatch Overhead

1. **Inspect JIT disassembly with `--disasm`:** Look for `call rax` / `cmp [rcx], MethodTable` guarded devirtualization checks inside inner loops.
2. **Check branch mispredictions (`perf stat -e branch-misses`)** when entity types are spawned in random order.

---

## Summary Comparison

| Criterion | Shuffled `EnemyBase[]` | Contiguous `enum` Switch | Homogeneous `where T : struct` |
|---|---|---|---|
| Memory layout | Scattered heap objects | Contiguous `EnemyData[]` | Contiguous `Span<EnemyData>` |
| Call mechanism | Indirect vtable / GDV | `switch` + inlined arms | **Fully JIT-inlined** |
| Mean time (20k entities) | 102.75 us | 77.51 us (1.33x) | **52.67 us (1.95x)** |
| Variance (`StdDev`) | 15.344 us | 5.728 us | **0.457 us** |
