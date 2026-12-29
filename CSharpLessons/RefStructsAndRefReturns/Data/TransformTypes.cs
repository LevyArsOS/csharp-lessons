using System;
using System.Runtime.InteropServices;

namespace CSharpLessons.RefStructsAndRefReturns.Data;

[StructLayout(LayoutKind.Sequential)]
public struct MutableTransform64
{
    public float M00, M01, M02, M03;
    public float M10, M11, M12, M13;
    public float M20, M21, M22, M23;
    public float M30, M31, M32, M33;

    public MutableTransform64(float seed)
    {
        M00 = 1f; M01 = seed * 0.01f; M02 = 0f; M03 = seed;
        M10 = 0f; M11 = 1f; M12 = seed * 0.02f; M13 = seed * 0.5f;
        M20 = seed * 0.03f; M21 = 0f; M22 = 1f; M23 = seed * 0.25f;
        M30 = 0f; M31 = 0f; M32 = 0f; M33 = 1f;
    }

    // Intentionally NOT marked readonly: calling on `in MutableTransform64` emits a 64-byte defensive copy.
    public float TraceAndTranslationSum() => M00 + M11 + M22 + M33 + M03 + M13 + M23;
}

[StructLayout(LayoutKind.Sequential)]
public readonly struct ReadonlyTransform64
{
    public readonly float M00, M01, M02, M03;
    public readonly float M10, M11, M12, M13;
    public readonly float M20, M21, M22, M23;
    public readonly float M30, M31, M32, M33;

    public ReadonlyTransform64(float seed)
    {
        M00 = 1f; M01 = seed * 0.01f; M02 = 0f; M03 = seed;
        M10 = 0f; M11 = 1f; M12 = seed * 0.02f; M13 = seed * 0.5f;
        M20 = seed * 0.03f; M21 = 0f; M22 = 1f; M23 = seed * 0.25f;
        M30 = 0f; M31 = 0f; M32 = 0f; M33 = 1f;
    }

    public float TraceAndTranslationSum() => M00 + M11 + M22 + M33 + M03 + M13 + M23;
}

public readonly ref struct TransformSpanView
{
    private readonly ReadOnlySpan<ReadonlyTransform64> _span;

    public TransformSpanView(ReadOnlySpan<ReadonlyTransform64> span)
    {
        _span = span;
    }

    public int Length => _span.Length;
    public ref readonly ReadonlyTransform64 this[int index] => ref _span[index];
}
