# Hot-Reload Design: State Buffers & Stateless Systems

## Table of Contents

1. [Overview](#overview)
2. [Why Entangled OOP Graphs Break Hot-Reload](#why-entangled-oop-graphs-break-hot-reload)
3. [Stateful Objects vs. Separated State + System](#stateful-objects-vs-separated-state--system)
4. [Naive Approach: `StatefulWorld` Migration](#naive-approach-statefulworld-migration)
5. [Optimized Approach: `HotReloadWorld` Swap](#optimized-approach-hotreloadworld-swap)
6. [Benchmark Results](#benchmark-results)
7. [Common Pitfalls](#common-pitfalls)
8. [Diagnostics & Profiling](#diagnostics--profiling)
9. [Summary](#summary)

---

## Overview

Reloading gameplay tuning or behavior logic at runtime is painful when entities couple mutable state (`Health`, `Energy`, `PositionX`) with behavior inside heap-allocated class instances. Reloading forces either resetting the simulation or allocating and migrating every entity object.

This lesson compares two architectures across 20,000 entities reloaded mid-simulation from `v1` to `v2`:

- `StatefulWorld`: Re-allocates and migrates 20,000 `StatefulAgent` class instances on reload.
- `HotReloadWorld`: Stores contiguous `AgentState[]` structs separately from immutable `SimulationRules` and stateless `ISimulationRuleSystem` singletons.

---

## Why Entangled OOP Graphs Break Hot-Reload

1. **Migration allocation spikes**: Reloading 20,000 `StatefulAgent` objects allocates `1,280,057 B` (`~1.22 MB`) and triggers Gen0, Gen1, and Gen2 GC.
2. **State-loss risk**: Any field omitted during migration resets silently mid-session.
3. **Pointer chasing**: Even between reloads, stepping 20,000 scattered heap objects defeats hardware prefetching.

---

## Stateful Objects vs. Separated State + System

```mermaid
flowchart LR
    R["Rule / Logic Reload (v1 -> v2)"] --> N["StatefulWorld: new StatefulAgent[20k] + copy fields (1.28 MB)"]
    R --> S["HotReloadWorld: swap _rules + _system (O(1), 0 B)"]
    B["Contiguous AgentState[20k] buffer (untouched)"] --> S
```

Because `AgentState[]` holds pure data and `RulesV2System` holds zero instance fields, hot-swapping logic is just replacing two references.

---

## Naive Approach: `StatefulWorld` Migration

```csharp
public void ReloadToV2(SimulationRules newRules)
{
    var migrated = new StatefulAgent[Agents.Length];
    for (int i = 0; i < Agents.Length; i++)
    {
        var old = Agents[i];
        migrated[i] = new StatefulAgent(
            old.Health, old.Energy, old.PositionX, old.VelocityX,
            old.TicksAlive, newRules, useV2: true);
    }
    Agents = migrated;
}
```

---

## Optimized Approach: `HotReloadWorld` Swap

```csharp
public void SwapRules(in SimulationRules newRules, ISimulationRuleSystem newSystem)
{
    _rules = newRules;
    _system = newSystem;
}

public double Step(float dt)
{
    _system.Step(States, in _rules, dt);
    double sum = 0;
    for (int i = 0; i < States.Length; i++)
        sum += States[i].PositionX + States[i].Health + States[i].Energy;
    return sum;
}
```

---

## Benchmark Results

Measured with BenchmarkDotNet v0.15.8 on .NET 9.0.22 (AMD Ryzen 7 5800X, 20,000 entities):

| Method | Mean | Ratio | Gen0 | Gen1 | Gen2 | Allocated |
|---|---:|---:|---:|---:|---:|---:|
| `StatefulReloadAndStep` | 1,191.34 us | 1.01 | 97.6563 | 95.7031 | 48.8281 | 1,280,057 B |
| `SeparatedHotReloadAndStep` | 72.52 us | 0.06 | - | - | - | - |

`SeparatedHotReloadAndStep` is **`16.43x` faster**, triggers **zero GC collections**, and allocates **`0 B`**.

---

## Common Pitfalls

1. **Schema evolution**: Adding or reordering fields inside `AgentState` changes its memory layout; handle structural changes with versioned migration, not blind casts.
2. **Hidden mutable state in systems**: Storing caches or counters inside `RulesV2System` reintroduces state loss on swap. Keep systems strictly stateless.
3. **Stale references to `SimulationRules`**: Pass `in SimulationRules` by reference into `Step` rather than copying it onto every entity.

---

## Diagnostics & Profiling

- **BenchmarkDotNet `[MemoryDiagnoser]`**: Confirms Gen0/Gen1/Gen2 drop to zero on reload.
- **`GC.GetAllocatedBytesForCurrentThread()`**: Assert `0 B` across `SwapRules` + `Step` after warmup.

---

## Summary

| Architecture | Reload Cost | Allocated (20k) | GC Pressure | State Safety |
|---|---:|---:|---|---|
| Entangled `StatefulAgent[]` | 1,191.34 us | 1,280,057 B | Gen0 / Gen1 / Gen2 | Copy-prone |
| Separated `AgentState[]` + swap | 72.52 us (`16.43x` faster) | 0 B | None | Preserved in place |
