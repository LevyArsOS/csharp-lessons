using System;
using BenchmarkDotNet.Attributes;
using CSharpLessons.SpatialHash.Data;

namespace CSharpLessons.SpatialHash;

[MemoryDiagnoser]
public class Benchmark
{
    private const int BodyCount = 5_000;
    private const float WorldSize = 1000f;
    private const float CellSize = 20f;
    private CircleBody[] _bodies = Array.Empty<CircleBody>();
    private UniformSpatialGrid _grid = null!;

    [GlobalSetup]
    public void Setup()
    {
        var rng = new Random(42);
        _bodies = new CircleBody[BodyCount];
        for (int i = 0; i < BodyCount; i++)
        {
            _bodies[i] = new CircleBody(
                (float)(rng.NextDouble() * WorldSize),
                (float)(rng.NextDouble() * WorldSize),
                4f + (float)(rng.NextDouble() * 5f));
        }

        int dim = (int)(WorldSize / CellSize);
        _grid = new UniformSpatialGrid(dim, dim, CellSize, BodyCount);
    }

    [Benchmark(Baseline = true)]
    public (int Count, long Checksum) BruteForce() =>
        CollisionBroadphase.CountPairsBruteForce(_bodies);

    [Benchmark]
    public (int Count, long Checksum) UniformGrid() =>
        _grid.CountPairs(_bodies);
}
