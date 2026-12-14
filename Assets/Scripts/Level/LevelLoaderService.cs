using System;
using QuiChuong2005;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ColorMatch
{
    public sealed class LevelLoaderService : ILevelLoaderService
    {
        private readonly ILevelDataService _levelData;
        private readonly ITilemapReader _tilemapReader;
        private readonly IGameConfig _gameConfig;

        public int LevelCount => _levelData.LevelCount;

        public LevelLoaderService(ILevelDataService levelData, ITilemapReader tilemapReader, IGameConfig gameConfig)
        {
            _levelData = levelData ?? throw new ArgumentNullException(nameof(levelData));
            _tilemapReader = tilemapReader ?? throw new ArgumentNullException(nameof(tilemapReader));
            _gameConfig = gameConfig ?? throw new ArgumentNullException(nameof(gameConfig));
        }

        public int GetResumeLevelIndex()
        {
            if (LevelCount == 0)
                throw new InvalidOperationException(
                    "LevelCatalog chưa có level nào - chạy Tools > ColorMatch > Setup Game hoặc kéo prefab level vào LevelCatalog.");

            foreach (var info in _levelData.GetAllLevelInfo())
                if (info.IsUnlocked && !info.Progress.IsCompleted)
                    return info.Index;

            return LevelCount - 1;
        }

        public LoadedLevel Load(int index, Transform parent)
        {
            var info = _levelData.GetLevelInfo(index);

            if (info.Prefab is not ColorMatchLevelConfig prefab)
                throw new InvalidOperationException(
                    $"Level {index} ('{(info.Prefab != null ? info.Prefab.name : "null")}') không có component {nameof(ColorMatchLevelConfig)}.");

            var tileSet = _gameConfig.BlockTileSet;
            if (tileSet == null)
                throw new InvalidOperationException("GameConfig chưa gán BlockTileSet.");

            var instance = Object.Instantiate(prefab, parent);
            instance.name = prefab.name;

            var tilemap = instance.BoardTilemap;
            if (tilemap == null)
            {
                Object.Destroy(instance.gameObject);
                throw new InvalidOperationException($"Level '{prefab.name}' không có Tilemap.");
            }

            var board = new BoardModel();
            foreach (var tile in _tilemapReader.GetAllTiles(tilemap, tileSet))
            {
                if (tile.IsMapped)
                    board.Set((Vector2Int)tile.Position, tile.TileType);
                else
                    Debug.LogWarning($"[LevelLoader] {prefab.name}: tile '{tile.Tile.name}' tại {tile.Position} không có trong BlockTileSet - bỏ qua.", instance);
            }

            if (board.CellCount == 0)
                Debug.LogWarning($"[LevelLoader] {prefab.name}: Tilemap trống - hãy vẽ block bằng Tile Palette 'BlockPalette'.", instance);

            return new LoadedLevel(index, instance.Config, instance, tilemap, board);
        }

        public void Unload(LoadedLevel level)
        {
            if (level?.Instance != null)
                Object.Destroy(level.Instance.gameObject);
        }
    }
}
