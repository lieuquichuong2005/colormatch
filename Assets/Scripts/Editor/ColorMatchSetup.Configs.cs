using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using QuiChuong2005;

namespace ColorMatch.EditorTools
{
    public static partial class ColorMatchSetup
    {
        private static readonly Dictionary<BlockColor, string> BlockSpriteAliases = new()
        {
            { BlockColor.Citrus, "Cirtrus" },
        };

        private const float TileFillRatio = 0.9f;

        private static string GetTilePath(BlockColor color)
        {
            return $"{TilesDir}/Block_{color}.asset";
        }

        private static void ConfigureSprites()
        {
            SetSpriteBorderIfMissing(FrameSpritePath, new Vector4(48, 48, 48, 48));
        }

        private static void SetSpriteBorderIfMissing(string path, Vector4 border)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                return;

            if (importer.spriteBorder != Vector4.zero)
                return;

            importer.spriteBorder = border;
            importer.SaveAndReimport();
            Log($"Đặt Sprite Border 9-slice cho {path}");
        }

        private static Dictionary<BlockColor, Tile> EnsureBlockTiles()
        {
            var tiles = new Dictionary<BlockColor, Tile>();

            foreach (BlockColor color in Enum.GetValues(typeof(BlockColor)))
            {
                var path = GetTilePath(color);
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);

                if (tile == null)
                {
                    var sprite = FindBlockSprite(color);
                    if (sprite == null)
                    {
                        Debug.LogWarning(LogPrefix + $"Không có sprite cho {color} trong {BlockImagesDir} - bỏ qua tile này.");
                        continue;
                    }

                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprite;
                    tile.colliderType = Tile.ColliderType.None;

                    var size = sprite.bounds.size;
                    var scale = TileFillRatio / Mathf.Max(size.x, size.y, 0.0001f);
                    tile.transform = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                    tile.flags = TileFlags.LockColor | TileFlags.LockTransform;

                    AssetDatabase.CreateAsset(tile, path);
                    Log($"Tạo Tile {path}");
                }

                tiles[color] = tile;
            }

            return tiles;
        }

        private static Sprite FindBlockSprite(BlockColor color)
        {
            var names = new List<string> { color.ToString() };
            if (BlockSpriteAliases.TryGetValue(color, out var alias))
                names.Add(alias);

            foreach (var name in names)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{BlockImagesDir}/{name}.png");
                if (sprite != null)
                    return sprite;
            }

            return null;
        }

        private static BlockTileSet EnsureBlockTileSet(Dictionary<BlockColor, Tile> tiles)
        {
            var tileSet = LoadOrCreateAsset<BlockTileSet>(BlockTileSetPath, out _);

            tileSet.EditorSyncEntries();
            var changed = false;

            for (var i = 0; i < tileSet.EditorEntryCount; i++)
            {
                if (tileSet.EditorIsEntryOrphan(i) || tileSet.EditorGetEntryTile(i) != null)
                    continue;

                var color = (BlockColor)tileSet.EditorGetEntryId(i);
                if (!tiles.TryGetValue(color, out var tile))
                    continue;

                tileSet.EditorSetEntryTile(i, tile);
                changed = true;
            }

            EditorUtility.SetDirty(tileSet);
            if (changed)
                Log("Gán Tile vào BlockTileSet");

            return tileSet;
        }

        private static void EnsureTilePalette(Dictionary<BlockColor, Tile> tiles)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(TilePalettePath) != null)
                return;

            var palette = UnityEditor.Tilemaps.GridPaletteUtility.CreateNewPalette(
                TilesDir, TilePaletteName, GridLayout.CellLayout.Rectangle,
                GridPalette.CellSizing.Automatic, Vector3.one, GridLayout.CellSwizzle.XYZ);

            if (palette == null)
            {
                Debug.LogWarning(LogPrefix + "Không tạo được Tile Palette.");
                return;
            }

            using var scope = new PreviewSceneScope();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(palette, scope.Scene);
            var tilemap = instance.GetComponentInChildren<Tilemap>();

            var index = 0;
            foreach (var pair in tiles.OrderBy(p => (int)p.Key))
            {
                tilemap.SetTile(new Vector3Int(index % 3, -(index / 3), 0), pair.Value);
                index++;
            }

            PrefabUtility.ApplyPrefabInstance(instance, InteractionMode.AutomatedAction);
            Log($"Tạo Tile Palette {TilePalettePath} ({tiles.Count} tile)");
        }

        private static GameConfig EnsureGameConfig(BlockTileSet tileSet)
        {
            var config = LoadOrCreateAsset<GameConfig>(GameConfigPath, out _);
            if (config.BlockTileSet == null)
            {
                SetField(config, "_blockTileSet", tileSet);
                EditorUtility.SetDirty(config);
            }

            return config;
        }

        private static AudioLibrary EnsureAudioLibrary()
        {
            var library = LoadOrCreateAsset<AudioLibrary>(AudioLibraryPath, out _);
            library.EditorSyncEntries();
            EditorUtility.SetDirty(library);
            return library;
        }

        private static DialogCatalogSO EnsureDialogCatalog()
        {
            return LoadOrCreateAsset<DialogCatalogSO>(DialogCatalogPath, out _);
        }
    }
}
