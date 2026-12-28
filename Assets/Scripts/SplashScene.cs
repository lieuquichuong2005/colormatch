using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using QuiChuong2005;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ColorMatch
{
    [DefaultExecutionOrder(-20000)]
    public sealed class SplashScene : MonoBehaviour
    {
        [SerializeField]
        private Bootstrap _bootstrapPrefab;

        [SerializeField]
        private TextMeshProUGUI _loadingText;

        // [SerializeField]
        // private Button _retryButton;

        [SerializeField, Tooltip("Số giây giữa mỗi lần đổi số chấm")]
        private float _dotIntervalSeconds = 0.4f;

        [SerializeField, Tooltip("Số chấm tối đa trước khi lặp lại")]
        private int _maxDotCount = 3;

        private BootstrapBase _bootstrap;
        private string _baseMessage = "Loading";
        private CancellationTokenSource _dotCts;
        private CancellationTokenSource _lifetimeCts;

        private void Awake()
        {
            _lifetimeCts = new CancellationTokenSource();

            _bootstrap = BootstrapBase.Current != null
                ? BootstrapBase.Current
                : Instantiate(_bootstrapPrefab);

            // if (_retryButton != null)
            // {
            //     _retryButton.gameObject.SetActive(false);
            //     _retryButton.onClick.AddListener(() => StartFlowAsync().Forget());
            // }
        }

        private void OnEnable()
        {
            if (_bootstrap != null)
                _bootstrap.OnError += HandleError;
        }

        private void OnDisable()
        {
            if (_bootstrap != null)
                _bootstrap.OnError -= HandleError;
        }

        private void OnDestroy()
        {
            StopDotAnimation();
            _lifetimeCts.Cancel();
            _lifetimeCts.Dispose();
        }

        private void Start()
        {
            Application.runInBackground = true;

            StartFlowAsync().Forget();
        }

        private async UniTaskVoid StartFlowAsync()
        {
            var token = _lifetimeCts.Token;

            // if (_retryButton != null)
            //     _retryButton.gameObject.SetActive(false);

            StartDotAnimation("Loading");
            var startTime = Time.realtimeSinceStartup;

            await _bootstrap.RunAsync();

            if (token.IsCancellationRequested || !_bootstrap.IsInitialized)
                return;

            try
            {
                var locator = ServiceLocator.Instance;
                var config = locator.Get<IGameConfig>();
                Application.targetFrameRate = config.TargetFrameRate;

                var remaining = config.MinSplashSeconds - (Time.realtimeSinceStartup - startTime);
                if (remaining > 0f)
                    await UniTask.Delay(TimeSpan.FromSeconds(remaining), cancellationToken: token);

                var levelIndex = ResolveStartLevelIndex(locator);
                // _baseMessage = $"Level {levelIndex + 1}";

                var sceneService = locator.Get<ISceneService>();
                if (locator.TryGet<ISceneTransition>(out var transition))
                {
                    await sceneService.LoadSceneWithTransitionAsync<LevelScene>(
                        config.LevelSceneName, transition, scene => scene.SetupAsync(levelIndex));
                }
                else
                {
                    await sceneService.LoadSceneAsync<LevelScene>(
                        config.LevelSceneName, scene => scene.SetupAsync(levelIndex));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                HandleError(ex.Message);
            }
        }

        private void HandleError(string message)
        {
            if (this == null)
                return;

            StopDotAnimation();

            if (_loadingText != null)
                _loadingText.text = $"<color=#FF6B6B>Error</color>\n<size=60%>{message}</size>";

            // if (_retryButton != null)
            //     _retryButton.gameObject.SetActive(true);
        }

        private void StartDotAnimation(string message)
        {
            StopDotAnimation();
            _baseMessage = message;
            _dotCts = new CancellationTokenSource();
            AnimateDotsAsync(_dotCts.Token).Forget();
        }

        private void StopDotAnimation()
        {
            _dotCts?.Cancel();
            _dotCts?.Dispose();
            _dotCts = null;
        }

        private async UniTaskVoid AnimateDotsAsync(CancellationToken token)
        {
            var dotCount = 0;

            while (!token.IsCancellationRequested)
            {
                if (_loadingText != null)
                    _loadingText.text = _baseMessage + new string('.', dotCount);

                dotCount = (dotCount + 1) % (_maxDotCount + 1);

                var cancelled = await UniTask.Delay(TimeSpan.FromSeconds(_dotIntervalSeconds),
                    cancellationToken: token).SuppressCancellationThrow();
                if (cancelled)
                    return;
            }
        }

        private int ResolveStartLevelIndex(ServiceLocator serviceLocator)
        {
#if UNITY_EDITOR
            if (LevelEditorPlay.TryConsume(out var levelPrefab))
            {
                var allLevel = serviceLocator.Get<ILevelDataService>().GetAllLevelInfo();
                foreach (var levelInfo in allLevel)
                {
                    if (levelInfo.Prefab == levelPrefab)
                    {
                        return levelInfo.Index;
                    }

                    Debug.LogWarning($"[Splash] Prefab '{levelPrefab.name}' chưa nằm trong LevelCatalog - " +
                                     "chơi theo tiến trình bình thường.");
                }
            }
#endif
            return serviceLocator.Get<ILevelLoaderService>().GetResumeLevelIndex();
        }
    }
}