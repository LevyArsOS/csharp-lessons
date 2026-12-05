# Zero-Allocation Binary Serialization with `Span<byte>` in C#

## Table of Contents

- [Introduction](#introduction)
- [What Actually Happens Under the Hood?](#what-actually-happens-under-the-hood)
- [Step-by-Step Code Walkthrough](#step-by-step-code-walkthrough)
  - [1. `JsonSerializer` (Heap-Allocating Baseline)](#1-jsonserializer-heap-allocating-baseline)
  - [2. `BinaryPrimitives` over `Span<byte>` (Endian-Explicit)](#2-binaryprimitives-over-spanbyte-endian-explicit)
  - [3. `MemoryMarshal.AsBytes` (Blittable Block Copy)](#3-memorymarshalasbytes-blittable-block-copy)
- [Benchmark Results](#benchmark-results)
- [Common Pitfalls & When NOT to Use This](#common-pitfalls--when-not-to-use-this)
- [How to Diagnose Serialization GC Pressure](#how-to-diagnose-serialization-gc-pressure)
- [Summary Comparison](#summary-comparison)

---

## Introduction

Multiplayer snapshot replication and replay systems serialize thousands of entity states every tick. Using `JsonSerializer.SerializeToUtf8Bytes` allocates UTF-8 byte arrays, parses field names, and creates new `EntitySnapshot[]` arrays on decode (`3.10 MB` per 10,000-entity tick).

Writing directly into a reusable `Span<byte>` using **`BinaryPrimitives`** (explicit little-endian) or **`MemoryMarshal.AsBytes`** (raw blittable bulk copy) eliminates **100% of heap allocations (`0 B`)** and runs **200x to 846x faster**.

---

## What Actually Happens Under the Hood?

1. **JSON UTF-8 Serialization:** Converts `float` and `int` fields to variable-length ASCII text with property keys, allocating `3,101,148 B` and triggering Gen0/Gen1/Gen2 GC sweeps.
2. **`BinaryPrimitives`:** Reads/writes each field at exact byte offsets into a `Span<byte>` using CPU endian-swap/move intrinsics with zero allocations.
3. **`MemoryMarshal.AsBytes`:** Reinterprets a contiguous `ReadOnlySpan<EntitySnapshot>` (28 bytes packed via `[StructLayout(LayoutKind.Sequential, Pack = 1)]`) as `ReadOnlySpan<byte>` and copies the entire block in one `Buffer.MemoryCopy` / SIMD `memcpy`.

```mermaid
flowchart LR
    subgraph JSON["Naive: JsonSerializer (13.89 ms, 3.10 MB)"]
        J1["EntitySnapshot[]"] --> J2["UTF-8 text + reflection metadata"]
        J2 --> J3["Gen0/1/2 GC allocations"]
    end

    subgraph Binary["Optimized: Span<byte> (0 B allocated)"]
        B1["4 B count + 28 B records"] --> B2["BinaryPrimitives (69.17 us, portable LE)"]
        B1 --> B3["MemoryMarshal.AsBytes (16.40 us, bulk memcpy)"]
    end
```

---

## Step-by-Step Code Walkthrough

### 1. `JsonSerializer` (Heap-Allocating Baseline)

In [SnapshotSerializer.cs](../Data/SnapshotSerializer.cs), `SerializeJson` and `DeserializeJson` allocate both the serialized `byte[]` and the decoded `EntitySnapshot[]`.

### 2. `BinaryPrimitives` over `Span<byte>` (Endian-Explicit)

`TryWriteBinaryPrimitives` checks `destination.Length >= GetRequiredBytes(snapshots.Length)` and writes each field explicitly with `BinaryPrimitives.WriteInt32LittleEndian` and `WriteSingleLittleEndian`, returning `false` cleanly if truncated.

### 3. `MemoryMarshal.AsBytes` (Blittable Block Copy)

With `[StructLayout(LayoutKind.Sequential, Pack = 1)]` on [EntitySnapshot.cs](../Data/EntitySnapshot.cs), `TryWriteMemoryMarshal` copies the entire span in one call:

```csharp
BinaryPrimitives.WriteInt32LittleEndian(destination, snapshots.Length);
MemoryMarshal.AsBytes(snapshots).CopyTo(destination.Slice(HeaderBytes));
```

---

## Benchmark Results

Measured with BenchmarkDotNet on .NET 9.0.22 (`--filter "*ZeroAllocSerialization*" --job short`) for 10,000 `EntitySnapshot` records:

| Method | Mean | Speedup | Gen0 / Gen1 / Gen2 | Allocated |
|---|---:|---:|---:|---:|
| `JsonRoundTrip` | 13,887.27 us | 1.00x | 531 / 469 / 469 | 3,101,148 B |
| `BinaryPrimitivesSpanRoundTrip` | 69.17 us | 200.77x | 0 / 0 / 0 | **0 B** |
| `MemoryMarshalSpanRoundTrip` | **16.40 us** | **846.68x** | 0 / 0 / 0 | **0 B** |

---

## Common Pitfalls & When NOT to Use This

- **Endianness with `MemoryMarshal.AsBytes`:** Raw memory copy assumes matching host endianness (little-endian on x86/ARM64). Use `BinaryPrimitives` when targeting big-endian hardware.
- **Struct padding & `LayoutKind.Auto`:** Without `[StructLayout(LayoutKind.Sequential, Pack = 1)]`, the CLR may reorder or pad fields, leaking uninitialized padding bytes or breaking wire compatibility.
- **Versioning & untrusted inputs:** Always validate `recordCount >= 0` and `source.Length >= GetRequiredBytes(recordCount)` before slicing.

---

## How to Diagnose Serialization GC Pressure

1. **Check `[MemoryDiagnoser]`** for `Gen0`/`Gen1`/`Gen2` counts during snapshot encode/decode.
2. **Use `GC.GetAllocatedBytesForCurrentThread()` in tests** to assert `0 B` on binary `Span<byte>` paths.

---

## Summary Comparison

| Criterion | `JsonSerializer` | `BinaryPrimitives` (`Span<byte>`) | `MemoryMarshal.AsBytes` |
|---|---|---|---|
| Heap allocated (10k records) | 3,101,148 B | **0 B** | **0 B** |
| Round-trip mean time | 13,887.27 us | 69.17 us (**200.77x**) | **16.40 us (846.68x)** |
| Endianness safety | Text (UTF-8) | **Explicit little-endian** | Host-endian |
| Unmanaged / blittable required | No | No | **Yes (`Pack = 1`)** |
