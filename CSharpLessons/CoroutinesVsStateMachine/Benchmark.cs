using BenchmarkDotNet.Attributes;
using CSharpLessons.CoroutinesVsStateMachine.Data;

namespace CSharpLessons.CoroutinesVsStateMachine;

[MemoryDiagnoser]
public class Benchmark
{
    private const int Count = 5_000;
    private const int Ticks = 60;
    private const float Dt = 1f / 60f;

    [Benchmark(Baseline = true)]
    public float CoroutinesCreateAndStep()
    {
        var coroutines = CoroutineSequenceRunner.CreateBatch(Count);
        float sum = 0f;
        for (int t = 0; t < Ticks; t++)
            sum = CoroutineSequenceRunner.StepAll(coroutines, Dt);
        return sum;
    }

    [Benchmark]
    public float StructStateMachineCreateAndStep()
    {
        var states = StructSequenceRunner.CreateBatch(Count);
        float sum = 0f;
        for (int t = 0; t < Ticks; t++)
            sum = StructSequenceRunner.StepAll(states, Dt);
        return sum;
    }
}
