namespace CSharpLessons.ArrayPool.Data;

/// <summary>
/// Flat 2D navigation grid where <c>Blocked[idx] == 1</c> represents an obstacle.
/// </summary>
public sealed class NavigationGrid
{
    public int Width { get; }
    public int Height { get; }
    public int CellCount => Width * Height;
    public byte[] Blocked { get; }

    public NavigationGrid(int width, int height)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

        Width = width;
        Height = height;
        Blocked = new byte[width * height];
    }

    public int ToIndex(int x, int y) => (y * Width) + x;

    public bool IsWalkable(int index) =>
        (uint)index < (uint)Blocked.Length && Blocked[index] == 0;

    /// <summary>
    /// Creates a deterministic grid with perforated walls to exercise BFS branching.
    /// </summary>
    public static NavigationGrid CreateDeterministicMaze(int width, int height)
    {
        var grid = new NavigationGrid(width, height);
        for (int x = 4; x < width - 2; x += 6)
        {
            for (int y = 0; y < height; y++)
            {
                if ((y + x) % 7 != 0)
                {
                    grid.Blocked[(y * width) + x] = 1;
                }
            }
        }
        grid.Blocked[0] = 0;
        grid.Blocked[grid.CellCount - 1] = 0;
        return grid;
    }
}
