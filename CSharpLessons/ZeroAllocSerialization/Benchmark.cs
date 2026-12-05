using BenchmarkDotNet.Attributes;
using CSharpLessons.ZeroAllocSerialization.Data;

namespace CSharpLessons.ZeroAllocSerialization;

[MemoryDiagnoser]
public class Benchmark
{
    private const int SnapshotCount = 10_000;

    private EntitySnapshot[] _input = null!;
    private EntitySnapshot[] _decodeBuffer = null!;
    private byte[] _wireBuffer = null!;

    [GlobalSetup]
    public void Setup()
    {
        _input = new EntitySnapshot[SnapshotCount];
        _decodeBuffer = new EntitySnapshot[SnapshotCount];
        _wireBuffer = new byte[SnapshotSerializer.GetRequiredBytes(SnapshotCount)];

        for (int i = 0; i < SnapshotCount; i++)
        {
            _input[i] = new EntitySnapshot(
                EntityId: i + 1,
                PosX: (i % 256) * 0.5f,
                PosY: (i % 128) * 0.25f,
                PosZ: (i % 64) * 0.125f,
                VelocityY: -1.25f,
                Health: 100 + (i % 500),
                Flags: (uint)(i & 15));
        }
    }

    [Benchmark(Baseline = true)]
    public int JsonRoundTrip()
    {
        byte[] json = SnapshotSerializer.SerializeJson(_input);
        EntitySnapshot[]? decoded = SnapshotSerializer.DeserializeJson(json);
        return decoded is { Length: > 0 } ? decoded[0].Health + decoded[^1].EntityId : 0;
    }

    [Benchmark]
    public int BinaryPrimitivesSpanRoundTrip()
    {
        SnapshotSerializer.TryWriteBinaryPrimitives(_input, _wireBuffer, out int written);
        SnapshotSerializer.TryReadBinaryPrimitives(_wireBuffer.AsSpan(0, written), _decodeBuffer, out int count);
        return count > 0 ? _decodeBuffer[0].Health + _decodeBuffer[count - 1].EntityId : 0;
    }

    [Benchmark]
    public int MemoryMarshalSpanRoundTrip()
    {
        SnapshotSerializer.TryWriteMemoryMarshal(_input, _wireBuffer, out int written);
        SnapshotSerializer.TryReadMemoryMarshal(_wireBuffer.AsSpan(0, written), _decodeBuffer, out int count);
        return count > 0 ? _decodeBuffer[0].Health + _decodeBuffer[count - 1].EntityId : 0;
    }
}
