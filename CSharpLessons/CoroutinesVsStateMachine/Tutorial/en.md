# Coroutines vs. Struct State Machine

## Table of Contents

1. [Overview](#overview)
2. [What the C# Compiler Generates for `IEnumerator`](#what-the-c-compiler-generates-for-ienumerator)
3. [Heap Iterator Classes vs. Contiguous Structs](#heap-iterator-classes-vs-contiguous-structs)
4. [Naive Approach: `IEnumerator` Coroutines](#naive-approach-ienumerator-coroutines)
5. [Optimized Approach: `AbilitySequenceState` Struct Array](#optimized-approach-abilitysequencestate-struct-array)
6. [Benchmark Results](#benchmark-results)
7. [Common Pitfalls](#common-pitfalls)
8. [Diagnostics & Profiling](#diagnostics--profiling)
9. [Summary](#summary)

---

## Overview

In C# game loops (especially Unity), `IEnumerator` coroutines let you write multi-step gameplay sequences using `yield return`. Behind the scenes, however, every started coroutine allocates a heap-resident state machine class (`<Run>d__`) plus wait objects (`WaitDelay` / `WaitForSeconds`), causing continuous GC pressure when thousands of sequences run concurrently.

This lesson compares two approaches across 5,000 concurrent ability sequences (`Windup -> ActiveStrike -> Recovery -> Cooldown -> Completed`) over 60 ticks:

- `CoroutineSequenceRunner`: Heap-allocated `IEnumerator` iterator classes yielding `WaitDelay` tokens.
- `StructSequenceRunner`: Contiguous `AbilitySequenceState[]` value-type array stepped via `Span<AbilitySequenceState>`.

---

## What the C# Compiler Generates for `IEnumerator`

When you write `private IEnumerator Run() { ... yield return new WaitDelay(...); }`, Roslyn rewrites the method into a sealed heap class implementing `IEnumerator<object>`, storing all local variables and the current state integer as fields. Calling `Run()` allocates that class on the managed heap, and every `yield return new WaitDelay(...)` allocates another heap object.

---

## Heap Iterator Classes vs. Contiguous Structs

```mermaid
flowchart LR
    C1["CoroutineSequenceInstance"] --> D1["<Run>d__ heap class"]
    D1 --> W1["new WaitDelay(...) heap object"]
    S["AbilitySequenceState[5000] (single 78 KB array)"] --> L["StepAll(Span<AbilitySequenceState>, dt) (0 B/step)"]
```

With value-type structs stored inline inside one array, stepping all 5,000 sequences becomes a single sequential scan with zero virtual `MoveNext()` calls and zero pointer chasing.

---

## Naive Approach: `IEnumerator` Coroutines

```csharp
private IEnumerator Run()
{
    Phase = AbilityPhase.Windup;
    yield return new WaitDelay(AbilityConfig.WindupDuration);

    Phase = AbilityPhase.ActiveStrike;
    TotalDamage += BaseDamage;
    yield return new WaitDelay(AbilityConfig.ActiveDuration);

    Phase = AbilityPhase.Recovery;
    TotalDamage += BaseDamage * 0.25f;
    yield return new WaitDelay(AbilityConfig.RecoveryDuration);

    Phase = AbilityPhase.Cooldown;
    yield return new WaitDelay(AbilityConfig.CooldownDuration);

    Phase = AbilityPhase.Completed;
}
```

Every `Restart()` allocates a fresh `<Run>d__` object and every phase transition allocates a new `WaitDelay`.

---

## Optimized Approach: `AbilitySequenceState` Struct Array

```csharp
public static float StepAll(Span<AbilitySequenceState> states, float dt)
{
    float sum = 0f;
    for (int i = 0; i < states.Length; i++)
    {
        ref AbilitySequenceState s = ref states[i];
        if (s.Phase != AbilityPhase.Completed)
        {
            s.Timer -= dt;
            if (s.Timer <= 1e-6f)
            {
                switch (s.Phase)
                {
                    case AbilityPhase.Windup:
                        s.Phase = AbilityPhase.ActiveStrike;
                        s.TotalDamage += s.BaseDamage;
                        s.Timer = AbilityConfig.ActiveDuration;
                        break;
                    case AbilityPhase.ActiveStrike:
                        s.Phase = AbilityPhase.Recovery;
                        s.TotalDamage += s.BaseDamage * 0.25f;
                        s.Timer = AbilityConfig.RecoveryDuration;
                        break;
                    case AbilityPhase.Recovery:
                        s.Phase = AbilityPhase.Cooldown;
                        s.Timer = AbilityConfig.CooldownDuration;
                        break;
                    case AbilityPhase.Cooldown:
                        s.Phase = AbilityPhase.Completed;
                        s.Timer = 0f;
                        break;
                }
            }
        }
        sum += s.TotalDamage;
    }
    return sum;
}
```

---

## Benchmark Results

Measured with BenchmarkDotNet v0.15.8 on .NET 9.0.22 (AMD Ryzen 7 5800X, 5,000 sequences x 60 ticks):

| Method | Mean | Ratio | Gen0 | Gen1 | Allocated |
|---|---:|---:|---:|---:|---:|
| `CoroutinesCreateAndStep` | 996.3 us | 1.00 | 56.6406 | 40.0391 | 937.52 KB |
| `StructStateMachineCreateAndStep` | 324.5 us | 0.33 | 4.3945 | - | 78.15 KB |

`StructStateMachineCreateAndStep` runs **`3.07x` faster**, cuts batch allocation by **`91.66%`**, eliminates Gen1 GC, and allocates **`0 B`** during `StepAll` and `Reset`.

---

## Common Pitfalls

1. **Forgetting `ref` when indexing a struct array**: Writing `var s = states[i];` copies the struct instead of mutating it in place.
2. **Replacing rare cutscenes prematurely**: A handful of complex narrative sequences run fine as coroutines when readability beats micro-optimization.
3. **Hidden `yield return new WaitForSeconds`**: Even caching the wait object still leaves the `<Run>d__` class allocation per coroutine restart.

---

## Diagnostics & Profiling

- **BenchmarkDotNet `[MemoryDiagnoser]`**: Spot Gen0/Gen1 collections and per-batch allocation ratios.
- **`GC.GetAllocatedBytesForCurrentThread()`**: Assert `0 B` allocated around `Reset` + `StepAll` loops in unit tests.

---

## Summary

| Approach | Batch Allocation (5,000) | Step/Reset Allocation | Time (60 ticks) |
|---|---:|---:|---:|
| `IEnumerator` coroutines | 937.52 KB | Heap wait tokens | 996.3 us |
| `AbilitySequenceState[]` structs | 78.15 KB (`-91.66%`) | 0 B | 324.5 us (`3.07x` faster) |
