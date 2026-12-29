using System;
using System.Runtime.CompilerServices;

namespace CSharpLessons.RefStructsAndRefReturns.Data;

public sealed class TransformBuffer
{
    private readonly MutableTransform64[] _mutable;
    private readonly ReadonlyTransform64[] _readonly;

    public TransformBuffer(int count)
    {
        _mutable = new MutableTransform64[count];
        _readonly = new ReadonlyTransform64[count];
        for (int i = 0; i < count; i++)
        {
            float seed = i * 0.25f;
            _mutable[i] = new MutableTransform64(seed);
            _readonly[i] = new ReadonlyTransform64(seed);
        }
    }

    public int Length => _mutable.Length;
    public MutableTransform64 GetByValue(int index) => _mutable[index];
    public ref MutableTransform64 GetRef(int index) => ref _mutable[index];
    public ref readonly ReadonlyTransform64 GetReadonlyRef(int index) => ref _readonly[index];
    public TransformSpanView AsReadonlyView() => new(_readonly);
}

public static class TransformProcessors
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float EvalByValue(MutableTransform64 t) => t.TraceAndTranslationSum();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float EvalInMutable(in MutableTransform64 t) => t.TraceAndTranslationSum();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static float EvalInReadonly(in ReadonlyTransform64 t) => t.TraceAndTranslationSum();

    public static double SumPassByValue(TransformBuffer buffer)
    {
        double total = 0;
        for (int i = 0; i < buffer.Length; i++)
            total += EvalByValue(buffer.GetByValue(i));
        return total;
    }

    public static double SumInMutableDefensiveCopy(TransformBuffer buffer)
    {
        double total = 0;
        for (int i = 0; i < buffer.Length; i++)
            total += EvalInMutable(in buffer.GetRef(i));
        return total;
    }

    public static double SumInReadonlyRefView(TransformBuffer buffer)
    {
        TransformSpanView view = buffer.AsReadonlyView();
        double total = 0;
        for (int i = 0; i < view.Length; i++)
            total += EvalInReadonly(in view[i]);
        return total;
    }

    public static void TranslateInPlace(TransformBuffer buffer, float dx, float dy, float dz)
    {
        for (int i = 0; i < buffer.Length; i++)
        {
            ref MutableTransform64 t = ref buffer.GetRef(i);
            t.M03 += dx;
            t.M13 += dy;
            t.M23 += dz;
        }
    }
}
