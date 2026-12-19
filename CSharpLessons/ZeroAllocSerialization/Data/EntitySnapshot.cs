using System.Runtime.InteropServices;

namespace CSharpLessons.ZeroAllocSerialization.Data;

/// <summary>
/// Packed 28-byte blittable entity snapshot with zero implicit padding.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public readonly record struct EntitySnapshot(
    int EntityId,
    float PosX,
    float PosY,
    float PosZ,
    float VelocityY,
    int Health,
    uint Flags);
