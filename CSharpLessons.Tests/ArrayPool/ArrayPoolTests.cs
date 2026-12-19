using CSharpLessons.ArrayPool.Data;
using Xunit;

namespace CSharpLessons.Tests.ArrayPool;

public sealed class ArrayPoolTests
{
    [Fact]
    public void NaiveAndPooledReturnIdenticalShortestPathsOnOpenAndMazeGrids()
    {
        var open = new NavigationGrid(16, 16);
        Assert.Equal(30, GridPathfinder.FindShortestPathNaive(open, 0, open.CellCount - 1));
        Assert.Equal(30, GridPathfinder.FindShortestPathPooled(open, 0, open.CellCount - 1));

        var maze = NavigationGrid.CreateDeterministicMaze(32, 32);
        for (int i = 0; i < 50; i++)
        {
            int start = (i * 19) % maze.CellCount;
            int goal = ((i * 53) + 127) % maze.CellCount;
            int expected = GridPathfinder.FindShortestPathNaive(maze, start, goal);
            int actual = GridPathfinder.FindShortestPathPooled(maze, start, goal);
            Assert.Equal(expected, actual);
        }
    }

    [Fact]
    public void WarmedUpPooledSearchesAllocateZeroBytesAcross1000Queries()
    {
        var grid = NavigationGrid.CreateDeterministicMaze(64, 64);

        // Warm up ArrayPool buckets and TieredCompilation across 40 iterations.
        for (int w = 0; w < 40; w++)
        {
            _ = GridPathfinder.FindShortestPathPooled(grid, 0, grid.CellCount - 1);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        long pooledSum = 0;
        for (int i = 0; i < 1_000; i++)
        {
            int start = (i * 17) % grid.CellCount;
            int goal = ((i * 73) + 511) % grid.CellCount;
            pooledSum += GridPathfinder.FindShortestPathPooled(grid, start, goal);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        long naiveSum = 0;
        for (int i = 0; i < 1_000; i++)
        {
            int start = (i * 17) % grid.CellCount;
            int goal = ((i * 73) + 511) % grid.CellCount;
            naiveSum += GridPathfinder.FindShortestPathNaive(grid, start, goal);
        }

        Assert.Equal(0L, allocated);
        Assert.Equal(naiveSum, pooledSum);
    }

    [Fact]
    public void EdgeCasesAndUnreachableTargetsAreHandledCleanly()
    {
        var grid = new NavigationGrid(8, 8);
        Assert.Equal(0, GridPathfinder.FindShortestPathPooled(grid, 5, 5));

        // Wall off column 3 completely.
        for (int y = 0; y < 8; y++)
        {
            grid.Blocked[grid.ToIndex(3, y)] = 1;
        }
        Assert.Equal(-1, GridPathfinder.FindShortestPathPooled(grid, 0, 7));
        Assert.Equal(-1, GridPathfinder.FindShortestPathNaive(grid, 0, 7));

        // Out-of-range and blocked start/goal.
        Assert.Equal(-1, GridPathfinder.FindShortestPathPooled(grid, -1, 7));
        Assert.Equal(-1, GridPathfinder.FindShortestPathPooled(grid, 0, 999));
        Assert.Equal(-1, GridPathfinder.FindShortestPathPooled(grid, grid.ToIndex(3, 0), 7));
    }
}
