using CSharpLessons.ParallelLoops.Data;
using Xunit;

namespace CSharpLessons.Tests.ParallelLoops;

public sealed class ParallelLoopsTests
{
    private static PhysicsBody[] CreateFixture(int count)
    {
        var arr = new PhysicsBody[count];
        for (int i = 0; i < count; i++)
        {
            arr[i] = new PhysicsBody(
                x: (i % 100) - 50f,
                y: (i % 60) - 30f,
                z: (i % 40) - 20f,
                vx: (i % 9) + 1f,
                vy: (i % 7) - 3f,
                vz: (i % 5) + 0.5f,
                drag: 0.99f,
                isActive: (i % 8 != 0) ? 1 : 0);
        }
        return arr;
    }

    [Fact]
    public void AllThreeExecutionModesProduceBitwiseIdenticalStatesAndCounts()
    {
        const int count = 200_000;
        const float dt = 0.016f;

        PhysicsBody[] single = CreateFixture(count);
        var falseSharing = (PhysicsBody[])single.Clone();
        var partitioned = (PhysicsBody[])single.Clone();
        var sharedCounts = new int[Environment.ProcessorCount];

        int cSingle = ParallelSimulation.UpdateSingleThreaded(single, dt);
        int cFalse = ParallelSimulation.UpdateParallelFalseSharing(falseSharing, sharedCounts, dt);
        int cPart = ParallelSimulation.UpdateParallelRangePartitioned(partitioned, dt);

        Assert.Equal(cSingle, cFalse);
        Assert.Equal(cSingle, cPart);

        for (int i = 0; i < count; i++)
        {
            Assert.Equal(single[i], falseSharing[i]);
            Assert.Equal(single[i], partitioned[i]);
        }
    }

    [Theory]
    [InlineData(0, 8192)]
    [InlineData(1, 8192)]
    [InlineData(1009, 1)]
    [InlineData(1009, 256)]
    public void EdgeCasesEmptyAndNonDivisibleLengthsMatchSingleThreaded(int count, int chunkSize)
    {
        const float dt = 0.016f;
        PhysicsBody[] single = CreateFixture(count);
        var partitioned = (PhysicsBody[])single.Clone();

        int expected = ParallelSimulation.UpdateSingleThreaded(single, dt);
        int actual = ParallelSimulation.UpdateParallelRangePartitioned(partitioned, dt, chunkSize);

        Assert.Equal(expected, actual);
        for (int i = 0; i < count; i++)
        {
            Assert.Equal(single[i], partitioned[i]);
        }
    }

    [Fact]
    public void InvalidChunkSizeThrowsArgumentOutOfRangeException()
    {
        var bodies = CreateFixture(10);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ParallelSimulation.UpdateParallelRangePartitioned(bodies, 0.016f, chunkSize: 0));
    }
}
