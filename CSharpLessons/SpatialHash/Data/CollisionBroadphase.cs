using System;

namespace CSharpLessons.SpatialHash.Data;

public static class CollisionBroadphase
{
    public static (int Count, long Checksum) CountPairsBruteForce(ReadOnlySpan<CircleBody> bodies)
    {
        int count = 0;
        long checksum = 0;
        for (int i = 0; i < bodies.Length - 1; i++)
        {
            float xi = bodies[i].X;
            float yi = bodies[i].Y;
            float ri = bodies[i].Radius;

            for (int j = i + 1; j < bodies.Length; j++)
            {
                float dx = bodies[j].X - xi;
                float dy = bodies[j].Y - yi;
                float rSum = ri + bodies[j].Radius;
                if (dx * dx + dy * dy <= rSum * rSum)
                {
                    count++;
                    checksum += (long)i * 100003L + j;
                }
            }
        }
        return (count, checksum);
    }
}

public sealed class UniformSpatialGrid
{
    private readonly int _cols;
    private readonly int _rows;
    private readonly float _invCellSize;
    private readonly int[] _cellHeads;
    private readonly int[] _bodyNext;

    public UniformSpatialGrid(int cols, int rows, float cellSize, int maxBodies)
    {
        if (cols <= 0) throw new ArgumentOutOfRangeException(nameof(cols));
        if (rows <= 0) throw new ArgumentOutOfRangeException(nameof(rows));
        if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
        if (maxBodies < 0) throw new ArgumentOutOfRangeException(nameof(maxBodies));

        _cols = cols;
        _rows = rows;
        _invCellSize = 1f / cellSize;
        _cellHeads = new int[cols * rows];
        _bodyNext = new int[maxBodies];
        Array.Fill(_cellHeads, -1);
    }

    public void Rebuild(ReadOnlySpan<CircleBody> bodies)
    {
        if (bodies.Length > _bodyNext.Length)
            throw new ArgumentOutOfRangeException(nameof(bodies), "Body count exceeds grid capacity.");

        Array.Fill(_cellHeads, -1);
        for (int i = 0; i < bodies.Length; i++)
        {
            int cx = ClampCell((int)MathF.Floor(bodies[i].X * _invCellSize), _cols);
            int cy = ClampCell((int)MathF.Floor(bodies[i].Y * _invCellSize), _rows);
            int cell = cy * _cols + cx;
            _bodyNext[i] = _cellHeads[cell];
            _cellHeads[cell] = i;
        }
    }

    public (int Count, long Checksum) CountPairs(ReadOnlySpan<CircleBody> bodies)
    {
        Rebuild(bodies);
        int count = 0;
        long checksum = 0;

        for (int i = 0; i < bodies.Length; i++)
        {
            float xi = bodies[i].X;
            float yi = bodies[i].Y;
            float ri = bodies[i].Radius;

            int cx = ClampCell((int)MathF.Floor(xi * _invCellSize), _cols);
            int cy = ClampCell((int)MathF.Floor(yi * _invCellSize), _rows);

            int minX = cx > 0 ? cx - 1 : 0;
            int maxX = cx + 1 < _cols ? cx + 1 : _cols - 1;
            int minY = cy > 0 ? cy - 1 : 0;
            int maxY = cy + 1 < _rows ? cy + 1 : _rows - 1;

            for (int ny = minY; ny <= maxY; ny++)
            {
                int rowOffset = ny * _cols;
                for (int nx = minX; nx <= maxX; nx++)
                {
                    int j = _cellHeads[rowOffset + nx];
                    while (j != -1)
                    {
                        if (j > i)
                        {
                            float dx = bodies[j].X - xi;
                            float dy = bodies[j].Y - yi;
                            float rSum = ri + bodies[j].Radius;
                            if (dx * dx + dy * dy <= rSum * rSum)
                            {
                                count++;
                                checksum += (long)i * 100003L + j;
                            }
                        }
                        j = _bodyNext[j];
                    }
                }
            }
        }
        return (count, checksum);
    }

    private static int ClampCell(int coord, int limit) =>
        coord < 0 ? 0 : (coord >= limit ? limit - 1 : coord);
}
