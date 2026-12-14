using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColorMatch
{
    public sealed class GameHud : MonoBehaviour
    {
        [Header("Layout - vùng bàn chơi không được che")]
        [SerializeField]
        private RectTransform _topBar;

        [SerializeField]
        private RectTransform _bottomBar;

        [Header("Top")]
        [SerializeField]
        private TextMeshProUGUI _levelText;

        [SerializeField]
        private TextMeshProUGUI _objectiveText;

        [SerializeField]
        private Image _targetIcon;

        [SerializeField]
        private TextMeshProUGUI _movesText;

        [SerializeField]
        private Button _resetButton;

        [Header("Palette")]
        [SerializeField]
        private Transform _paletteContainer;

        [SerializeField]
        private PaletteButton _paletteButtonPrefab;

        [Header("Result")]
        [SerializeField]
        private GameObject _resultPanel;

        [SerializeField]
        private TextMeshProUGUI _resultTitleText;

        [SerializeField]
        private TextMeshProUGUI _resultDetailText;

        [SerializeField]
        private Button _nextButton;

        [SerializeField]
        private Button _retryButton;

        private readonly List<PaletteButton> _paletteButtons = new();

        public event Action<BlockColor> PaletteSelected;
        public event Action ResetClicked;
        public event Action NextClicked;
        public event Action RetryClicked;

        public RectTransform TopBar => _topBar;
        public RectTransform BottomBar => _bottomBar;

        private void Awake()
        {
            _resetButton.onClick.AddListener(() => ResetClicked?.Invoke());
            _nextButton.onClick.AddListener(() => NextClicked?.Invoke());
            _retryButton.onClick.AddListener(() => RetryClicked?.Invoke());
            HideResult();
        }

        public void SetLevel(int levelNumber, bool isHard)
        {
            _levelText.text = isHard ? $"LEVEL {levelNumber}  <color=#FF5A5A>HARD</color>" : $"LEVEL {levelNumber}";
        }

        public void SetObjective(BlockColor target, Sprite targetSprite)
        {
            _objectiveText.text = $"Turn all the blocks into <b>{target}</b>";
            _targetIcon.sprite = targetSprite;
            _targetIcon.enabled = targetSprite != null;
            _targetIcon.preserveAspect = true;
        }

        public void SetMoves(int used, int max, float timeLeft = -1f)
        {
            var moves = max > 0 ? $"Moves {used}/{max}" : $"Moves {used}";
            _movesText.text = timeLeft >= 0f ? $"{moves}   Time {Mathf.CeilToInt(timeLeft)}s" : moves;
        }

        public void BuildPalette(IReadOnlyList<BlockColor> palette, Func<BlockColor, Sprite> spriteProvider)
        {
            foreach (var button in _paletteButtons)
                if (button != null)
                    Destroy(button.gameObject);

            _paletteButtons.Clear();

            for (var i = 0; i < palette.Count; i++)
            {
                var button = Instantiate(_paletteButtonPrefab, _paletteContainer);
                button.Setup(palette[i], spriteProvider(palette[i]), i + 1);
                button.Clicked += b => PaletteSelected?.Invoke(b.Color);
                _paletteButtons.Add(button);
            }
        }

        public void SetSelectedColor(BlockColor color)
        {
            foreach (var button in _paletteButtons)
                button.SetSelected(button.Color == color);
        }

        public void ShowResult(bool isWin, int stars, int moves, bool hasNextLevel)
        {
            _resultPanel.SetActive(true);
            _resultTitleText.text = isWin ? "LEVEL COMPLETE!" : "OUT OF MOVES";
            _resultDetailText.text = isWin
                ? $"Stars {stars}/3\n{moves} moves"
                : "Try again!";

            _nextButton.gameObject.SetActive(isWin && hasNextLevel);
            _retryButton.gameObject.SetActive(true);
        }

        public void HideResult()
        {
            _resultPanel.SetActive(false);
        }

        public void GetReservedScreenHeight(out float top, out float bottom)
        {
            var corners = new Vector3[4];

            top = 0f;
            if (_topBar != null)
            {
                _topBar.GetWorldCorners(corners);
                top = Mathf.Max(0f, Screen.height - corners[0].y);
            }

            bottom = 0f;
            if (_bottomBar != null)
            {
                _bottomBar.GetWorldCorners(corners);
                bottom = Mathf.Max(0f, corners[1].y);
            }
        }
    }
}
