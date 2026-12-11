using System.Collections.Generic;
using UnityEngine;

namespace TerranBiomes.Procedural
{
    internal sealed class TerranObjectivePlacement
    {
        private readonly int _mapSize;
        private readonly int _stride;
        private readonly int[] _blocked;
        private readonly Vector2 _area;
        private readonly Vector2 _cellSize;
        private readonly float _gridOrigin;
        private readonly List<(Vector2 position, float radius)> _reserved = new();

        public TerranObjectivePlacement(byte[] spawnMask, int mapSize, Vector2 terrainPeriod, Vector2 area, float uvOrigin)
        {
            _mapSize = mapSize;
            _stride = 2 * mapSize + 1;
            _area = area;
            _cellSize = terrainPeriod / mapSize;
            _gridOrigin = uvOrigin * mapSize;
            _blocked = new int[_stride * _stride];

            // Two copies per axis let an entire footprint be checked across a texture seam in one query.
            for (int y = 0; y < 2 * mapSize; y++)
            {
                int row = 0;
                int source = y % mapSize * mapSize;
                for (int x = 0; x < 2 * mapSize; x++)
                {
                    if (spawnMask[source + x % mapSize] != 0)
                        row++;
                    _blocked[(y + 1) * _stride + x + 1] = _blocked[y * _stride + x + 1] + row;
                }
            }
        }

        public bool TryReserveAt(Vector2 position, float radius)
        {
            if (!IsAvailable(position, radius))
                return false;

            _reserved.Add((position, radius));
            return true;
        }

        public bool TryReserve(Vector2 preferred, float radius, out Vector2 position)
        {
            position = preferred;
            if (!IsAvailable(preferred, radius))
            {
                if (_blocked[_mapSize * _stride + _mapSize] == _mapSize * _mapSize)
                    return false;

                int centerX = Mathf.FloorToInt(preferred.x / _cellSize.x + _gridOrigin);
                int centerY = Mathf.FloorToInt(preferred.y / _cellSize.y + _gridOrigin);
                int maxRing = Mathf.CeilToInt(0.5f * Mathf.Max(_area.x / _cellSize.x, _area.y / _cellSize.y)) + 1;
                float minCellSize = Mathf.Min(_cellSize.x, _cellSize.y);
                float bestDistance = float.PositiveInfinity;
                for (int ring = 0; ring <= maxRing; ring++)
                {
                    for (int y = centerY - ring; y <= centerY + ring; y++)
                    {
                        int step = y > centerY - ring && y < centerY + ring ? 2 * ring : 1;
                        for (int x = centerX - ring; x <= centerX + ring; x += step)
                        {
                            var candidate = new Vector2((x + 0.5f - _gridOrigin) * _cellSize.x,
                                (y + 0.5f - _gridOrigin) * _cellSize.y);
                            float distance = (candidate - preferred).sqrMagnitude;
                            if (distance >= bestDistance || !IsAvailable(candidate, radius))
                                continue;

                            bestDistance = distance;
                            position = candidate;
                        }
                    }

                    // Even the closest center in the next ring is at least this far away.
                    float nextRing = (ring + 0.5f) * minCellSize;
                    if (bestDistance <= nextRing * nextRing)
                        break;
                }
                if (float.IsPositiveInfinity(bestDistance))
                    return false;
            }

            _reserved.Add((position, radius));
            return true;
        }

        private bool IsAvailable(Vector2 position, float radius)
        {
            if (!IsDry(position, radius))
                return false;

            foreach (var other in _reserved)
            {
                Vector2 delta = position - other.position;
                delta.x -= Mathf.Round(delta.x / _area.x) * _area.x;
                delta.y -= Mathf.Round(delta.y / _area.y) * _area.y;
                float separation = radius + other.radius;
                if (delta.sqrMagnitude < separation * separation)
                    return false;
            }
            return true;
        }

        private bool IsDry(Vector2 position, float radius)
        {
            int x = Mathf.FloorToInt((position.x - radius) / _cellSize.x + _gridOrigin);
            int y = Mathf.FloorToInt((position.y - radius) / _cellSize.y + _gridOrigin);
            int width = Mathf.FloorToInt((position.x + radius) / _cellSize.x + _gridOrigin) - x + 1;
            int height = Mathf.FloorToInt((position.y + radius) / _cellSize.y + _gridOrigin) - y + 1;
            x = WrapCell(x);
            y = WrapCell(y);
            int right = x + Mathf.Min(width, _mapSize);
            int top = y + Mathf.Min(height, _mapSize);
            return _blocked[top * _stride + right] - _blocked[top * _stride + x] -
                _blocked[y * _stride + right] + _blocked[y * _stride + x] == 0;
        }

        private int WrapCell(int cell) => (cell % _mapSize + _mapSize) % _mapSize;
    }
}
