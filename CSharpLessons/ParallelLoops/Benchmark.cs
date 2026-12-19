using BenchmarkDotNet.Attributes;
using CSharpLessons.ParallelLoops.Data;

namespace CSharpLessons.ParallelLoops;

[MemoryDiagnoser]
public class Benchmark
{
    private const int BodyCount = 200_000;
    private const float DeltaTime = 0.016f;

    private PhysicsBody[] _initial = null!;
    private PhysicsBody[] _bodies = null!;
    private int[] _sharedCounts = null!;

    [GlobalSetup]
    public void Setup()
    {
        _initial = new PhysicsBody[BodyCount];
        _bodies = new PhysicsBody[BodyCount];
        _sharedCounts = new int[Environment.ProcessorCount];

        for (int i = 0; i < BodyCount; i++)
        {
            _initial[i] = new PhysicsBody(
                x: (i % 120) - 60f,
                y: (i % 80) - 40f,
                z: (i % 40) - 20f,
                vx: (i % 11) + 1.0f,
                vy: (i % 7) - 3.0f,
                vz: (i % 5) + 0.5f,
                drag: 0.995f,
                isActive: (i % 10 != 0) ? 1 : 0);
        }
    }

    [IterationSetup]
    public void ResetBodies()
    {
        Array.Copy(_initial, _bodies, BodyCount);
    }

    [Benchmark(Baseline = true)]
    public int UpdateSingleThreaded()
    {
        return ParallelSimulation.UpdateSingleThreaded(_bodies, DeltaTime);
    }

    [Benchmark]
    public int UpdateParallelFalseSharing()
    {
        return ParallelSimulation.UpdateParallelFalseSharing(_bodies, _sharedCounts, DeltaTime);
    }

    [Benchmark]
    public int UpdateParallelRangePartitioned()
    {
        return ParallelSimulation.UpdateParallelRangePartitioned(_bodies, DeltaTime);
    }
}
