using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using QuiChuong2005;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ColorMatch
{
    public sealed class BoardView : MonoBehaviour
    {
        private const int CellSortingOrder = 0;
        private const int BlockSortingOrder = 10;
        private const int FrameSortingOrder = -1;

        [SerializeField]
        private BlockView _blockPrefab;

        [SerializeField]
        private SpriteRenderer _cellPrefab;

        [SerializeField]
        private Sprite _cellSpriteA;

        [SerializeField]
        private Sprite _cellSpriteB;

        [SerializeField, Tooltip("Sprite khung bàn chơi (nên đặt Border 9-slice trong Sprite Editor)")]
        private SpriteRenderer _frame;

        [SerializeField, Min(0f), Tooltip("Khoảng viền khung bao quanh bàn chơi (world unit)")]
        private float _framePadding = 0.35f;

        [SerializeField, Min(0f), Tooltip("Khoảng hở giữa các cell (world unit)")]
        private float _cellSpacing = 0.08f;

        private readonly Dictionary<Vector2Int, BlockView> _blocks = new();
        private readonly List<SpriteRenderer> _cells = new();

        private IPoolService _pool;
        private IGameConfig _config;
        private Tilemap _tilemap;
        private float _blockSize = 1f;

        public Bounds WorldBounds { get; private set; }

        public void Initialize(IPoolService pool, IGameConfig config)
        {
            _pool = pool;
            _config = config;
        }

        public void Build(BoardModel board, Tilemap tilemap)
        {
            Clear();

            _tilemap = tilemap;
            var tilemapRenderer = tilemap.GetComponent<TilemapRenderer>();
            if (tilemapRenderer != null)
                tilemapRenderer.enabled = false;

            var cellSize = tilemap.layoutGrid.cellSize;
            var cellWorldSize = Mathf.Min(cellSize.x * tilemap.transform.lossyScale.x,
                cellSize.y * tilemap.transform.lossyScale.y);

            var visualCellSize = Mathf.Max(0.01f, cellWorldSize - _cellSpacing);
            _blockSize = visualCellSize * _config.BlockFillRatio;

            var hasBounds = false;
            var bounds = new Bounds();

            foreach (var pair in board.Cells)
            {
                var center = GetCellCenter(pair.Key);
                var cellBounds = new Bounds(center, new Vector3(cellWorldSize, cellWorldSize, 0f));
                if (hasBounds) bounds.Encapsulate(cellBounds);
                else bounds = cellBounds;
                hasBounds = true;

                if (_cellPrefab != null)
                {
                    var cell = _pool.Spawn(_cellPrefab, center, Quaternion.identity, transform);
                    cell.sprite = (pair.Key.x + pair.Key.y) % 2 == 0 ? _cellSpriteA : _cellSpriteB;
                    cell.sortingOrder = CellSortingOrder;
                    FitSprite(cell, visualCellSize);
                    _cells.Add(cell);
                }

                var block = _pool.Spawn(_blockPrefab, center, Quaternion.identity, transform);
                block.Setup(GetSprite(pair.Value), _blockSize, BlockSortingOrder);
                _blocks[pair.Key] = block;
            }

            WorldBounds = bounds;
            UpdateFrame(hasBounds);
        }

        public void Clear()
        {
            foreach (var block in _blocks.Values)
                if (block != null)
                    _pool.Despawn(block.gameObject);

            foreach (var cell in _cells)
                if (cell != null)
                    _pool.Despawn(cell.gameObject);

            _blocks.Clear();
            _cells.Clear();
            _tilemap = null;

            if (_frame != null)
                _frame.gameObject.SetActive(false);
        }

        public void Refresh(BoardModel board)
        {
            foreach (var pair in board.Cells)
                if (_blocks.TryGetValue(pair.Key, out var block))
                    block.SetSprite(GetSprite(pair.Value));
        }

        public async UniTask PlayFillAsync(List<List<Vector2Int>> waves, BlockColor color, CancellationToken token)
        {
            var sprite = GetSprite(color);
            var pops = new List<UniTask>();

            foreach (var wave in waves)
            {
                foreach (var position in wave)
                {
                    if (!_blocks.TryGetValue(position, out var block))
                        continue;

                    block.SetSprite(sprite);
                    pops.Add(block.PopAsync(_config.BlockPopDuration, token));
                }

                if (_config.FillWaveDelay > 0f)
                {
                    var cancelled = await UniTask.Delay(TimeSpan.FromSeconds(_config.FillWaveDelay),
                        cancellationToken: token).SuppressCancellationThrow();
                    if (cancelled)
                        return;
                }
            }

            await UniTask.WhenAll(pops);
        }

        public bool TryGetCell(Vector3 worldPosition, out Vector2Int cell)
        {
            cell = default;
            if (_tilemap == null)
                return false;

            cell = (Vector2Int)_tilemap.WorldToCell(worldPosition);
            return _blocks.ContainsKey(cell);
        }

        private Vector3 GetCellCenter(Vector2Int position)
        {
            var center = _tilemap.GetCellCenterWorld(new Vector3Int(position.x, position.y, 0));
            center.z = transform.position.z;
            return center;
        }

        private Sprite GetSprite(BlockColor color)
        {
            if (_config.TryGetBlockSprite(color, out var sprite))
                return sprite;

            Debug.LogWarning($"[BoardView] BlockTileSet chưa gán Tile/sprite cho {color}.");
            return null;
        }

        private void UpdateFrame(bool hasBounds)
        {
            if (_frame == null)
                return;

            _frame.gameObject.SetActive(hasBounds);
            if (!hasBounds)
                return;

            var size = (Vector2)WorldBounds.size + Vector2.one * (_framePadding * 2f);
            var center = WorldBounds.center;
            center.z = transform.position.z;

            _frame.transform.position = center;
            _frame.sortingOrder = FrameSortingOrder;

            if (_frame.drawMode == SpriteDrawMode.Simple)
            {
                FitSprite(_frame, size);
            }
            else
            {
                _frame.transform.localScale = Vector3.one;
                _frame.size = size;
            }

            WorldBounds = new Bounds(center, new Vector3(size.x, size.y, 0f));
        }

        private static void FitSprite(SpriteRenderer renderer, float size)
        {
            FitSprite(renderer, new Vector2(size, size));
        }

        private static void FitSprite(SpriteRenderer renderer, Vector2 size)
        {
            if (renderer.sprite == null)
                return;

            var spriteSize = renderer.sprite.bounds.size;
            renderer.transform.localScale = new Vector3(
                size.x / Mathf.Max(spriteSize.x, 0.0001f),
                size.y / Mathf.Max(spriteSize.y, 0.0001f),
                1f);
        }
    }
}