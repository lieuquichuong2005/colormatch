using System;
using System.IO;
using QuiChuong2005;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ColorMatch.EditorTools
{
    public static partial class ColorMatchSetup
    {
        private const string MenuRoot = "Tools/ColorMatch/";
        private const string LogPrefix = "<color=#7FD4D6>[ColorMatch Setup]</color> ";

        private const string BlockImagesDir = "Assets/Images/Block";
        private const string LevelSceneImagesDir = "Assets/Images/LevelScene";
        private const string BackgroundSpritePath = "Assets/Images/Bg/BG.png";
        private const string FrameSpritePath = LevelSceneImagesDir + "/Frame.png";
        private const string ButtonSpritePath = LevelSceneImagesDir + "/Butt.png";
        private const string ReplayIconPath = LevelSceneImagesDir + "/Icon_Replay.png";
        private const string CellSpriteAPath = LevelSceneImagesDir + "/Tile1.png";
        private const string CellSpriteBPath = LevelSceneImagesDir + "/Tile2.png";

        private const string ConfigsDir = "Assets/Configs";
        private const string TilesDir = ConfigsDir + "/Tiles";
        private const string AudioConfigDir = ConfigsDir + "/Audio";
        private const string GameConfigPath = ConfigsDir + "/GameConfig.asset";
        private const string BlockTileSetPath = ConfigsDir + "/BlockTileSet.asset";
        private const string LevelCatalogPath = ConfigsDir + "/LevelCatalog.asset";
        private const string DialogCatalogPath = ConfigsDir + "/DialogCatalog.asset";
        private const string AudioLibraryPath = AudioConfigDir + "/AudioLibrary.asset";
        private const string TilePaletteName = "BlockPalette";
        private const string TilePalettePath = TilesDir + "/" + TilePaletteName + ".prefab";

        private const string PrefabsDir = "Assets/Prefabs";
        private const string LevelsDir = PrefabsDir + "/Levels";
        private const string BlockViewPrefabPath = PrefabsDir + "/Board/BlockView.prefab";
        private const string BoardCellPrefabPath = PrefabsDir + "/Board/BoardCell.prefab";
        private const string PaletteButtonPrefabPath = PrefabsDir + "/UI/PaletteButton.prefab";
        private const string BootstrapPrefabPath = PrefabsDir + "/Service/Bootstrap.prefab";
        private const string SplashScenePrefabPath = PrefabsDir + "/Scenes/SplashScene.prefab";
        private const string LevelScenePrefabPath = PrefabsDir + "/Scenes/LevelScene.prefab";

        private const string ScenesDir = "Assets/Scenes";
        private const string SplashScenePath = ScenesDir + "/SplashScene.unity";
        private const string LevelScenePath = ScenesDir + "/LevelScene.unity";

        private static bool _isRunning;

        [MenuItem(MenuRoot + "Setup Game", priority = 0)]
        private static void SetupGameMenu()
        {
            Run(modifyExistingScenes: true, forcePrefabs: false);
        }

        [MenuItem(MenuRoot + "Setup Game (Force Rebuild Prefabs)", priority = 1)]
        private static void SetupGameForceMenu()
        {
            if (!EditorUtility.DisplayDialog("ColorMatch Setup",
                    "Tạo lại các prefab Block/Cell/PaletteButton/Bootstrap/SplashScene/LevelScene từ đầu?\n" +
                    "Chỉnh sửa tay trên các prefab này sẽ mất (config, level, scene không bị ảnh hưởng).",
                    "Rebuild", "Huỷ"))
                return;

            Run(modifyExistingScenes: true, forcePrefabs: true);
        }

        public static void Run(bool modifyExistingScenes, bool forcePrefabs)
        {
            if (_isRunning)
                return;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning(LogPrefix + "Thoát Play mode trước khi chạy Setup.");
                return;
            }

            _isRunning = true;
            EnsureTmpEssentials(() =>
            {
                try
                {
                    RunInternal(modifyExistingScenes, forcePrefabs);
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    Debug.LogError(LogPrefix + "Setup thất bại - xem lỗi phía trên.");
                }
                finally
                {
                    _isRunning = false;
                    EditorUtility.ClearProgressBar();
                }
            });
        }

        private static void RunInternal(bool modifyExistingScenes, bool forcePrefabs)
        {
            Progress("Folders", 0.05f);
            EnsureFolders();

            Progress("Sprites", 0.1f);
            ConfigureSprites();

            Progress("Tiles", 0.2f);
            var tiles = EnsureBlockTiles();
            var tileSet = EnsureBlockTileSet(tiles);
            EnsureTilePalette(tiles);

            Progress("Configs", 0.35f);
            var gameConfig = EnsureGameConfig(tileSet);
            var audioLibrary = EnsureAudioLibrary();
            var dialogCatalog = EnsureDialogCatalog();

            Progress("Levels", 0.45f);
            EnsureSampleLevels(tiles);
            var levelCatalog = SyncLevelCatalog();

            Progress("Prefabs", 0.6f);
            var prefabs = EnsurePrefabs(gameConfig, audioLibrary, dialogCatalog, levelCatalog, forcePrefabs);

            Progress("Scenes", 0.8f);
            EnsureScene(SplashScenePath, prefabs.SplashScene, typeof(SplashScene), modifyExistingScenes);
            EnsureScene(LevelScenePath, prefabs.LevelScene, typeof(LevelScene), modifyExistingScenes);
            EnsureBuildSettings();

            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Hoàn tất. Mở Assets/Scenes/SplashScene.unity rồi bấm Play. " +
                      "Vẽ level: mở prefab trong Assets/Prefabs/Levels + Window > 2D > Tile Palette ('BlockPalette').");
        }

        [InitializeOnLoadMethod]
        private static void AutoSetupOnLoad()
        {
            if (Application.isBatchMode)
                return;

            EditorApplication.delayCall += TryAutoSetup;
        }

        private static void TryAutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryAutoSetup;
                return;
            }

            if (File.Exists(GameConfigPath) && File.Exists(BootstrapPrefabPath))
                return;

            const string sessionKey = "ColorMatch.AutoSetupRan";
            if (SessionState.GetBool(sessionKey, false))
                return;

            SessionState.SetBool(sessionKey, true);
            Debug.Log(LogPrefix + "Chưa có config - tự chạy Setup (scene đã tồn tại sẽ không bị sửa, " +
                      "dùng menu Tools > ColorMatch > Setup Game để cập nhật scene).");
            Run(modifyExistingScenes: false, forcePrefabs: false);
        }

        private static void EnsureTmpEssentials(Action next, int attempt = 0)
        {
            if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0)
            {
                next();
                return;
            }

            if (attempt == 0)
                new TMPInstaller().Install();

            if (attempt > 200)
            {
                Debug.LogWarning(LogPrefix + "Chưa thấy TMP Essential Resources - vẫn tiếp tục (Window > TextMeshPro > Import TMP Essential Resources).");
                next();
                return;
            }

            EditorApplication.delayCall += () => EnsureTmpEssentials(next, attempt + 1);
        }

        private static void EnsureFolders()
        {
            foreach (var dir in new[]
                     {
                         ConfigsDir, TilesDir, AudioConfigDir, LevelsDir,
                         PrefabsDir + "/Board", PrefabsDir + "/UI", PrefabsDir + "/Service", PrefabsDir + "/Scenes",
                         ScenesDir,
                     })
                EnsureFolder(dir);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
                EnsureFolder(parent);

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static T LoadOrCreateAsset<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (!created)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            Log($"Tạo {path}");
            return asset;
        }

        private static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                Debug.LogWarning(LogPrefix + $"Không tìm thấy {typeof(T).Name} tại {path}.");

            return asset;
        }

        internal static void SetField(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var property = FindProperty(so, fieldName);
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetField(Object target, string fieldName, float value)
        {
            var so = new SerializedObject(target);
            FindProperty(so, fieldName).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetField(Object target, string fieldName, bool value)
        {
            var so = new SerializedObject(target);
            FindProperty(so, fieldName).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty FindProperty(SerializedObject so, string fieldName)
        {
            return so.FindProperty(fieldName) ?? throw new InvalidOperationException(
                $"Không tìm thấy field '{fieldName}' trên {so.targetObject.GetType().Name}.");
        }

        private static void Progress(string step, float value)
        {
            EditorUtility.DisplayProgressBar("ColorMatch Setup", step, value);
        }

        private static void Log(string message)
        {
            Debug.Log(LogPrefix + message);
        }

        private sealed class PreviewSceneScope : IDisposable
        {
            public Scene Scene { get; } = EditorSceneManager.NewPreviewScene();

            public GameObject CreateRoot(string name, params Type[] components)
            {
                var go = new GameObject(name, components);
                SceneManager.MoveGameObjectToScene(go, Scene);
                return go;
            }

            public void Dispose()
            {
                EditorSceneManager.ClosePreviewScene(Scene);
            }
        }
    }
}
