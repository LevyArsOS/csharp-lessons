using BenchmarkDotNet.Attributes;
using CSharpLessons.RefStructsAndRefReturns.Data;

namespace CSharpLessons.RefStructsAndRefReturns;

[MemoryDiagnoser]
public class Benchmark
{
    private const int Count = 50_000;
    private TransformBuffer _buffer = null!;

    [GlobalSetup]
    public void Setup()
    {
        _buffer = new TransformBuffer(Count);
    }

    [Benchmark(Baseline = true)]
    public double PassByValue64B() => TransformProcessors.SumPassByValue(_buffer);

    [Benchmark]
    public double InMutableDefensiveCopy64B() => TransformProcessors.SumInMutableDefensiveCopy(_buffer);

    [Benchmark]
    public double InReadonlyRefView() => TransformProcessors.SumInReadonlyRefView(_buffer);
}
