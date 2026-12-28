using BenchmarkDotNet.Attributes;
using CSharpLessons.HotReloadDesign.Data;

namespace CSharpLessons.HotReloadDesign;

[MemoryDiagnoser]
public class Benchmark
{
    private const int Count = 20_000;
    private const float Dt = 1f / 60f;
    private static readonly SimulationRules V1 = new(2.0f, 0.05f, 0.0f);
    private static readonly SimulationRules V2 = new(3.5f, 0.10f, 1.2f);

    private StatefulWorld _stateful = null!;
    private HotReloadWorld _separated = null!;

    [GlobalSetup]
    public void Setup()
    {
        _stateful = new StatefulWorld(Count, V1);
        _separated = new HotReloadWorld(Count, V1, RulesV1System.Instance);
    }

    [Benchmark(Baseline = true)]
    public double StatefulReloadAndStep()
    {
        _stateful.ReloadToV2(V2);
        return _stateful.Step(Dt);
    }

    [Benchmark]
    public double SeparatedHotReloadAndStep()
    {
        _separated.SwapRules(V2, RulesV2System.Instance);
        return _separated.Step(Dt);
    }
}
