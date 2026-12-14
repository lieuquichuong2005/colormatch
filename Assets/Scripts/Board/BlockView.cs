using System.Threading;
using Cysharp.Threading.Tasks;
using QuiChuong2005;
using Unity.Android.Gradle.Manifest;
using UnityEngine;

namespace ColorMatch
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class BlockView : MonoBehaviour, IPoolable
    {
        [Inject]
        private IAudioService _audioService;

        [SerializeField]
        private SpriteRenderer _renderer;

        private Vector3 _baseScale = Vector3.one;
        private float _targetSize = 1f;

        public SpriteRenderer Renderer => _renderer;

        private void Reset()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        private void Awake()
        {
            ServiceLocator.Instance.Resolve(this);

            if (_renderer == null)
                _renderer = GetComponent<SpriteRenderer>();
        }

        public void Setup(Sprite sprite, float targetSize, int sortingOrder)
        {
            _targetSize = targetSize;
            _renderer.sortingOrder = sortingOrder;
            SetSprite(sprite);
        }

        public void SetSprite(Sprite sprite)
        {
            _renderer.sprite = sprite;

            if (sprite == null)
            {
                _baseScale = Vector3.one;
            }
            else
            {
                var size = sprite.bounds.size;
                var scale = _targetSize / Mathf.Max(size.x, size.y, 0.0001f);
                _baseScale = new Vector3(scale, scale, 1f);
            }

            transform.localScale = _baseScale;
        }

        public async UniTask PopAsync(float duration, CancellationToken token)
        {
            _audioService.PlaySfx(Audio.Ting);
            var elapsed = 0f;
            while (elapsed < duration)
            {
                if (token.IsCancellationRequested || this == null)
                    return;

                elapsed += Time.deltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                var factor = t < 0.4f
                    ? Mathf.Lerp(1f, 0.75f, t / 0.4f)
                    : t < 0.8f
                        ? Mathf.Lerp(0.75f, 1.08f, (t - 0.4f) / 0.4f)
                        : Mathf.Lerp(1.08f, 1f, (t - 0.8f) / 0.2f);

                transform.localScale = _baseScale * factor;
                await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow();
            }

            if (this != null)
                transform.localScale = _baseScale;
        }

        public void OnSpawned()
        {
            transform.localScale = _baseScale;
        }

        public void OnDespawned()
        {
            _renderer.sprite = null;
        }
    }
}