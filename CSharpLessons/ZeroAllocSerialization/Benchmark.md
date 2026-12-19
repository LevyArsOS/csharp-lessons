# ZeroAllocSerialization Benchmark

## Environment
- Runtime: .NET 9.0.22 (X64 RyuJIT x86-64-v3), Linux Ubuntu 24.04.4 LTS, AMD Ryzen 7 5800X
- Command: `dotnet run --project CSharpLessons -c Release -- --filter "*ZeroAllocSerialization*" --job short`
- Workload: 10,000 `EntitySnapshot` records (28 bytes packed each) round-trip serialize + deserialize

## Results

| Method | Mean | StdDev | Speedup | Gen0 / Gen1 / Gen2 | Allocated |
|---|---:|---:|---:|---:|---:|
| `JsonRoundTrip` | 13,887.27 us | 544.525 us | 1.00x | 531 / 469 / 469 | 3,101,148 B |
| `BinaryPrimitivesSpanRoundTrip` | 69.17 us | 4.888 us | 200.77x | 0 / 0 / 0 | **0 B** |
| `MemoryMarshalSpanRoundTrip` | **16.40 us** | **1.508 us** | **846.68x** | 0 / 0 / 0 | **0 B** |

## Key Takeaways
- `JsonSerializer.SerializeToUtf8Bytes` + `Deserialize` allocates **3,101,148 B** (~3.10 MB) per 10,000-snapshot tick and triggers Gen0/Gen1/Gen2 garbage collections (`13.89 ms`).
- Portable little-endian `BinaryPrimitives` over a reusable `Span<byte>` runs **200.77x faster** (`69.17 us`) with **0 B** allocated.
- Blittable `MemoryMarshal.AsBytes` bulk copy runs **846.68x faster** (`16.40 us`) with **0 B** allocated when wire endianness matches the host.
