namespace Vibecraft.Sim.Movement;

/// <summary>
/// Uniform-grid spatial hash rebuilt each collision iteration. Uses a flat
/// reusable bucket array to keep the movement hot path allocation-free.
/// </summary>
internal sealed class SpatialHash
{
    private List<UnitBody>?[] _buckets = Array.Empty<List<UnitBody>?>();
    private readonly List<List<UnitBody>> _bucketPool = new();
    private readonly List<int> _usedBucketIndices = new();
    private int _minCellX;
    private int _minCellY;
    private int _width;
    private int _height;
    private float _cellSize = 2f;
    private float _maxRadius;

    public float MaxRadius => _maxRadius;

    public void Rebuild(IReadOnlyList<UnitBody> bodies, float cellSize)
    {
        if (!float.IsFinite(cellSize) || cellSize <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Spatial hash cell size must be positive.");
        }

        _cellSize = cellSize;
        _maxRadius = 0f;

        for (var i = 0; i < _usedBucketIndices.Count; i++)
        {
            var index = _usedBucketIndices[i];
            var bucket = _buckets[index];
            if (bucket is not null)
            {
                bucket.Clear();
                _bucketPool.Add(bucket);
                _buckets[index] = null;
            }
        }

        _usedBucketIndices.Clear();
        _width = 0;
        _height = 0;

        if (bodies.Count == 0)
        {
            return;
        }

        var minCellX = int.MaxValue;
        var maxCellX = int.MinValue;
        var minCellY = int.MaxValue;
        var maxCellY = int.MinValue;
        for (var i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            if (body.Radius > _maxRadius)
            {
                _maxRadius = body.Radius;
            }

            var cellX = (int)MathF.Floor(body.Position.X / _cellSize);
            var cellY = (int)MathF.Floor(body.Position.Y / _cellSize);
            if (cellX < minCellX)
            {
                minCellX = cellX;
            }

            if (cellX > maxCellX)
            {
                maxCellX = cellX;
            }

            if (cellY < minCellY)
            {
                minCellY = cellY;
            }

            if (cellY > maxCellY)
            {
                maxCellY = cellY;
            }
        }

        _minCellX = minCellX;
        _minCellY = minCellY;
        _width = maxCellX - minCellX + 1;
        _height = maxCellY - minCellY + 1;
        var needed = _width * _height;
        if (_buckets.Length < needed)
        {
            _buckets = new List<UnitBody>?[needed];
        }

        for (var i = 0; i < bodies.Count; i++)
        {
            var body = bodies[i];
            var cellX = (int)MathF.Floor(body.Position.X / _cellSize) - _minCellX;
            var cellY = (int)MathF.Floor(body.Position.Y / _cellSize) - _minCellY;
            var index = cellY * _width + cellX;
            var bucket = _buckets[index];
            if (bucket is null)
            {
                if (_bucketPool.Count > 0)
                {
                    bucket = _bucketPool[^1];
                    _bucketPool.RemoveAt(_bucketPool.Count - 1);
                }
                else
                {
                    bucket = new List<UnitBody>(4);
                }

                _buckets[index] = bucket;
                _usedBucketIndices.Add(index);
            }

            bucket.Add(body);
        }
    }

    public void Query(Vec2 center, float radius, List<UnitBody> results)
    {
        results.Clear();
        if (_width <= 0 || _height <= 0)
        {
            return;
        }

        var minX = Math.Max(0, (int)MathF.Floor((center.X - radius) / _cellSize) - _minCellX);
        var maxX = Math.Min(_width - 1, (int)MathF.Floor((center.X + radius) / _cellSize) - _minCellX);
        var minY = Math.Max(0, (int)MathF.Floor((center.Y - radius) / _cellSize) - _minCellY);
        var maxY = Math.Min(_height - 1, (int)MathF.Floor((center.Y + radius) / _cellSize) - _minCellY);
        if (minX > maxX || minY > maxY)
        {
            return;
        }

        for (var cellY = minY; cellY <= maxY; cellY++)
        {
            var row = cellY * _width;
            for (var cellX = minX; cellX <= maxX; cellX++)
            {
                var bucket = _buckets[row + cellX];
                if (bucket is not null)
                {
                    results.AddRange(bucket);
                }
            }
        }
    }
}
