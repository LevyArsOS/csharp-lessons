using System.Collections.Concurrent;

namespace CSharpLessons.ParallelLoops.Data;

/// <summary>
/// Compares single-threaded iteration, naive false-sharing <see cref="Parallel.For(int, int, Action{int})"/>,
/// and cache-friendly range-partitioned <see cref="Partitioner"/> updates across 200,000 bodies.
/// </summary>
public static class ParallelSimulation
{
    public static int UpdateSingleThreaded(Span<PhysicsBody> bodies, float dt)
    {
        int inBounds = 0;
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i].Step(dt))
            {
                inBounds++;
            }
        }
        return inBounds;
    }

    /// <summary>
    /// Naive: unpartitioned per-index delegate + adjacent-slot shared counter writes causing false sharing.
    /// </summary>
    public static int UpdateParallelFalseSharing(PhysicsBody[] bodies, int[] sharedWorkerCounts, float dt)
    {
        if (bodies.Length == 0)
        {
            return 0;
        }

        Array.Clear(sharedWorkerCounts);
        int slots = sharedWorkerCounts.Length;

        Parallel.For(0, bodies.Length, i =>
        {
            if (bodies[i].Step(dt))
            {
                int slot = Environment.CurrentManagedThreadId % slots;
                Interlocked.Increment(ref sharedWorkerCounts[slot]);
            }
        });

        int total = 0;
        for (int i = 0; i < slots; i++)
        {
            total += sharedWorkerCounts[i];
        }
        return total;
    }

    /// <summary>
    /// Optimized: coarse range partitioning with thread-local chunk accumulation and one atomic add per chunk.
    /// </summary>
    public static int UpdateParallelRangePartitioned(PhysicsBody[] bodies, float dt, int chunkSize = 8192)
    {
        if (bodies.Length == 0)
        {
            return 0;
        }
        if (chunkSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chunkSize));
        }

        int totalInBounds = 0;
        var rangePartitioner = Partitioner.Create(0, bodies.Length, chunkSize);

        Parallel.ForEach(rangePartitioner, range =>
        {
            int localCount = 0;
            Span<PhysicsBody> slice = bodies.AsSpan(range.Item1, range.Item2 - range.Item1);
            for (int i = 0; i < slice.Length; i++)
            {
                if (slice[i].Step(dt))
                {
                    localCount++;
                }
            }
            Interlocked.Add(ref totalInBounds, localCount);
        });

        return totalInBounds;
    }
}
