using BenchmarkDotNet.Attributes;
using CSharpLessons.ArrayPool.Data;

namespace CSharpLessons.ArrayPool;

[MemoryDiagnoser]
public class Benchmark
{
    private const int QueryCount = 1_000;
    private const int GridWidth = 64;
    private const int GridHeight = 64;

    private NavigationGrid _grid = null!;
    private int[] _starts = null!;
    private int[] _goals = null!;

    [GlobalSetup]
    public void Setup()
    {
        _grid = NavigationGrid.CreateDeterministicMaze(GridWidth, GridHeight);
        _starts = new int[QueryCount];
        _goals = new int[QueryCount];

        for (int i = 0; i < QueryCount; i++)
        {
            _starts[i] = (i * 17) % _grid.CellCount;
            _goals[i] = ((i * 73) + 511) % _grid.CellCount;
        }
    }

    [Benchmark(Baseline = true)]
    public long PathfindNaiveAllocations()
    {
        long totalSteps = 0;
        for (int i = 0; i < QueryCount; i++)
        {
            totalSteps += GridPathfinder.FindShortestPathNaive(_grid, _starts[i], _goals[i]);
        }
        return totalSteps;
    }

    [Benchmark]
    public long PathfindArrayPoolShared()
    {
        long totalSteps = 0;
        for (int i = 0; i < QueryCount; i++)
        {
            totalSteps += GridPathfinder.FindShortestPathPooled(_grid, _starts[i], _goals[i]);
        }
        return totalSteps;
    }
}
