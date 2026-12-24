using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ColorMatch.EditorTools
{
    public sealed class LevelGeneratorWindow : EditorWindow
    {
        private const string Folder = "Assets/Prefabs/Levels";
        private const int Empty = LevelSolver.Empty;
        private const int Attempts = 80;

        private enum Difficulty { De, Vua, Kho }

        [SerializeField] private Difficulty _difficulty = Difficulty.Vua;
        [SerializeField] private int _width = 7, _height = 7, _count = 10;
        [SerializeField] private int _colorCount = 5, _parMin = 4, _parMax = 5, _extraMoves = 2;
        [SerializeField] private int _beamWidth = 80;
        [SerializeField] private List<BlockColor> _pool = new()
        {
            BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha, BlockColor.Taro, BlockColor.Chocolate,
        };

        private BlockTileSet _tileSet;

        [MenuItem("Tools/ColorMatch/Level Generator")]
        private static void Open() => GetWindow<LevelGeneratorWindow>("Level Generator");

        private void OnEnable()
        {
            var guid = AssetDatabase.FindAssets($"t:{nameof(BlockTileSet)}").FirstOrDefault();
            if (guid != null)
                _tileSet = AssetDatabase.LoadAssetAtPath<BlockTileSet>(AssetDatabase.GUIDToAssetPath(guid));
        }

        private void OnGUI()
        {
            _tileSet = (BlockTileSet)EditorGUILayout.ObjectField("Tile Set", _tileSet, typeof(BlockTileSet), false);
            _width = EditorGUILayout.IntSlider("Rộng", _width, 3, 12);
            _height = EditorGUILayout.IntSlider("Cao", _height, 3, 12);
            _count = EditorGUILayout.IntSlider("Số level", _count, 1, 100);

            EditorGUI.BeginChangeCheck();
            _difficulty = (Difficulty)EditorGUILayout.EnumPopup("Độ khó", _difficulty);
            if (EditorGUI.EndChangeCheck()) ApplyPreset();

            _colorCount = EditorGUILayout.IntSlider("Số màu", _colorCount, 2, 9);
            _parMin = Mathf.Max(1, EditorGUILayout.IntField("Par tối thiểu", _parMin));
            _parMax = Mathf.Max(_parMin, EditorGUILayout.IntField("Par tối đa", _parMax));
            _extraMoves = Mathf.Max(0, EditorGUILayout.IntField("Max = Par +", _extraMoves));
            _beamWidth = EditorGUILayout.IntSlider("Beam (cao = chậm, Par sát hơn)", _beamWidth, 20, 500);

            EditorGUILayout.LabelField("Các màu được dùng");
            foreach (BlockColor color in System.Enum.GetValues(typeof(BlockColor)))
            {
                var on = EditorGUILayout.ToggleLeft(color.ToString(), _pool.Contains(color));
                if (on && !_pool.Contains(color)) _pool.Add(color);
                if (!on) _pool.Remove(color);
            }

            var ready = _tileSet != null && _pool.Count >= _colorCount &&
                        _pool.All(c => _tileSet.TryGetTile(c, out _)) && _parMax >= _colorCount - 1;
            if (!ready)
                EditorGUILayout.HelpBox("Kiểm tra: Tile Set đủ màu, số màu được chọn >= Số màu, " +
                                        "Par tối đa >= Số màu - 1.", MessageType.Warning);

            using (new EditorGUI.DisabledScope(!ready))
            {
                if (GUILayout.Button($"Sinh {_count} level"))
                {
                    Generate();
                    GUIUtility.ExitGUI();
                }
            }
        }

        private void ApplyPreset()
        {
            (_colorCount, _parMin, _parMax, _extraMoves) = _difficulty switch
            {
                Difficulty.De => (3, 2, 3, 3),
                Difficulty.Vua => (5, 4, 5, 2),
                _ => (6, 6, 8, 2),
            };
        }

        private void Generate()
        {
            var template = AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).FirstOrDefault();
            if (template == null)
            {
                EditorUtility.DisplayDialog("Thiếu level mẫu", "Cần ít nhất 1 level trong " + Folder, "OK");
                return;
            }

            var made = 0;
            var index = 1;
            var seen = new HashSet<string>();
            // Số cụm màu ban đầu, tự tăng/giảm cho tới khi Par rơi vào khoảng yêu cầu.
            var clusters = Mathf.Max(_colorCount, _width * _height / 2);
            int lowest = int.MaxValue, highest = 0;

            try
            {
                while (made < _count)
                {
                    var found = false;

                    for (var attempt = 0; attempt < Attempts && !found; attempt++)
                    {
                        if (EditorUtility.DisplayCancelableProgressBar("Đang sinh level",
                                $"Level {made + 1}/{_count}, lần thử {attempt + 1}", (float)made / _count))
                            return;

                        var colors = _pool.OrderBy(_ => Random.value).Take(_colorCount)
                            .Select(c => (int)c).ToList();
                        var target = colors[Random.Range(0, colors.Count)];
                        var board = RandomBoard(clusters, colors);

                        if (board.Distinct().Count() < _colorCount) { clusters++; continue; }

                        var solution = LevelSolver.Solve(board, _width, colors, target, _beamWidth,
                            _parMax + 4, false);
                        var par = solution?.Count ?? int.MaxValue;
                        if (solution != null)
                        {
                            lowest = Mathf.Min(lowest, par);
                            highest = Mathf.Max(highest, par);
                        }

                        if (par < _parMin) clusters = Mathf.Min(_width * _height, clusters + 2);
                        else if (par > _parMax) clusters = Mathf.Max(_colorCount, clusters - 2);
                        else if (seen.Add(string.Join(",", board)))
                        {
                            while (File.Exists($"{Folder}/Level_{index:000}.prefab")) index++;
                            Save(template, $"{Folder}/Level_{index:000}.prefab", board, colors, target, par);
                            made++;
                            found = true;
                        }
                    }

                    if (!found)
                    {
                        Debug.LogWarning($"[Generator] Thử {Attempts} lần không đạt Par {_parMin}-{_parMax} " +
                                         $"trên bàn {_width}x{_height}. Các map thử được có Par {(highest == 0 ? "?" : $"{lowest}-{highest}")}.");
                        break;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.SaveAssets();
                Debug.Log($"[Generator] Đã tạo {made}/{_count} level.");
            }
        }

        /// <summary>Mọc các cụm màu từ những hạt ngẫu nhiên cho tới khi kín bàn.</summary>
        private int[] RandomBoard(int clusters, List<int> colors)
        {
            var board = Enumerable.Repeat(Empty, _width * _height).ToArray();
            var frontier = new List<(int Cell, int Color)>();
            var cells = Enumerable.Range(0, board.Length).OrderBy(_ => Random.value).Take(clusters).ToList();

            for (var i = 0; i < cells.Count; i++)
                frontier.Add((cells[i], colors[i % colors.Count]));

            while (frontier.Count > 0)
            {
                var pick = Random.Range(0, frontier.Count);
                var (cell, color) = frontier[pick];
                frontier.RemoveAt(pick);
                if (board[cell] != Empty) continue;

                board[cell] = color;
                var x = cell % _width;
                if (x > 0) frontier.Add((cell - 1, color));
                if (x < _width - 1) frontier.Add((cell + 1, color));
                if (cell >= _width) frontier.Add((cell - _width, color));
                if (cell + _width < board.Length) frontier.Add((cell + _width, color));
            }

            return board;
        }

        private void Save(string template, string path, int[] board, List<int> colors, int target, int par)
        {
            if (!AssetDatabase.CopyAsset(template, path))
                throw new IOException("Không tạo được " + path);

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var level = root.GetComponent<ColorMatchLevelConfig>();
                var tilemap = level.BoardTilemap;
                tilemap.ClearAllTiles();

                for (var i = 0; i < board.Length; i++)
                {
                    _tileSet.TryGetTile((BlockColor)board[i], out var tile);
                    tilemap.SetTile(new Vector3Int(i % _width - _width / 2, i / _width - _height / 2, 0), tile);
                }

                tilemap.CompressBounds();
                level.EditorSetup(tilemap, (BlockColor)target, par + _extraMoves, par,
                    colors.Select(c => (BlockColor)c).ToList());

                var so = new SerializedObject(level);
                so.FindProperty("_timeLimit").floatValue = 0f;
                so.FindProperty("_isHardLevel").boolValue = _difficulty == Difficulty.Kho;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}