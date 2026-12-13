using System.Threading;
using Cysharp.Threading.Tasks;
using QuiChuong2005;
using UnityEngine;

namespace ColorMatch
{
    public sealed class Bootstrap : BootstrapBase
    {
        [Header("Configs")]
        [SerializeField]
        private GameConfig _gameConfig;

        [SerializeField]
        private AudioLibrary _audioLibrary;

        [SerializeField]
        private DialogCatalogSO _dialogCatalog;

        [SerializeField]
        private LevelCatalogSO _levelCatalog;

        [Header("Scene")]
        [SerializeField, Tooltip("Transition dùng khi chuyển scene (con của Bootstrap nên sống xuyên scene)")]
        private SceneTransitionView _sceneTransition;

        protected override UniTask RegisterServicesAsync(ServiceLocator locator, CancellationToken token)
        {
            if (_gameConfig == null || _audioLibrary == null || _dialogCatalog == null || _levelCatalog == null)
                throw new System.InvalidOperationException(
                    "Bootstrap prefab thiếu config (GameConfig/AudioLibrary/DialogCatalog/LevelCatalog) - chạy Tools > ColorMatch > Setup Game.");

            locator.Register<IGameConfig>(_gameConfig);

            locator.Register<ISceneService>(new SceneService());
            if (_sceneTransition != null)
                locator.Register<ISceneTransition>(_sceneTransition);

            var audioService = new AudioService();
            audioService.RegisterLibrary(_audioLibrary);
            locator.Register<IAudioService>(audioService);
            locator.Register<IAudioLibrary<global::Audio>>(_audioLibrary);

            var canvasService = new CanvasService();
            locator.Register<ICanvasService>(canvasService);
            locator.Register<IDialogService>(new DialogService(canvasService, _dialogCatalog.Dialogs));
            locator.Register<INotifyService>(new NotifyService(canvasService));

            locator.Register<IPoolService>(new PoolService());

            var dataService = new DataService(
                new FileDataStorage(new PersistentDataPathProvider()),
                new JsonDataSerializer());
            locator.Register<IDataService>(dataService);

            var levelDataService = new LevelDataService(_levelCatalog, dataService);
            locator.Register<ILevelDataService>(levelDataService);

            var tilemapReader = new TilemapReader();
            locator.Register<ITilemapReader>(tilemapReader);

            locator.Register<ILevelLoaderService>(new LevelLoaderService(levelDataService, tilemapReader, _gameConfig));

            return UniTask.CompletedTask;
        }
    }
}
