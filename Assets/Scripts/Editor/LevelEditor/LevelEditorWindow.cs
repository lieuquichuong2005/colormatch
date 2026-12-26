using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using QuiChuong2005;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace ColorMatch.EditorTools
{
    public sealed class LevelEditorWindow : EditorWindow
    {
        private const string Folder = "Assets/Prefabs/Levels";
        private const int Empty = LevelSolver.Empty;
        private const float CellSize = 44f;

        // Các field SerializeField để Undo và domain reload giữ được dữ liệu.
        [SerializeField] private string _path;
        [SerializeField] private int _width = 7, _height = 7;
        [SerializeField] private int[] _cells;
        [SerializeField] private Vector2Int _origin = new(-3, -3);
        [SerializeField] private BlockColor _target = BlockColor.Cloud;
        [SerializeField] private List<BlockColor> _palette = new()
        {
            BlockColor.Cloud, BlockColor.Strawberry, BlockColor.Lemon, BlockColor.Matcha,
        };
        [SerializeField] private int _maxMoves = 10, _parMoves = 8;
        [SerializeField] private float _timeLimit;
        [SerializeField] private bool _isHard;
        [SerializeField] private int _brush = (int)BlockColor.Cloud;

        private BlockTileSet _tileSet;
        private bool _playing;
        private int[] _playBoard;
        private int _playMoves;
        private List<LevelSolver.Move> _solution;
        private int _solutionStep;
        private int _beamWidth = 300;
        private Vector2 _scroll;

        [MenuItem("Tools/ColorMatch/Level Editor")]
        private static void Open() => GetWindow<LevelEditorWindow>("Level Editor").minSize = new Vector2(420, 600);

        private void OnEnable()
        {
            var guid = AssetDatabase.FindAssets($"t:{nameof(BlockTileSet)}").FirstOrDefault();
            if (guid != null)
                _tileSet = AssetDatabase.LoadAssetAtPath<BlockTileSet>(AssetDatabase.GUIDToAssetPath(guid));

            if (_cells == null || _cells.Length != _width * _height)
                _cells = Enumerable.Repeat(Empty, _width * _height).ToArray();

            saveChangesMessage = "Level chưa được lưu. Bạn có muốn lưu không?";
            Undo.undoRedoPerformed += OnUndo;
        }

        private void OnDisable() => Undo.undoRedoPerformed -= OnUndo;

        private void OnUndo()
        {
            StopPlay();
            _solution = null;
            Repaint();
        }

        public override void SaveChanges()
        {
            if (Save(_path ?? NextPath()))
                base.SaveChanges();
        }

        private void OnGUI()
        {
            _tileSet = (BlockTileSet)EditorGUILayout.ObjectField("Tile Set", _tileSet, typeof(BlockTileSet), false);
            if (_tileSet == null) return;

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawFileBar();

            using (new EditorGUI.DisabledScope(_playing))
            {
                DrawSettings();
                DrawBrushes();
            }

            DrawGrid();
            DrawPlayAndSolve();

            foreach (var error in Validate())
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            EditorGUILayout.EndScrollView();
        }

        // ---------- File ----------

        private void DrawFileBar()
        {
            EditorGUILayout.LabelField("Đang sửa", _path == null ? "(level mới)" : Path.GetFileNameWithoutExtension(_path));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Mới") && ConfirmDiscard()) NewLevel();

                if (GUILayout.Button("Mở ▾"))
                {
                    var menu = new GenericMenu();
                    foreach (var path in LevelPaths())
                        menu.AddItem(new GUIContent(Path.GetFileNameWithoutExtension(path)), path == _path,
                            () => { if (ConfirmDiscard()) Load(path); });
                    menu.ShowAsContext();
                }

                if (GUILayout.Button("Lưu")) Save(_path ?? NextPath());
                if (GUILayout.Button("Lưu thành level mới")) Save(NextPath());
            }
        }

        private bool ConfirmDiscard()
        {
            return !hasUnsavedChanges ||
                   EditorUtility.DisplayDialog("Chưa lưu", "Bỏ các thay đổi hiện tại?", "Bỏ", "Huỷ");
        }

        private static IEnumerable<string> LevelPaths()
        {
            return AssetDatabase.FindAssets("t:Prefab", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p);
        }

        private static string NextPath()
        {
            var i = 1;
            while (File.Exists($"{Folder}/Level_{i:000}.prefab")) i++;
            return $"{Folder}/Level_{i:000}.prefab";
        }

        private void NewLevel()
        {
            Undo.RecordObject(this, "New Level");
            _path = null;
            _cells = Enumerable.Repeat(Empty, _width * _height).ToArray();
            _origin = new Vector2Int(-_width / 2, -_height / 2);
            hasUnsavedChanges = false;
            StopPlay();
            _solution = null;
        }

        private void Load(string path)
        {
            var level = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<ColorMatchLevelConfig>();
            if (level == null || level.BoardTilemap == null)
            {
                ShowNotification(new GUIContent("Prefab thiếu config hoặc Tilemap"));
                return;
            }

            var tiles = new TilemapReader().GetAllTiles(level.BoardTilemap, _tileSet).ToList();
            var unmapped = tiles.Count(t => !t.IsMapped);
            if (unmapped > 0 && !EditorUtility.DisplayDialog("Tile lạ",
                    $"Có {unmapped} tile không nằm trong Tile Set, lưu lại sẽ mất chúng.", "Vẫn mở", "Huỷ"))
                return;

            tiles.RemoveAll(t => !t.IsMapped);
            Undo.RecordObject(this, "Load Level");

            var config = level.Config;
            _path = path;
            _target = config.TargetColor;
            _palette = config.Palette.ToList();
            _maxMoves = config.MaxMoves;
            _parMoves = config.ParMoves;
            _timeLimit = config.TimeLimit;
            _isHard = config.IsHardLevel;

            if (tiles.Count > 0)
            {
                _origin = new Vector2Int(tiles.Min(t => t.Position.x), tiles.Min(t => t.Position.y));
                _width = tiles.Max(t => t.Position.x) - _origin.x + 1;
                _height = tiles.Max(t => t.Position.y) - _origin.y + 1;
            }

            _cells = Enumerable.Repeat(Empty, _width * _height).ToArray();
            foreach (var t in tiles)
                _cells[(t.Position.y - _origin.y) * _width + t.Position.x - _origin.x] = (int)t.TileType;

            hasUnsavedChanges = false;
            StopPlay();
            _solution = null;
        }

        private bool Save(string path)
        {
            var errors = Validate().ToList();
            if (errors.Count > 0 && !EditorUtility.DisplayDialog("Level có vấn đề",
                    string.Join("\n", errors), "Vẫn lưu", "Huỷ"))
                return false;

            var missing = _cells.Where(c => c != Empty).Distinct()
                .Where(c => !_tileSet.TryGetTile((BlockColor)c, out _)).ToList();
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("Không lưu được",
                    "Tile Set thiếu màu: " + string.Join(", ", missing.Select(c => (BlockColor)c)), "OK");
                return false;
            }

            // Level mới được copy từ một level có sẵn để giữ Grid, sorting layer...
            if (!File.Exists(path))
            {
                var template = _path ?? LevelPaths().FirstOrDefault();
                if (template == null || !AssetDatabase.CopyAsset(template, path))
                {
                    EditorUtility.DisplayDialog("Không lưu được", "Cần ít nhất 1 level mẫu trong " + Folder, "OK");
                    return false;
                }
            }

            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var level = root.GetComponent<ColorMatchLevelConfig>();
                var tilemap = level.BoardTilemap;
                tilemap.ClearAllTiles();

                for (var i = 0; i < _cells.Length; i++)
                {
                    if (_cells[i] == Empty) continue;
                    _tileSet.TryGetTile((BlockColor)_cells[i], out var tile);
                    tilemap.SetTile(new Vector3Int(_origin.x + i % _width, _origin.y + i / _width, 0), tile);
                }

                tilemap.CompressBounds();
                level.EditorSetup(tilemap, _target, _maxMoves, _parMoves, _palette);

                var so = new SerializedObject(level);
                so.FindProperty("_timeLimit").floatValue = _timeLimit;
                so.FindProperty("_isHardLevel").boolValue = _isHard;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            _path = path;
            hasUnsavedChanges = false;
            ShowNotification(new GUIContent("Đã lưu " + Path.GetFileNameWithoutExtension(path)));
            return true;
        }

        // ---------- Cài đặt ----------

        private void DrawSettings()
        {
            EditorGUI.BeginChangeCheck();
            var width = EditorGUILayout.IntSlider("Rộng", _width, 2, 12);
            var height = EditorGUILayout.IntSlider("Cao", _height, 2, 12);
            var target = (BlockColor)EditorGUILayout.EnumPopup("Target Color", _target);

            EditorGUILayout.LabelField("Palette");
            var palette = new List<BlockColor>(_palette);
            var colors = (BlockColor[])Enum.GetValues(typeof(BlockColor));
            for (var row = 0; row < colors.Length; row += 3)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    foreach (var color in colors.Skip(row).Take(3))
                    {
                        var on = GUILayout.Toggle(palette.Contains(color), color.ToString(), GUILayout.Width(120));
                        if (on && !palette.Contains(color)) palette.Add(color);
                        if (!on) palette.Remove(color);
                    }
                }
            }

            var max = Mathf.Max(0, EditorGUILayout.IntField("Max Moves (0 = không giới hạn)", _maxMoves));
            var par = Mathf.Max(0, EditorGUILayout.IntField("Par Moves", _parMoves));
            var time = Mathf.Max(0f, EditorGUILayout.FloatField("Time Limit", _timeLimit));
            var hard = EditorGUILayout.Toggle("Is Hard Level", _isHard);

            if (!EditorGUI.EndChangeCheck()) return;

            Undo.RecordObject(this, "Level Settings");
            if (width != _width || height != _height) Resize(width, height);
            _target = target;
            _palette = palette;
            _maxMoves = max;
            _parMoves = par;
            _timeLimit = time;
            _isHard = hard;
            _solution = null;
            hasUnsavedChanges = true;
        }

        private void Resize(int width, int height)
        {
            var cells = Enumerable.Repeat(Empty, width * height).ToArray();
            for (var y = 0; y < Mathf.Min(height, _height); y++)
                for (var x = 0; x < Mathf.Min(width, _width); x++)
                    cells[y * width + x] = _cells[y * _width + x];

            _cells = cells;
            _width = width;
            _height = height;
        }

        private void DrawBrushes()
        {
            EditorGUILayout.LabelField("Cọ (phím 1-9, 0 = tẩy, chuột phải = hút màu)");
            using (new EditorGUILayout.HorizontalScope())
            {
                foreach (var color in _palette)
                    BrushButton((int)color);
                BrushButton(Empty);
            }

            if (GUILayout.Button("Tô kín ô trống bằng cọ") && _brush != Empty)
            {
                Undo.RecordObject(this, "Fill Empty");
                _cells = _cells.Select(c => c == Empty ? _brush : c).ToArray();
                _solution = null;
                hasUnsavedChanges = true;
            }
        }

        private void BrushButton(int color)
        {
            var rect = GUILayoutUtility.GetRect(CellSize, CellSize, GUILayout.Width(CellSize));
            if (GUI.Button(rect, GUIContent.none)) _brush = color;
            if (_brush == color) EditorGUI.DrawRect(rect, new Color(1f, 0.85f, 0.2f));
            DrawCell(new Rect(rect.x + 3, rect.y + 3, rect.width - 6, rect.height - 6), color);
        }

        // ---------- Lưới ----------

        private void DrawCell(Rect rect, int color)
        {
            EditorGUI.DrawRect(rect, new Color(0.17f, 0.3f, 0.42f));
            if (color == Empty) return;

            if (_tileSet.TryGetSprite((BlockColor)color, out var sprite))
            {
                var t = sprite.textureRect;
                var tex = sprite.texture;
                GUI.DrawTextureWithTexCoords(rect,
                    tex, new Rect(t.x / tex.width, t.y / tex.height, t.width / tex.width, t.height / tex.height));
            }
            else
            {
                GUI.Label(rect, ((BlockColor)color).ToString());
            }
        }

        private void DrawGrid()
        {
            var area = GUILayoutUtility.GetRect(_width * CellSize, _height * CellSize, GUILayout.ExpandWidth(false));
            var board = _playing ? _playBoard : _cells;
            var e = Event.current;
            var hint = _playing && _solution != null && _solutionStep < _solution.Count
                ? _solution[_solutionStep].Cell
                : -1;

            for (var i = 0; i < board.Length; i++)
            {
                var rect = new Rect(area.x + i % _width * CellSize,
                    area.y + (_height - 1 - i / _width) * CellSize, CellSize - 2, CellSize - 2);
                if (i == hint) EditorGUI.DrawRect(new Rect(rect.x - 2, rect.y - 2, CellSize + 2, CellSize + 2), Color.yellow);
                DrawCell(rect, board[i]);

                if (!rect.Contains(e.mousePosition)) continue;
                if (e.type != EventType.MouseDown && e.type != EventType.MouseDrag) continue;

                if (_playing)
                {
                    if (e.type == EventType.MouseDown && e.button == 0) Tap(i, _brush);
                }
                else if (e.button == 1)
                {
                    _brush = board[i];
                }
                else if (e.button == 0 && board[i] != _brush)
                {
                    Undo.RecordObject(this, "Paint");
                    _cells[i] = _brush;
                    _solution = null;
                    hasUnsavedChanges = true;
                }

                e.Use();
                Repaint();
            }

            if (e.type == EventType.KeyDown && e.keyCode >= KeyCode.Alpha0 && e.keyCode <= KeyCode.Alpha9)
            {
                var n = e.keyCode - KeyCode.Alpha0;
                if (n == 0) _brush = Empty;
                else if (n <= _palette.Count) _brush = (int)_palette[n - 1];
                e.Use();
                Repaint();
            }
        }

        // ---------- Chơi thử và giải ----------

        private void StartPlay()
        {
            _playing = true;
            _playBoard = (int[])_cells.Clone();
            _playMoves = 0;
            _solutionStep = 0;
        }

        private void StopPlay() => _playing = false;

        private void Tap(int cell, int color)
        {
            if (color == Empty || _playBoard[cell] == Empty || _playBoard[cell] == color) return;
            if (LevelSolver.IsSolved(_playBoard, (int)_target)) return;
            if (_maxMoves > 0 && _playMoves >= _maxMoves) return;

            // Đi lệch lời giải thì bỏ gợi ý.
            if (_solution != null && _solutionStep < _solution.Count)
            {
                var expected = _solution[_solutionStep];
                var after = (int[])_playBoard.Clone();
                LevelSolver.Flood(after, _width, expected.Cell, expected.Color);
                LevelSolver.Flood(_playBoard, _width, cell, color);
                if (after.SequenceEqual(_playBoard)) _solutionStep++;
                else _solution = null;
            }
            else
            {
                LevelSolver.Flood(_playBoard, _width, cell, color);
            }

            _playMoves++;
        }

        private void DrawPlayAndSolve()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_playing ? "Dừng chơi thử" : "Chơi thử"))
                {
                    if (_playing) StopPlay();
                    else StartPlay();
                }

                if (_playing && GUILayout.Button("Chơi lại")) StartPlay();
            }

            _beamWidth = EditorGUILayout.IntSlider("Độ sâu tìm kiếm (beam)", _beamWidth, 20, 3000);

            if (GUILayout.Button("Giải"))
            {
                StopPlay();
                _solution = LevelSolver.Solve(_cells, _width, _palette.Select(c => (int)c).ToList(),
                    (int)_target, _beamWidth);
                if (_solution == null) ShowNotification(new GUIContent("Không tìm thấy lời giải / đã huỷ"));
            }

            if (_playing)
            {
                var won = LevelSolver.IsSolved(_playBoard, (int)_target);
                var lost = !won && _maxMoves > 0 && _playMoves >= _maxMoves;
                EditorGUILayout.HelpBox($"Số nước: {_playMoves}" + (won ? " - THẮNG" : lost ? " - THUA" : ""),
                    MessageType.Info);
            }

            if (_solution == null) return;

            var optimal = _solution.Count == LevelSolver.LowerBound(_cells, (int)_target);
            EditorGUILayout.LabelField($"Lời giải: {_solution.Count} nước" +
                                       (optimal ? " (tối ưu)" : " (có thể chưa ngắn nhất)"));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Xem bước tiếp theo"))
                {
                    if (!_playing) StartPlay();
                    if (_solutionStep < _solution.Count)
                    {
                        var move = _solution[_solutionStep];
                        _brush = move.Color;
                        Tap(move.Cell, move.Color);
                    }
                }

                if (GUILayout.Button($"Áp dụng Par {_solution.Count}, Max {_solution.Count + 2}"))
                {
                    Undo.RecordObject(this, "Apply Moves");
                    _parMoves = _solution.Count;
                    _maxMoves = _solution.Count + 2;
                    hasUnsavedChanges = true;
                }
            }
        }

        private IEnumerable<string> Validate()
        {
            if (_cells.All(c => c == Empty)) yield return "Bàn đang trống.";
            if (!_palette.Contains(_target)) yield return $"Palette không có Target {_target}: không thể thắng.";
            if (LevelSolver.IsSolved(_cells, (int)_target)) yield return "Bàn đã thắng sẵn.";
            if (_solution != null && _maxMoves > 0 && _solution.Count > _maxMoves)
                yield return "Max Moves nhỏ hơn lời giải tìm được.";
        }
    }
}
