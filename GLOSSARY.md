# Glossary

Shared vocabulary of this project. Lessons, code names, commits and discussions use these terms
exactly; a concept that needs a sentence to explain gets an entry here instead.

| Term | Meaning | Not to be confused with |
|---|---|---|
| Lesson | One topic folder under `CSharpLessons/` with examples, a benchmark and a tutorial in English and Brazilian Portuguese | A single tutorial file |
| Tutorial | The explanatory text of a lesson (`Tutorial/en.md`, `Tutorial/pt-br.md`) | The benchmark report (`Benchmark.md`) |
| Benchmark | A BenchmarkDotNet class measuring the lesson's scenarios; run on demand, never in `scripts/check` | A unit test |
| Boxing | Wrapping a value type in a heap object when it is treated as `object` or a non-generic interface | Casting between value types |
| Specialized override | A struct implementing `IEquatable<T>` / `IComparable<T>` so equality and ordering avoid boxing | Overriding `Equals(object)` alone |
| Value type | A data type stored inline where declared without heap metadata overhead (e.g. `struct`) | A reference type |
| Reference type | A data type stored on the managed heap with an object header and method table pointer (e.g. `class`) | A value type |
| Inline allocation | Storing struct fields directly in stack memory or consecutively inside an array without separate heap allocations | Heap allocation with pointers |
| Object pool | A pre-allocated collection of reusable class instances acquired via `Rent()` and returned via `Return()` with deterministic state reset | Per-spawn `new` heap allocation |
| NonAlloc pattern | Filling a caller-owned pre-allocated buffer (`Clear()` + reuse) instead of allocating a new collection per frame | Returning a fresh `ToList()` per frame |
| Data locality | Arranging hot fields sequentially in memory so sequential iterations hit contiguous 64-byte CPU cache lines | Scattered heap object references |
| Cache line | The fixed 64-byte block of memory transferred between RAM and CPU caches (L1/L2/L3) on every read | A single variable or field size |
| Hardware prefetcher | CPU logic that detects sequential or constant-stride memory reads and fetches upcoming cache lines ahead of time | Software `Prefetch` instructions or GC |
| Pointer chasing | Following scattered heap references across non-contiguous memory addresses, defeating hardware prefetching | Sequential array indexing |
| SIMD (SoA) | Single Instruction, Multiple Data vector operations (`Vector<float>`) over parallel Structure-of-Arrays channels | Scalar Array-of-Structures loop |
| Span formatting (`TryFormat`) | Writing formatted text directly into a caller-supplied `Span<char>` buffer via `ISpanFormattable.TryFormat` with zero heap allocations | Allocating new `string` instances via `+` or `ToString()` |
| Closure display class | Compiler-generated heap class (`<>c__DisplayClass`) holding variables captured by an inline lambda or anonymous method | Passing explicit parameters to a cached `static` delegate |
| Sparse set | Dual-array ECS container pairing an `entityId`-indexed `_sparse` array with packed `_denseEntities` and `_denseComponents` arrays for $O(1)$ lookup, $O(1)$ swap-and-pop removal, and contiguous `Span<T>` iteration | Hash-bucketed `Dictionary<int, T>` |
| Guarded devirtualization | RyuJIT optimization that speculates a `virtual` call targets the most common concrete type via a `MethodTable` pointer check before falling back to indirect vtable dispatch | Unconditional compile-time inlining via `where T : struct` generics |
| Shared array pool (`ArrayPool<T>.Shared`) | Thread-safe power-of-two bucketed pool renting temporary `T[]` scratch buffers that are sliced via `Span<T>` and returned in `finally` | Per-query `new T[n]` heap allocation |
| Blittable struct | A sequential `struct` (`[StructLayout(LayoutKind.Sequential, Pack = 1)]`) with identical managed and native byte layout, copyable via `MemoryMarshal.AsBytes` with zero marshaling overhead | Reference-containing types or auto-layout classes serialized via `JsonSerializer` |
| False sharing | Cache-coherency ping-pong caused when multiple CPU cores write to distinct variables that share the same 64-byte cache line | A logical data race on the same variable |
| Range partitioning | Splitting an array into contiguous index slices via `Partitioner.Create(0, length, chunkSize)` so each worker owns private cache lines | Per-index `Parallel.For` work stealing |
| Uniform spatial grid | Fixed-cell 2D partition indexed via `cy * cols + cx` so broadphase queries only test $3 \times 3$ neighbor cells (`cellSize >= 2 * maxRadius`) | Unbounded $O(n^2)$ all-pairs nested loops |
| Intrusive linked grid | Storing per-cell entity chains inside pre-allocated `cellHeads[]` and `bodyNext[]` integer arrays with zero per-frame allocations | `Dictionary<(int, int), List<int>>` bucket allocations |
| Struct state machine | Value-type FSM struct (`AbilitySequenceState`) stored inline in a contiguous array and stepped via `Span<T>` with zero heap allocation per tick or reset | Compiler-generated `<Run>d__` `IEnumerator` iterator classes on the heap |
| Hot-reload state separation | Storing mutable entity state in a contiguous `AgentState[]` buffer separate from immutable `SimulationRules` and stateless `ISimulationRuleSystem` instances swapped in $O(1)$ | Re-instantiating and migrating heap-allocated OOP agent graphs on reload |
| Defensive copy | A hidden compiler-generated stack copy created when invoking a non-`readonly` member on a struct passed via `in` or stored in a `readonly` field | Explicit pass-by-value copying |

