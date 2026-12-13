using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuiChuong2005;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ColorMatch.EditorTools
{
    public static partial class ColorMatchSetup
    {
        private const string LevelPrefix = "Level_";
        private const string BoardTilemapName = "Board";

        private static readonly List<BlockColor> DefaultPalette = new()
        {
            BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha,
        };

        private readonly struct SampleLevelSpec
        {
            public readonly int Width;
            public readonly int Height;
            public readonly BlockColor[] Colors;
            public readonly BlockColor Target;
            public readonly int Seed;
            public readonly double Clump;
            public readonly int ExtraMoves;
            public readonly bool IsHard;

            public SampleLevelSpec(int width, int height, BlockColor[] colors, BlockColor target, int seed,
                double clump, int extraMoves, bool isHard)
            {
                Width = width;
                Height = height;
                Colors = colors;
                Target = target;
                Seed = seed;
                Clump = clump;
                ExtraMoves = extraMoves;
                IsHard = isHard;
            }
        }

        private static readonly SampleLevelSpec[] SampleLevels =
        {
            new(5, 5, new[] { BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon },
                BlockColor.Cloud, 7, 0.55, 3, false),
            new(7, 7, new[] { BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha },
                BlockColor.Strawberry, 21, 0.5, 2, false),
            new(10, 8, new[] { BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha },
                BlockColor.Cloud, 42, 0.45, 2, true),
        };

        [MenuItem(MenuRoot + "Create New Level", priority = 20)]
        private static void CreateNewLevelMenu()
        {
            EnsureFolders();
            var tiles = EnsureBlockTiles();
            EnsureBlockTileSet(tiles);
            EnsureTilePalette(tiles);

            var path = GetNextLevelPath();
            var prefab = CreateLevelPrefab(path, null, BlockColor.Cloud, 10, 8, DefaultPalette, false);
            SyncLevelCatalog();
            AssetDatabase.SaveAssets();

            Selection.activeObject = prefab;
            AssetDatabase.OpenAsset(prefab);
            EditorApplication.ExecuteMenuItem("Window/2D/Tile Palette");

            Log($"Tạo level trống {path}. Chọn Tilemap 'Board', vẽ bằng palette '{TilePaletteName}', " +
                "rồi chuột phải component ColorMatchLevelConfig > Auto Compute Moves.");
        }

        [MenuItem(MenuRoot + "Sync Level Catalog", priority = 21)]
        private static void SyncLevelCatalogMenu()
        {
            EnsureFolders();
            var catalog = SyncLevelCatalog();
            AssetDatabase.SaveAssets();
            Selection.activeObject = catalog;
        }

        private static void EnsureSampleLevels(Dictionary<BlockColor, Tile> tiles)
        {
            if (FindLevelPrefabs().Count > 0)
                return;

            for (var i = 0; i < SampleLevels.Length; i++)
            {
                var spec = SampleLevels[i];
                var grid = GenerateGrid(spec);

                var board = new BoardModel();
                for (var y = 0; y < spec.Height; y++)
                for (var x = 0; x < spec.Width; x++)
                    board.Set(new Vector2Int(x, y), grid[x, y]);

                var par = Mathf.Max(1, BoardSolver.EstimateMoves(board, spec.Colors, spec.Target));
                var path = $"{LevelsDir}/{LevelPrefix}{i + 1:000}.prefab";

                CreateLevelPrefab(path, tilemap =>
                    {
                        var offsetX = -spec.Width / 2;
                        var offsetY = -spec.Height / 2;
                        for (var y = 0; y < spec.Height; y++)
                        for (var x = 0; x < spec.Width; x++)
                            tilemap.SetTile(new Vector3Int(x + offsetX, y + offsetY, 0), tiles[grid[x, y]]);
                    },
                    spec.Target, par + spec.ExtraMoves, par, spec.Colors.ToList(), spec.IsHard);

                Log($"Tạo level mẫu {path} ({spec.Width}x{spec.Height}, {board.CountRegions()} vùng, Par {par}, Max {par + spec.ExtraMoves})");
            }
        }

        private static BlockColor[,] GenerateGrid(SampleLevelSpec spec)
        {
            var random = new System.Random(spec.Seed);

            while (true)
            {
                var grid = new BlockColor[spec.Width, spec.Height];

                for (var y = 0; y < spec.Height; y++)
                for (var x = 0; x < spec.Width; x++)
                {
                    var roll = random.NextDouble();
                    if (x > 0 && roll < spec.Clump * 0.5)
                        grid[x, y] = grid[x - 1, y];
                    else if (y > 0 && roll < spec.Clump)
                        grid[x, y] = grid[x, y - 1];
                    else
                        grid[x, y] = spec.Colors[random.Next(spec.Colors.Length)];
                }

                var used = new HashSet<BlockColor>();
                foreach (var color in grid)
                    used.Add(color);

                if (used.Count == spec.Colors.Length)
                    return grid;
            }
        }

        private static GameObject CreateLevelPrefab(string path, System.Action<Tilemap> paint, BlockColor target,
            int maxMoves, int parMoves, List<BlockColor> palette, bool isHard)
        {
            using var scope = new PreviewSceneScope();

            var root = scope.CreateRoot(Path.GetFileNameWithoutExtension(path), typeof(Grid));
            root.GetComponent<Grid>().cellSize = Vector3.one;

            var board = new GameObject(BoardTilemapName, typeof(Tilemap), typeof(TilemapRenderer));
            board.transform.SetParent(root.transform, false);
            var tilemap = board.GetComponent<Tilemap>();
            board.GetComponent<TilemapRenderer>().sortingOrder = 0;

            paint?.Invoke(tilemap);
            tilemap.CompressBounds();

            var config = root.AddComponent<ColorMatchLevelConfig>();
            config.EditorSetup(tilemap, target, maxMoves, parMoves, palette);
            SetField(config, "_isHardLevel", isHard);

            return PrefabUtility.SaveAsPrefabAsset(root, path);
        }

        private static string GetNextLevelPath()
        {
            var next = 1;
            foreach (var prefab in FindLevelPrefabs())
            {
                var name = prefab.name;
                if (name.StartsWith(LevelPrefix) && int.TryParse(name.Substring(LevelPrefix.Length), out var number))
                    next = Mathf.Max(next, number + 1);
            }

            string path;
            do
            {
                path = $"{LevelsDir}/{LevelPrefix}{next++:000}.prefab";
            } while (File.Exists(path));

            return path;
        }

        private static List<ColorMatchLevelConfig> FindLevelPrefabs()
        {
            if (!AssetDatabase.IsValidFolder(LevelsDir))
                return new List<ColorMatchLevelConfig>();

            return AssetDatabase.FindAssets("t:Prefab", new[] { LevelsDir })
                .Select(guid => AssetDatabase.GUIDToAssetPath(guid))
                .Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path))
                .Where(go => go != null)
                .Select(go => go.GetComponent<ColorMatchLevelConfig>())
                .Where(config => config != null)
                .OrderBy(config => config.name, System.StringComparer.Ordinal)
                .ToList();
        }

        private static LevelCatalogSO SyncLevelCatalog()
        {
            var catalog = LoadOrCreateAsset<LevelCatalogSO>(LevelCatalogPath, out _);

            var so = new SerializedObject(catalog);
            var list = so.FindProperty("_levels");

            var current = new List<Object>();
            for (var i = 0; i < list.arraySize; i++)
            {
                var item = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (item != null && !current.Contains(item))
                    current.Add(item);
            }

            var added = 0;
            foreach (var level in FindLevelPrefabs())
            {
                if (current.Contains(level))
                    continue;

                current.Add(level);
                added++;
            }

            var changed = added > 0 || current.Count != list.arraySize;
            if (changed)
            {
                list.arraySize = current.Count;
                for (var i = 0; i < current.Count; i++)
                    list.GetArrayElementAtIndex(i).objectReferenceValue = current[i];

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
                Log($"LevelCatalog: {current.Count} level (+{added}).");
            }

            return catalog;
        }
    }
}
