using System.Collections.Generic;
using UnityEngine;

namespace ColorMatch
{
    public sealed class BoardModel
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right,
        };

        private readonly Dictionary<Vector2Int, BlockColor> _cells = new();

        public int CellCount => _cells.Count;

        public IEnumerable<Vector2Int> Positions => _cells.Keys;

        public IEnumerable<KeyValuePair<Vector2Int, BlockColor>> Cells => _cells;

        public void Set(Vector2Int position, BlockColor color)
        {
            _cells[position] = color;
        }

        public bool Contains(Vector2Int position)
        {
            return _cells.ContainsKey(position);
        }

        public bool TryGetColor(Vector2Int position, out BlockColor color)
        {
            return _cells.TryGetValue(position, out color);
        }

        public BoardModel Clone()
        {
            var clone = new BoardModel();
            foreach (var pair in _cells)
                clone._cells[pair.Key] = pair.Value;

            return clone;
        }

        public bool IsUniform(BlockColor color)
        {
            if (_cells.Count == 0)
                return false;

            foreach (var value in _cells.Values)
                if (value != color)
                    return false;

            return true;
        }

        public List<List<Vector2Int>> FloodFill(Vector2Int start, BlockColor newColor)
        {
            var waves = new List<List<Vector2Int>>();

            if (!_cells.TryGetValue(start, out var fromColor) || fromColor == newColor)
                return waves;

            _cells[start] = newColor;
            var frontier = new List<Vector2Int> { start };

            while (frontier.Count > 0)
            {
                waves.Add(frontier);
                var next = new List<Vector2Int>();

                foreach (var position in frontier)
                {
                    foreach (var direction in Directions)
                    {
                        var neighbor = position + direction;
                        if (!_cells.TryGetValue(neighbor, out var color) || color != fromColor)
                            continue;

                        _cells[neighbor] = newColor;
                        next.Add(neighbor);
                    }
                }

                frontier = next;
            }

            return waves;
        }

        public List<(Vector2Int Anchor, BlockColor Color)> GetRegions()
        {
            var regions = new List<(Vector2Int, BlockColor)>();
            var visited = new HashSet<Vector2Int>();
            var stack = new Stack<Vector2Int>();

            foreach (var pair in _cells)
            {
                if (!visited.Add(pair.Key))
                    continue;

                regions.Add((pair.Key, pair.Value));
                stack.Push(pair.Key);

                while (stack.Count > 0)
                {
                    var position = stack.Pop();
                    foreach (var direction in Directions)
                    {
                        var neighbor = position + direction;
                        if (_cells.TryGetValue(neighbor, out var color) && color == pair.Value &&
                            visited.Add(neighbor))
                            stack.Push(neighbor);
                    }
                }
            }

            return regions;
        }

        public int CountRegions()
        {
            return GetRegions().Count;
        }
    }
}
