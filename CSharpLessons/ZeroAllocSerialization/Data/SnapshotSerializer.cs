using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace CSharpLessons.ZeroAllocSerialization.Data;

/// <summary>
/// Compares <see cref="JsonSerializer"/> heap-allocating UTF-8 serialization against
/// zero-allocation <see cref="BinaryPrimitives"/> and <see cref="MemoryMarshal.AsBytes"/> paths.
/// </summary>
public static class SnapshotSerializer
{
    public const int HeaderBytes = sizeof(int);
    public const int RecordBytes = 28;

    public static int GetRequiredBytes(int count) => HeaderBytes + (count * RecordBytes);

    public static byte[] SerializeJson(EntitySnapshot[] snapshots) =>
        JsonSerializer.SerializeToUtf8Bytes(snapshots);

    public static EntitySnapshot[]? DeserializeJson(ReadOnlySpan<byte> utf8Json) =>
        JsonSerializer.Deserialize<EntitySnapshot[]>(utf8Json);

    public static bool TryWriteBinaryPrimitives(
        ReadOnlySpan<EntitySnapshot> snapshots,
        Span<byte> destination,
        out int bytesWritten)
    {
        int required = GetRequiredBytes(snapshots.Length);
        if (destination.Length < required)
        {
            bytesWritten = 0;
            return false;
        }

        BinaryPrimitives.WriteInt32LittleEndian(destination, snapshots.Length);
        int offset = HeaderBytes;

        for (int i = 0; i < snapshots.Length; i++)
        {
            ref readonly EntitySnapshot s = ref snapshots[i];
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(offset, 4), s.EntityId);
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(offset + 4, 4), s.PosX);
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(offset + 8, 4), s.PosY);
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(offset + 12, 4), s.PosZ);
            BinaryPrimitives.WriteSingleLittleEndian(destination.Slice(offset + 16, 4), s.VelocityY);
            BinaryPrimitives.WriteInt32LittleEndian(destination.Slice(offset + 20, 4), s.Health);
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(offset + 24, 4), s.Flags);
            offset += RecordBytes;
        }

        bytesWritten = required;
        return true;
    }

    public static bool TryReadBinaryPrimitives(
        ReadOnlySpan<byte> source,
        Span<EntitySnapshot> destination,
        out int count)
    {
        count = 0;
        if (source.Length < HeaderBytes)
        {
            return false;
        }

        int recordCount = BinaryPrimitives.ReadInt32LittleEndian(source);
        if (recordCount < 0 ||
            destination.Length < recordCount ||
            source.Length < GetRequiredBytes(recordCount))
        {
            return false;
        }

        int offset = HeaderBytes;
        for (int i = 0; i < recordCount; i++)
        {
            destination[i] = new EntitySnapshot(
                EntityId: BinaryPrimitives.ReadInt32LittleEndian(source.Slice(offset, 4)),
                PosX: BinaryPrimitives.ReadSingleLittleEndian(source.Slice(offset + 4, 4)),
                PosY: BinaryPrimitives.ReadSingleLittleEndian(source.Slice(offset + 8, 4)),
                PosZ: BinaryPrimitives.ReadSingleLittleEndian(source.Slice(offset + 12, 4)),
                VelocityY: BinaryPrimitives.ReadSingleLittleEndian(source.Slice(offset + 16, 4)),
                Health: BinaryPrimitives.ReadInt32LittleEndian(source.Slice(offset + 20, 4)),
                Flags: BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(offset + 24, 4)));
            offset += RecordBytes;
        }

        count = recordCount;
        return true;
    }

    public static bool TryWriteMemoryMarshal(
        ReadOnlySpan<EntitySnapshot> snapshots,
        Span<byte> destination,
        out int bytesWritten)
    {
        int required = GetRequiredBytes(snapshots.Length);
        if (destination.Length < required)
        {
            bytesWritten = 0;
            return false;
        }

        BinaryPrimitives.WriteInt32LittleEndian(destination, snapshots.Length);
        MemoryMarshal.AsBytes(snapshots).CopyTo(destination.Slice(HeaderBytes));
        bytesWritten = required;
        return true;
    }

    public static bool TryReadMemoryMarshal(
        ReadOnlySpan<byte> source,
        Span<EntitySnapshot> destination,
        out int count)
    {
        count = 0;
        if (source.Length < HeaderBytes)
        {
            return false;
        }

        int recordCount = BinaryPrimitives.ReadInt32LittleEndian(source);
        if (recordCount < 0 ||
            destination.Length < recordCount ||
            source.Length < GetRequiredBytes(recordCount))
        {
            return false;
        }

        int payloadBytes = recordCount * RecordBytes;
        source.Slice(HeaderBytes, payloadBytes).CopyTo(MemoryMarshal.AsBytes(destination.Slice(0, recordCount)));
        count = recordCount;
        return true;
    }
}
