using System;
using CSharpLessons.SpatialHash.Data;
using Xunit;

namespace CSharpLessons.Tests.SpatialHash;

public class SpatialHashTests
{
    [Fact]
    public void UniformGridMatchesBruteForceOn5000BodiesWithZeroAllocations()
    {
        const int count = 5_000;
        const float worldSize = 1000f;
        const float cellSize = 20f;

        var rng = new Random(1234);
        var bodies = new CircleBody[count];
        for (int i = 0; i < count; i++)
        {
            bodies[i] = new CircleBody(
                (float)(rng.NextDouble() * worldSize),
                (float)(rng.NextDouble() * worldSize),
                4f + (float)(rng.NextDouble() * 5f));
        }

        int dim = (int)(worldSize / cellSize);
        var grid = new UniformSpatialGrid(dim, dim, cellSize, count);

        // Warm up JIT before allocation measurement
        var expected = CollisionBroadphase.CountPairsBruteForce(bodies);
        var warm = grid.CountPairs(bodies);
        Assert.Equal(expected, warm);

        long before = GC.GetAllocatedBytesForCurrentThread();
        var actual = grid.CountPairs(bodies);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(expected, actual);
        Assert.Equal(0L, after - before);
    }

    [Fact]
    public void UniformGridDetectsCrossCellAndOutOfBoundsOverlaps()
    {
        var bodies = new[]
        {
            new CircleBody(19.5f, 10.0f, 3.0f),  // cell (0, 0)
            new CircleBody(21.0f, 10.0f, 3.0f),  // cell (1, 0), overlaps body 0
            new CircleBody(-5.0f, -5.0f, 2.0f),  // clamped to (0, 0)
            new CircleBody(-4.0f, -5.0f, 2.0f),  // clamped to (0, 0), overlaps body 2
            new CircleBody(150.0f, 150.0f, 1.0f) // clamped to (4, 4), isolated
        };

        var grid = new UniformSpatialGrid(5, 5, 20f, bodies.Length);
        Assert.Equal(
            CollisionBroadphase.CountPairsBruteForce(bodies),
            grid.CountPairs(bodies));
    }

    [Fact]
    public void ConstructorRejectsInvalidParameters()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformSpatialGrid(0, 5, 10f, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformSpatialGrid(5, 0, 10f, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformSpatialGrid(5, 5, 0f, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UniformSpatialGrid(5, 5, 10f, -1));
    }
}
