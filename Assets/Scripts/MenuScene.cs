using System;
using System.Threading;
using ColorMatch;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using QuiChuong2005;
using UnityEngine;
using UnityEngine.UI;

public class MenuScene : MonoBehaviour
{
    [Inject]
    private IAudioService _audioService;

    [Inject]
    private ISceneService _sceneService;

    [Inject]
    private IDialogService _dialogService;

    [Inject]
    private ILevelDataService _levelDataService;

    [Inject]
    private ILevelLoaderService _levelLoaderService;

    [SerializeField]
    private Button _settingButon;

    [SerializeField]
    private Button _tapToPlayButton;

    [SerializeField]
    private RectTransform _rectEffect;

    private CanvasGroup _playGroup;
    private Vector3 _baseScale;

    private Tween _scaleTween;
    private Tween _floatTween;
    private Tween _fadeTween;
    private CancellationTokenSource _idleCts;
    private bool _isStarting;

    private void Awake()
    {
        ServiceLocator.Instance.Resolve(this);

        _baseScale = _rectEffect.localScale;

        if (!_rectEffect.TryGetComponent(out _playGroup))
            _playGroup = _rectEffect.gameObject.AddComponent<CanvasGroup>();
    }

    private void Start()
    {
        _idleCts = new CancellationTokenSource();
        PlayIdleEffect(_idleCts.Token).Forget();
    }

    private void OnDestroy() => KillEffects();

    public void OnSettingButtonPressed()
    {
        if (_isStarting) return;

        _audioService.PlaySfx(Audio.Ting);
        _ = ShowSettingDialog();
    }

    public void OnTapToPlayButtonPressed()
    {
        if (_isStarting) return;
        _isStarting = true;

        _audioService.PlaySfx(Audio.Ting);
        _ = StartGame(this.GetCancellationTokenOnDestroy());
    }

    private async UniTask ShowSettingDialog()
    {
    }

    private async UniTaskVoid StartGame(CancellationToken token)
    {
        KillEffects();
        _playGroup.alpha = 1f;
        _rectEffect.localRotation = Quaternion.identity;

        _scaleTween = Link(DOTween.Sequence()
            .Append(_rectEffect.DOScale(_baseScale * 0.85f, 0.08f))
            .Append(_rectEffect.DOScale(_baseScale * 1.25f, 0.15f).SetEase(Ease.OutBack))
            .Append(_rectEffect.DOScale(_baseScale * 1.6f, 0.25f).SetEase(Ease.InQuad))
            .Join(_playGroup.DOFade(0f, 0.25f)));

        await Wait(_scaleTween, token);

        var levelIndex = _levelLoaderService.GetResumeLevelIndex();
        _ = _sceneService.LoadSceneAsync<LevelScene>(nameof(LevelScene),
            scene => scene.SetupAsync(levelIndex));
    }

    private async UniTaskVoid PlayIdleEffect(CancellationToken token)
    {
        _rectEffect.localScale = Vector3.zero;
        _playGroup.alpha = 0f;

        // Trôi lên xuống
        _floatTween = Link(_rectEffect.DOAnchorPosY(_rectEffect.anchoredPosition.y + 12f, 1.1f)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo));

        await UniTask.Delay(TimeSpan.FromSeconds(0.3f),
            delayType: DelayType.UnscaledDeltaTime, cancellationToken: token);

        // Bật ra
        _fadeTween = Link(_playGroup.DOFade(1f, 0.3f));
        _scaleTween = Link(_rectEffect.DOScale(_baseScale, 0.5f).SetEase(Ease.OutBack, 2.5f));
        await Wait(_scaleTween, token);

        while (!token.IsCancellationRequested)
        {
            // Thở nhẹ 2 nhịp
            _scaleTween = Link(_rectEffect.DOScale(_baseScale * 1.07f, 0.6f)
                .SetEase(Ease.InOutSine)
                .SetLoops(4, LoopType.Yoyo));
            await Wait(_scaleTween, token);
        }
    }

    private T Link<T>(T tween) where T : Tween =>
        tween.SetUpdate(true).SetLink(_rectEffect.gameObject);

    private static UniTask Wait(Tween tween, CancellationToken token) =>
        UniTask.WaitWhile(() => tween.IsActive(), cancellationToken: token);

    private void KillEffects()
    {
        _idleCts?.Cancel();
        _idleCts?.Dispose();
        _idleCts = null;

        _scaleTween?.Kill();
        _floatTween?.Kill();
        _fadeTween?.Kill();
    }
}