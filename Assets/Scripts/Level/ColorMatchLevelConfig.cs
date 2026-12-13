using System.Collections.Generic;
using QuiChuong2005;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ColorMatch
{
    [DisallowMultipleComponent]
    public sealed class ColorMatchLevelConfig : LevelConfigBase<IColorMatchLevelConfig>
    {
        [SerializeField]
        private Tilemap _boardTilemap;

        [SerializeField]
        private BlockColor _targetColor = BlockColor.Cloud;

        [SerializeField, Min(0)]
        private int _maxMoves = 10;

        [SerializeField, Min(0)]
        private int _parMoves = 8;

        [SerializeField]
        private List<BlockColor> _palette = new()
        {
            BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha,
        };

        public Tilemap BoardTilemap => _boardTilemap != null ? _boardTilemap : GetComponentInChildren<Tilemap>(true);

        protected override IColorMatchLevelConfig Serialize(ILevelConfig baseConfig)
        {
            return new ColorMatchLevelConfigData(baseConfig, _targetColor, _maxMoves, _parMoves, _palette);
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (_boardTilemap == null)
                _boardTilemap = GetComponentInChildren<Tilemap>(true);

            if (_palette.Count > 0 && !_palette.Contains(_targetColor))
                Debug.LogWarning($"[Level] {name}: TargetColor {_targetColor} không có trong Palette - người chơi sẽ không thể thắng.", this);

            if (_maxMoves > 0 && _parMoves > _maxMoves)
                _parMoves = _maxMoves;
        }

        [ContextMenu("Auto Compute Moves (Par + 2)")]
        private void EditorAutoComputeMoves()
        {
            var tileSet = EditorFindTileSet();
            if (tileSet == null || BoardTilemap == null)
            {
                Debug.LogWarning($"[Level] {name}: thiếu BlockTileSet hoặc Tilemap.", this);
                return;
            }

            var board = new BoardModel();
            var reader = new TilemapReader();
            foreach (var tile in reader.GetAllTiles(BoardTilemap, tileSet))
                if (tile.IsMapped)
                    board.Set((Vector2Int)tile.Position, tile.TileType);

            var estimate = BoardSolver.EstimateMoves(board, _palette, _targetColor);

            UnityEditor.Undo.RecordObject(this, "Auto Compute Moves");
            _parMoves = estimate;
            _maxMoves = estimate + 2;
            UnityEditor.EditorUtility.SetDirty(this);

            Debug.Log($"[Level] {name}: {board.CellCount} ô, {board.CountRegions()} vùng - ước lượng {estimate} nước (Par {_parMoves}, Max {_maxMoves}).", this);
        }

        private static BlockTileSet EditorFindTileSet()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets($"t:{nameof(BlockTileSet)}");
            return guids.Length == 0
                ? null
                : UnityEditor.AssetDatabase.LoadAssetAtPath<BlockTileSet>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public void EditorSetup(Tilemap tilemap, BlockColor target, int maxMoves, int parMoves, List<BlockColor> palette)
        {
            _boardTilemap = tilemap;
            _targetColor = target;
            _maxMoves = maxMoves;
            _parMoves = parMoves;
            _palette = new List<BlockColor>(palette);
        }
#endif

        private sealed class ColorMatchLevelConfigData : IColorMatchLevelConfig
        {
            public float TimeLimit { get; }
            public bool IsHardLevel { get; }
            public BlockColor TargetColor { get; }
            public int MaxMoves { get; }
            public int ParMoves { get; }
            public IReadOnlyList<BlockColor> Palette { get; }

            public ColorMatchLevelConfigData(ILevelConfig baseConfig, BlockColor targetColor, int maxMoves,
                int parMoves, List<BlockColor> palette)
            {
                TimeLimit = baseConfig.TimeLimit;
                IsHardLevel = baseConfig.IsHardLevel;
                TargetColor = targetColor;
                MaxMoves = maxMoves;
                ParMoves = parMoves;
                Palette = palette.ToArray();
            }
        }
    }
}
