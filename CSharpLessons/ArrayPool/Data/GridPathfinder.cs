using System.Buffers;

namespace CSharpLessons.ArrayPool.Data;

/// <summary>
/// Compares per-query heap array allocations against <see cref="ArrayPool{T}.Shared"/>
/// scratch buffers sliced to exact bounds via <see cref="Span{T}"/>.
/// </summary>
public static class GridPathfinder
{
    public static int FindShortestPathNaive(NavigationGrid grid, int startIndex, int goalIndex)
    {
        if (!IsValidQuery(grid, startIndex, goalIndex, out int immediate))
        {
            return immediate;
        }

        int cellCount = grid.CellCount;
        int[] distances = new int[cellCount];
        Array.Fill(distances, -1);
        int[] queue = new int[cellCount];

        return RunBfs(grid, startIndex, goalIndex, distances, queue);
    }

    public static int FindShortestPathPooled(NavigationGrid grid, int startIndex, int goalIndex)
    {
        if (!IsValidQuery(grid, startIndex, goalIndex, out int immediate))
        {
            return immediate;
        }

        int cellCount = grid.CellCount;
        int[] distancesRaw = ArrayPool<int>.Shared.Rent(cellCount);
        int[] queueRaw = ArrayPool<int>.Shared.Rent(cellCount);
        try
        {
            Span<int> distances = distancesRaw.AsSpan(0, cellCount);
            distances.Fill(-1);
            Span<int> queue = queueRaw.AsSpan(0, cellCount);
            return RunBfs(grid, startIndex, goalIndex, distances, queue);
        }
        finally
        {
            ArrayPool<int>.Shared.Return(distancesRaw);
            ArrayPool<int>.Shared.Return(queueRaw);
        }
    }

    private static bool IsValidQuery(NavigationGrid grid, int startIndex, int goalIndex, out int immediateResult)
    {
        if (!grid.IsWalkable(startIndex) || !grid.IsWalkable(goalIndex))
        {
            immediateResult = -1;
            return false;
        }
        if (startIndex == goalIndex)
        {
            immediateResult = 0;
            return false;
        }
        immediateResult = 0;
        return true;
    }

    private static int RunBfs(
        NavigationGrid grid,
        int startIndex,
        int goalIndex,
        Span<int> distances,
        Span<int> queue)
    {
        int width = grid.Width;
        int height = grid.Height;
        byte[] blocked = grid.Blocked;

        int head = 0;
        int tail = 0;
        distances[startIndex] = 0;
        queue[tail++] = startIndex;

        while (head < tail)
        {
            int current = queue[head++];
            int nextDist = distances[current] + 1;
            int x = current % width;
            int y = current / width;

            if (x > 0 && TryVisit(current - 1, goalIndex, nextDist, blocked, distances, queue, ref tail))
                return nextDist;
            if (x + 1 < width && TryVisit(current + 1, goalIndex, nextDist, blocked, distances, queue, ref tail))
                return nextDist;
            if (y > 0 && TryVisit(current - width, goalIndex, nextDist, blocked, distances, queue, ref tail))
                return nextDist;
            if (y + 1 < height && TryVisit(current + width, goalIndex, nextDist, blocked, distances, queue, ref tail))
                return nextDist;
        }

        return -1;
    }

    private static bool TryVisit(
        int neighbor,
        int goalIndex,
        int nextDist,
        byte[] blocked,
        Span<int> distances,
        Span<int> queue,
        ref int tail)
    {
        if (blocked[neighbor] != 0 || distances[neighbor] != -1)
        {
            return false;
        }
        if (neighbor == goalIndex)
        {
            return true;
        }
        distances[neighbor] = nextDist;
        queue[tail++] = neighbor;
        return false;
    }
}
