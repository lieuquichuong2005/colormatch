using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColorMatch
{
    public sealed class PaletteButton : MonoBehaviour
    {
        [SerializeField]
        private Button _button;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private GameObject _selectedMarker;

        [SerializeField]
        private TextMeshProUGUI _hotkeyText;

        [SerializeField]
        private float _selectedScale = 1.15f;

        public event Action<PaletteButton> Clicked;

        public BlockColor Color { get; private set; }

        private void Awake()
        {
            _button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Setup(BlockColor color, Sprite sprite, int hotkey)
        {
            Color = color;
            _icon.sprite = sprite;
            _icon.enabled = sprite != null;
            _icon.preserveAspect = true;

            if (_hotkeyText != null)
                _hotkeyText.text = hotkey.ToString();

            SetSelected(false);
        }

        public void SetSelected(bool selected)
        {
            if (_selectedMarker != null)
                _selectedMarker.SetActive(selected);

            transform.localScale = Vector3.one * (selected ? _selectedScale : 1f);
        }
    }
}
