# VirtualDispatch Benchmark

## Environment
- Runtime: .NET 9.0.22 (X64 RyuJIT x86-64-v3), Linux Ubuntu 24.04.4 LTS, AMD Ryzen 7 5800X
- Command: `dotnet run --project CSharpLessons -c Release -- --filter "*VirtualDispatch*" --job short`
- Workload: 20,000 entities across 4 enemy archetypes (`Melee`, `Ranged`, `Tank`, `Swarm`)

## Results

| Method | Mean | StdDev | Ratio | Speedup | Allocated |
|---|---:|---:|---:|---:|---:|
| `ShuffledVirtualDispatch` | 102.75 us | 15.344 us | 1.00 | 1.00x | 0 B |
| `ContiguousEnumSwitch` | 77.51 us | 5.728 us | 0.77 | 1.33x | 0 B |
| `HomogeneousGenericStructBatches` | **52.67 us** | **0.457 us** | **0.52** | **1.95x** | 0 B |

## Key Takeaways
- Replacing scattered `EnemyBase[]` reference chasing with contiguous `EnemyData[]` structs + `switch` improves cache locality (**1.33x** faster, `77.51 us` vs `102.75 us`).
- Grouping entities by archetype into homogeneous `Span<EnemyData>` batches dispatched via `where TBehavior : struct, IEnemyBehavior` lets RyuJIT devirtualize and inline the `Step()` call directly into each loop, cutting mean time to **52.67 us** (**1.95x** faster) with minimal variance (`0.457 us` StdDev).
