using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using QuiChuong2005;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ColorMatch
{
    public sealed class LevelScene : MonoBehaviour
    {
        [Serializable]
        public class TargetIconByColor
        {
            public BlockColor BlockColor;
            public Sprite Icon;
        }

        [Inject]
        private IGameConfig _config;

        [Inject]
        private ILevelLoaderService _levelLoader;

        [Inject]
        private ILevelDataService _levelData;

        [Inject]
        private IAudioService _audio;

        [Inject]
        private IAudioLibrary<Audio> _audioLibrary;

        [Inject]
        private IPoolService _pool;

        [SerializeField]
        private Camera _camera;

        [SerializeField]
        private Transform _levelRoot;

        [SerializeField]
        private BoardView _boardView;

        [SerializeField]
        private GameHud _hud;

        [SerializeField, Range(0f, 0.2f), Tooltip("Lề quanh bàn chơi, tính theo % chiều rộng màn hình")]
        private float _boardPaddingRatio = 0.04f;

        [SerializeField]
        private List<TargetIconByColor> _targetIcons;

        private LoadedLevel _level;
        private BoardModel _board;
        private BlockColor _selectedColor;
        private int _moves;
        private float _timeLeft = -1f;
        private int _shownSeconds = -1;
        private bool _isReady;
        private bool _isBusy;
        private bool _isFinished;
        private CancellationTokenSource _moveCts;

        private IColorMatchLevelConfig LevelConfig => _level.Config;

        private void Awake()
        {
            if (BootstrapBase.Current == null || !BootstrapBase.Current.IsInitialized)
            {
                Debug.Log("[LevelScene] Chưa khởi tạo service - chuyển về SplashScene.");
                enabled = false;
                SceneManager.LoadScene(0);
                return;
            }

            ServiceLocator.Instance.Resolve(this);

            if (_camera == null)
                _camera = Camera.main;

            _boardView.Initialize(_pool, _config);

            _hud.PaletteSelected += OnPaletteSelected;
            _hud.ResetClicked += OnResetClicked;
            _hud.RetryClicked += OnResetClicked;
            _hud.NextClicked += OnNextClicked;
        }

        private void Start()
        {
            if (enabled && _audioLibrary.TryGetClip(Audio.Bgm_gameplay, out _))
                _audio.PlayMusicAsync(Audio.Bgm_gameplay).Forget();
        }

        private void PlaySfx(Audio id)
        {
            if (_audioLibrary.TryGetClip(id, out _))
                _audio.PlaySfx(id);
        }

        private void OnDestroy()
        {
            CancelMove();

            if (_hud == null)
                return;

            _hud.PaletteSelected -= OnPaletteSelected;
            _hud.ResetClicked -= OnResetClicked;
            _hud.RetryClicked -= OnResetClicked;
            _hud.NextClicked -= OnNextClicked;
        }

        public UniTask SetupAsync(int levelIndex)
        {
            LoadLevel(levelIndex);
            return UniTask.CompletedTask;
        }

        public void LoadLevel(int index)
        {
            CancelMove();
            _boardView.Clear();
            _levelLoader.Unload(_level);

            _level = _levelLoader.Load(index, _levelRoot);

            _hud.SetLevel(index + 1, LevelConfig.IsHardLevel);
            if (TryGetTargetIcon(LevelConfig.TargetColor, out var targetIcon))
            {
                _hud.SetObjective(targetIcon);
            }

            _hud.BuildPalette(LevelConfig.Palette, GetSprite);

            _board = _level.InitialBoard.Clone();
            _boardView.Build(_board, _level.Tilemap);

            _selectedColor = LevelConfig.Palette.Count > 0 ? LevelConfig.Palette[0] : LevelConfig.TargetColor;
            ResetState();

            _isReady = true;
        }

        private void RestartLevel()
        {
            CancelMove();
            _board = _level.InitialBoard.Clone();
            _boardView.Refresh(_board);
            ResetState();
        }

        private void ResetState()
        {
            _moves = 0;
            _isBusy = false;
            _isFinished = false;
            _timeLeft = LevelConfig.TimeLimit > 0f ? LevelConfig.TimeLimit : -1f;
            _shownSeconds = -1;

            _hud.HideResult();
            _hud.SetSelectedColor(_selectedColor);
            UpdateMovesText();
        }

        private void Update()
        {
            if (!_isReady)
                return;

            UpdateTimer();
            HandleKeyboard();
            HandlePointer();
        }

        private void LateUpdate()
        {
            if (!_isReady)
                return;

            _hud.GetReservedScreenHeight(out var top, out var bottom);
            BoardCameraFitter.Fit(_camera, _boardView.WorldBounds, top, bottom, _boardPaddingRatio);
        }

        private void UpdateTimer()
        {
            if (_timeLeft < 0f || _isFinished)
                return;

            _timeLeft = Mathf.Max(0f, _timeLeft - Time.deltaTime);

            var seconds = Mathf.CeilToInt(_timeLeft);
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                UpdateMovesText();
            }

            if (_timeLeft <= 0f && !_isBusy)
                Lose();
        }

        private void HandleKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.rKey.wasPressedThisFrame)
            {
                OnResetClicked();
                return;
            }

            var palette = LevelConfig.Palette;
            for (var i = 0; i < palette.Count && i < 9; i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                {
                    OnPaletteSelected(palette[i]);
                    return;
                }
            }
        }

        private void HandlePointer()
        {
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame)
                return;

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                return;

            var screen = (Vector3)pointer.position.ReadValue();
            screen.z = Mathf.Abs(_camera.transform.position.z - _boardView.transform.position.z);
            var world = _camera.ScreenToWorldPoint(screen);

            if (_boardView.TryGetCell(world, out var cell))
                OnCellTapped(cell);
        }

        private void OnCellTapped(Vector2Int cell)
        {
            if (_isBusy || _isFinished || !_board.TryGetColor(cell, out var color) || color == _selectedColor)
                return;

            var waves = _board.FloodFill(cell, _selectedColor);
            _moves++;
            UpdateMovesText();
            PlaySfx(Audio.Pop);

            _moveCts = new CancellationTokenSource();
            PlayMoveAsync(waves, _selectedColor, _moveCts.Token).Forget();
        }

        private async UniTaskVoid PlayMoveAsync(List<List<Vector2Int>> waves, BlockColor color, CancellationToken token)
        {
            _isBusy = true;
            await _boardView.PlayFillAsync(waves, color, token);

            if (token.IsCancellationRequested)
                return;

            _isBusy = false;
            CheckResult();
        }

        private void CheckResult()
        {
            if (_board.IsUniform(LevelConfig.TargetColor))
                Win();
            else if ((LevelConfig.MaxMoves > 0 && _moves >= LevelConfig.MaxMoves) || _timeLeft == 0f)
                Lose();
        }

        private void Win()
        {
            _isFinished = true;

            var stars = CalculateStars();
            var score = 1000 + Mathf.Max(0, LevelConfig.MaxMoves - _moves) * 100;
            _levelData.CompleteLevel(_level.Index, stars, score);

            PlaySfx(Audio.LevelCompleted);
            _hud.ShowResult(true, stars, _moves, _level.Index + 1 < _levelLoader.LevelCount);
        }

        private void Lose()
        {
            _isFinished = true;
            // PlaySfx(Audio.SFX_Lose);
            _hud.ShowResult(false, 0, _moves, false);
        }

        private int CalculateStars()
        {
            var par = LevelConfig.ParMoves;
            if (par <= 0 || _moves <= par)
                return 3;

            var max = LevelConfig.MaxMoves > par ? LevelConfig.MaxMoves : par * 2;
            return _moves <= par + (max - par) / 2 ? 2 : 1;
        }

        private void OnPaletteSelected(BlockColor color)
        {
            PlaySfx(Audio.Pop);
            _selectedColor = color;
            _hud.SetSelectedColor(color);
        }

        private void OnResetClicked()
        {
            PlaySfx(Audio.Pop);
            RestartLevel();
        }

        private void OnNextClicked()
        {
            PlaySfx(Audio.Pop);

            var next = _level.Index + 1;
            if (next < _levelLoader.LevelCount)
                LoadLevel(next);
        }

        private void UpdateMovesText()
        {
            _hud.SetMoves(_moves, LevelConfig.MaxMoves);
        }

        private Sprite GetSprite(BlockColor color)
        {
            return _config.TryGetBlockSprite(color, out var sprite) ? sprite : null;
        }

        private void CancelMove()
        {
            _moveCts?.Cancel();
            _moveCts?.Dispose();
            _moveCts = null;
            _isBusy = false;
        }

        private bool TryGetTargetIcon(BlockColor color, out Sprite targetIcon)
        {
            foreach (var config in _targetIcons)
            {
                if (config.BlockColor == color)
                {
                    targetIcon = config.Icon;
                    return true;
                }
            }

            targetIcon = null;
            return false;
        }

        [Button]
        private void AutoCreateTargetIconConfig()
        {
#if UNITY_EDITOR
            const string folder = "Assets/Images/LevelScene/Target-Icon";

            if (!AssetDatabase.IsValidFolder(folder))
            {
                Debug.LogError($"Không tìm thấy thư mục: {folder}", this);
                return;
            }

            var sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

            foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null)
                    sprites[Path.GetFileNameWithoutExtension(path)] = sprite;
            }

            Undo.RecordObject(this, "Auto Create Target Icon Config");
            _targetIcons.Clear();

            foreach (BlockColor color in Enum.GetValues(typeof(BlockColor)))
            {
                if (!sprites.TryGetValue(color.ToString(), out var sprite))
                    Debug.LogWarning($"Thiếu sprite cho {color} trong {folder}", this);

                _targetIcons.Add(new TargetIconByColor() { BlockColor = color, Icon = sprite });
            }

            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssets();
#endif
        }
    }
}