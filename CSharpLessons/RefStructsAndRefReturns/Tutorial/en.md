# Ref Structs, `in` Parameters & `ref` Returns

> Avoid silent 64-byte struct copies and compiler-generated defensive copies in tight loops by combining `readonly struct`, `in` parameters, `ref` returns, and `ref struct` views.

## Table of Contents

- [The Hidden Cost of Large Structs](#the-hidden-cost-of-large-structs)
- [Defensive Copies Explained](#defensive-copies-explained)
- [Stack-Only `ref struct` Views & `ref` Returns](#stack-only-ref-struct-views--ref-returns)
- [Code Walkthrough](#code-walkthrough)
- [Common Pitfalls](#common-pitfalls)
- [Diagnostics & Verification](#diagnostics--verification)
- [Benchmark Summary](#benchmark-summary)
- [Key Takeaways](#key-takeaways)

## The Hidden Cost of Large Structs

A small value type (4–16 bytes) fits easily in CPU registers. Once a struct grows to a full 64-byte cache line (for example, a transform matrix with position, rotation, and scale), passing it by value copies all 64 bytes onto the callee's stack frame on every non-inlined call.

```mermaid
flowchart LR
    subgraph Value["Pass by Value (64 B copy)"]
        A1["array[i] (64 B)"] -- "copy 64 B" --> A2["callee stack copy"]
    end
    subgraph InRef["in readonly struct (8 B pointer)"]
        B1["array[i] (64 B)"] -- "pass ref (8 B)" --> B2["direct read, no copy"]
    end
```

## Defensive Copies Explained

To avoid the copy, developers often add the `in` modifier (`Sum(in MutableTransform64 item)`). However, if the struct is **not** declared `readonly`, the C# compiler cannot prove that calling an instance property or method will not mutate the struct.

To preserve `in` immutability, the compiler silently allocates a hidden local variable on the stack, copies all 64 bytes into it, and invokes the member on that **defensive copy**. Declaring the type `readonly struct` (or marking individual members `readonly`) removes those hidden copies completely.

## Stack-Only `ref struct` Views & `ref` Returns

- **`ref struct`**: A stack-only value type (like `Span<T>` or `TransformSpanView`) that can hold `Span<T>` fields directly without risking heap escape, boxing, or async state-machine capture.
- **`ref` return**: Returning `ref T` from a buffer accessor (`ref buffer.GetRef(index)`) lets callers mutate a large struct **in place** inside its backing array with zero copy-out and zero copy-back.

## Code Walkthrough

In `CSharpLessons/RefStructsAndRefReturns/Data/TransformTypes.cs`:

```csharp
public readonly struct ReadonlyTransform64
{
    public readonly float M00, M01, M02, M03;
    // ... 16 floats total (64 bytes, one cache line)
}

public readonly ref struct TransformSpanView
{
    private readonly ReadOnlySpan<ReadonlyTransform64> _items;
    public TransformSpanView(ReadOnlySpan<ReadonlyTransform64> items) => _items = items;
}
```

- `MutableTransform64`: A 64-byte mutable `struct` (`Unsafe.SizeOf == 64`). Calling non-`readonly` members through an `in` parameter can trigger a defensive copy.
- `ReadonlyTransform64`: A 64-byte `readonly struct` whose layout matches `MutableTransform64`, guaranteeing no defensive copies on `in` access.
- `TransformSpanView`: A `ref struct` wrapping `ReadOnlySpan<ReadonlyTransform64>` for safe, zero-allocation sequential processing.

In `CSharpLessons/RefStructsAndRefReturns/Data/TransformProcessors.cs`:

- `TransformBuffer`: Holds a contiguous array and exposes `ref MutableTransform64 GetRef(int index)` for in-place mutation (`TranslateInPlace`).
- `SumPassByValue`, `SumInMutableDefensiveCopy`, and `SumInReadonlyRefView`: Compare all three calling conventions across the same 50,000-element dataset.

## Common Pitfalls

1. **Adding `in` to a mutable struct without `readonly`**: You may pay both the pointer indirection **and** a hidden 64-byte defensive copy on every member call.
2. **Using `in` on tiny structs (`<= 16 B`)**: Passing an 8-byte pointer and dereferencing it is often slower than passing two `float` fields in registers.
3. **Trying to store a `ref struct` on the heap**: A `ref struct` cannot be a field of a normal `class` or `struct`, cannot be boxed, and cannot cross an `await` boundary.
4. **Assuming every `in` microbenchmark will diverge identically**: When the working set exceeds L2 cache, memory bandwidth can dominate the mean latency; inspect JIT disassembly (`--disasm`) to verify copy elimination directly.

## Diagnostics & Verification

Run the unit tests (which verify `Unsafe.SizeOf == 64`, numeric parity, `ref` return mutation, and zero heap allocations) and the BenchmarkDotNet suite:

```bash
./scripts/check
dotnet run --project CSharpLessons -c Release -- --filter "*RefStructsAndRefReturns*" --job short
dotnet run --project CSharpLessons -c Release -- --filter "*RefStructsAndRefReturns*" --job short --disasm
```

## Benchmark Summary

AMD Ryzen 7 5800X, .NET 9.0.22, BenchmarkDotNet v0.15.8 (`--job short`, 50,000 × 64 B transforms):

| Method | Mean | Error | StdDev | Ratio | Allocated |
|---|---:|---:|---:|---:|---:|
| `PassByValue64B` | 242.1 us | 90.47 us | 4.96 us | 1.00 | - |
| `InMutableDefensiveCopy64B` | 173.5 us | 89.45 us | 4.90 us | 0.72 | - |
| `InReadonlyRefView` | 173.9 us | 22.77 us | 1.25 us | 0.72 | - |

- Passing by `in` reference beats passing 64 bytes by value (`173.5 us` / `173.9 us` vs `242.1 us`, `~1.39x` faster).
- All three paths allocate `0 B` on the managed heap.
- `InReadonlyRefView` gives compile-time immunity against defensive copies and lower measurement variance (`StdDev 1.25 us` vs `4.90 us`).

## Key Takeaways

- Always mark structs passed with `in` as `readonly struct` (or mark every accessed member `readonly`).
- Use `ref` returns (`ref T`) when mutating large structs stored inside contiguous arrays.
- Use `ref struct` views to pass `Span<T>`-backed slices through hot paths with zero heap escape risk.
- Profile and check `--disasm` before adding `in` to small structs.
