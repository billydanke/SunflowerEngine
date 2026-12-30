using System.Numerics;

namespace Sunflower.Simulation;

/// <param name="Space">Separates items that share coordinates but aren't in the same place, such as units on different planets.</param>
public readonly record struct GridItem(Entity Entity, int Space, Vector3 Position);

/// <summary>
/// Finds items near a point. The grid is three dimensional, so it works for curved surfaces and for units
/// above them. Rebuild it whenever items move. Queries may run in parallel once it is built.
/// </summary>
public sealed class SpatialGrid
{
    private readonly float _cellSize;
    private readonly BucketJob _bucketJob = new();
    private GridItem[] _items = [];
    private GridItem[] _sorted = [];

    // Items of bucket b are at _starts[b] up to _starts[b + 1].
    private int[] _starts = new int[3];
    private int _bucketMask = 1;

    /// <param name="cellSize">Works best near the most common query radius.</param>
    public SpatialGrid(float cellSize)
    {
        if (!float.IsFinite(cellSize) || cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize));

        _cellSize = cellSize;
    }

    public int Count { get; private set; }

    /// <summary>Starts a rebuild. Fill every returned item, then call <see cref="Build"/>.</summary>
    public Memory<GridItem> Begin(int count)
    {
        if (_items.Length < count)
        {
            int capacity = Math.Max(count, _items.Length * 2);
            _items = new GridItem[capacity];
            _sorted = new GridItem[capacity];
            _bucketJob.Buckets = new int[capacity];
        }

        Count = count;
        return _items.AsMemory(0, count);
    }

    public void Build(JobPool jobs)
    {
        int buckets = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(2, Count * 2));
        _bucketMask = buckets - 1;
        if (_starts.Length < buckets + 1) _starts = new int[buckets + 1];

        _bucketJob.Grid = this;
        jobs.Run(_bucketJob, Count, batchSize: 2048);

        // A counting sort keeps items of a bucket in their original order, so results are repeatable.
        var starts = _starts.AsSpan(0, buckets + 1);
        var itemBuckets = _bucketJob.Buckets.AsSpan(0, Count);
        starts.Clear();
        foreach (int bucket in itemBuckets)
        {
            starts[bucket]++;
        }

        int total = 0;
        foreach (ref int start in starts)
        {
            total += start;
            start = total;
        }

        for (int i = Count - 1; i >= 0; i--)
        {
            _sorted[--starts[itemBuckets[i]]] = _items[i];
        }
    }

    /// <summary>
    /// Copies items within a radius into <paramref name="results"/> and returns how many were copied. Stops
    /// when it is full, and which items are left out then depends on where they are.
    /// </summary>
    public int Query(int space, Vector3 center, float radius, Span<GridItem> results)
    {
        if (Count == 0 || results.IsEmpty || !(radius >= 0)) return 0;

        Cell minimum = GetCell(center - new Vector3(radius));
        Cell maximum = GetCell(center + new Vector3(radius));
        double cells = ((double)maximum.X - minimum.X + 1) * ((double)maximum.Y - minimum.Y + 1) * ((double)maximum.Z - minimum.Z + 1);
        int found = 0;

        // Checking every item is cheaper than visiting more cells than there are items.
        if (cells >= Count)
        {
            foreach (ref readonly var item in _sorted.AsSpan(0, Count))
            {
                if (item.Space != space || Vector3.DistanceSquared(item.Position, center) > radius * radius) continue;

                results[found++] = item;
                if (found == results.Length) return found;
            }

            return found;
        }

        for (int z = minimum.Z; z <= maximum.Z; z++)
        {
            for (int y = minimum.Y; y <= maximum.Y; y++)
            {
                for (int x = minimum.X; x <= maximum.X; x++)
                {
                    var cell = new Cell(x, y, z);
                    int bucket = GetBucket(space, cell);
                    foreach (ref readonly var item in _sorted.AsSpan(_starts[bucket].._starts[bucket + 1]))
                    {
                        if (item.Space != space || Vector3.DistanceSquared(item.Position, center) > radius * radius) continue;

                        // Several cells can share a bucket. Only count an item for its own cell.
                        if (GetCell(item.Position) != cell) continue;

                        results[found++] = item;
                        if (found == results.Length) return found;
                    }
                }
            }
        }

        return found;
    }

    private Cell GetCell(Vector3 position)
    {
        position /= _cellSize;
        return new Cell((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y), (int)MathF.Floor(position.Z));
    }

    private int GetBucket(int space, Cell cell)
    {
        unchecked
        {
            uint hash = (uint)cell.X * 0x8DA6B343u ^ (uint)cell.Y * 0xD8163841u ^ (uint)cell.Z * 0xCB1AB31Fu ^ (uint)space * 0x9E3779B9u;
            hash ^= hash >> 15;
            hash *= 0x7FEB352Du;
            return (int)(hash ^ hash >> 16) & _bucketMask;
        }
    }

    private readonly record struct Cell(int X, int Y, int Z);

    private sealed class BucketJob : IRangeJob
    {
        public SpatialGrid Grid = null!;
        public int[] Buckets = [];

        public void Execute(int start, int end)
        {
            var items = Grid._items;
            for (int i = start; i < end; i++)
            {
                Buckets[i] = Grid.GetBucket(items[i].Space, Grid.GetCell(items[i].Position));
            }
        }
    }
}
