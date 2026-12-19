using System.Buffers.Binary;
using CSharpLessons.ZeroAllocSerialization.Data;
using Xunit;

namespace CSharpLessons.Tests.ZeroAllocSerialization;

public sealed class ZeroAllocSerializationTests
{
    private static EntitySnapshot[] CreateFixture(int count)
    {
        var arr = new EntitySnapshot[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new EntitySnapshot(
                EntityId: i + 1,
                PosX: (i % 200) * 0.5f,
                PosY: (i % 100) * 0.25f,
                PosZ: (i % 50) * 0.125f,
                VelocityY: -2.5f,
                Health: 100 + (i % 400),
                Flags: (uint)(i & 0xFF));
        }
        return arr;
    }

    [Fact]
    public void AllSerializersRoundTrip10000SnapshotsIdenticallyWithZeroBinaryAllocations()
    {
        const int count = 10_000;
        EntitySnapshot[] input = CreateFixture(count);
        var wire = new byte[SnapshotSerializer.GetRequiredBytes(count)];
        var bpOut = new EntitySnapshot[count];
        var mmOut = new EntitySnapshot[count];

        byte[] jsonBytes = SnapshotSerializer.SerializeJson(input);
        EntitySnapshot[]? jsonOut = SnapshotSerializer.DeserializeJson(jsonBytes);
        Assert.NotNull(jsonOut);
        Assert.Equal(count, jsonOut.Length);

        // Warmup JIT & TieredCompilation before measuring allocations.
        for (int w = 0; w < 40; w++)
        {
            SnapshotSerializer.TryWriteBinaryPrimitives(input.AsSpan(0, 4), wire, out int _);
            SnapshotSerializer.TryReadBinaryPrimitives(wire, bpOut, out int _);
            SnapshotSerializer.TryWriteMemoryMarshal(input.AsSpan(0, 4), wire, out int _);
            SnapshotSerializer.TryReadMemoryMarshal(wire, mmOut, out int _);
        }

        long beforeBp = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(SnapshotSerializer.TryWriteBinaryPrimitives(input, wire, out int bpWritten));
        Assert.True(SnapshotSerializer.TryReadBinaryPrimitives(wire.AsSpan(0, bpWritten), bpOut, out int bpCount));
        long allocBp = GC.GetAllocatedBytesForCurrentThread() - beforeBp;

        long beforeMm = GC.GetAllocatedBytesForCurrentThread();
        Assert.True(SnapshotSerializer.TryWriteMemoryMarshal(input, wire, out int mmWritten));
        Assert.True(SnapshotSerializer.TryReadMemoryMarshal(wire.AsSpan(0, mmWritten), mmOut, out int mmCount));
        long allocMm = GC.GetAllocatedBytesForCurrentThread() - beforeMm;

        Assert.Equal(0L, allocBp);
        Assert.Equal(0L, allocMm);
        Assert.Equal(count, bpCount);
        Assert.Equal(count, mmCount);
        Assert.Equal(bpWritten, mmWritten);

        for (int i = 0; i < count; i++)
        {
            Assert.Equal(input[i], jsonOut[i]);
            Assert.Equal(input[i], bpOut[i]);
            Assert.Equal(input[i], mmOut[i]);
        }
    }

    [Fact]
    public void FaultInjectionRejectsUndersizedTruncatedAndCorruptedBuffers()
    {
        EntitySnapshot[] input = CreateFixture(2);
        var wire = new byte[SnapshotSerializer.GetRequiredBytes(2)];
        Assert.True(SnapshotSerializer.TryWriteBinaryPrimitives(input, wire, out int written));

        var tiny = new byte[10];
        Assert.False(SnapshotSerializer.TryWriteBinaryPrimitives(input, tiny, out int bpBytes));
        Assert.Equal(0, bpBytes);
        Assert.False(SnapshotSerializer.TryWriteMemoryMarshal(input, tiny, out int mmBytes));
        Assert.Equal(0, mmBytes);

        var outBuf = new EntitySnapshot[2];
        Assert.False(SnapshotSerializer.TryReadBinaryPrimitives(wire.AsSpan(0, 2), outBuf, out _));
        Assert.False(SnapshotSerializer.TryReadBinaryPrimitives(wire.AsSpan(0, written - 4), outBuf, out _));
        Assert.False(SnapshotSerializer.TryReadMemoryMarshal(wire.AsSpan(0, written - 4), outBuf, out _));

        // Negative / corrupted header count.
        var badHeader = (byte[])wire.Clone();
        BinaryPrimitives.WriteInt32LittleEndian(badHeader, -5);
        Assert.False(SnapshotSerializer.TryReadBinaryPrimitives(badHeader, outBuf, out _));
        Assert.False(SnapshotSerializer.TryReadMemoryMarshal(badHeader, outBuf, out _));
    }
}
