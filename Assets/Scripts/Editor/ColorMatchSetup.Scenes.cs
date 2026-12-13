using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ColorMatch.EditorTools
{
    public static partial class ColorMatchSetup
    {
        private static readonly HashSet<string> ReplaceableComponents = new()
        {
            "Transform", "RectTransform", "Camera", "AudioListener", "UniversalAdditionalCameraData",
            "EventSystem", "InputSystemUIInputModule", "StandaloneInputModule",
            "Canvas", "CanvasScaler", "GraphicRaycaster",
        };

        private static void EnsureScene(string path, GameObject scenePrefab, Type controllerType, bool modifyExisting)
        {
            if (scenePrefab == null)
                return;

            var prefabPath = AssetDatabase.GetAssetPath(scenePrefab);
            var prefabGuid = AssetDatabase.AssetPathToGUID(prefabPath);
            var exists = File.Exists(path);

            if (exists && File.ReadAllText(path).Contains(prefabGuid))
                return;

            if (exists && !modifyExisting)
            {
                Debug.LogWarning(LogPrefix + $"{path} chưa chứa prefab {scenePrefab.name} - bấm Tools > ColorMatch > Setup Game để thêm vào.");
                return;
            }

            var scene = SceneManager.GetSceneByPath(path);
            var openedHere = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                try
                {
                    scene = exists
                        ? EditorSceneManager.OpenScene(path, OpenSceneMode.Additive)
                        : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    openedHere = true;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(LogPrefix + $"Không mở/tạo được {path}: {ex.Message}. " +
                                     "Lưu scene Untitled đang mở rồi chạy lại Setup.");
                    return;
                }
            }

            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (IsReplaceable(root, controllerType))
                    {
                        Log($"{path}: thay '{root.name}' (chỉ có Camera/EventSystem/Canvas mặc định) bằng prefab {scenePrefab.name}");
                        Object.DestroyImmediate(root);
                    }
                    else
                    {
                        Debug.LogWarning(LogPrefix + $"{path}: giữ nguyên '{root.name}' - nếu trùng Camera/EventSystem với prefab {scenePrefab.name} thì xoá bớt.", root);
                    }
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(scenePrefab, scene);
                instance.transform.SetAsFirstSibling();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, path);
                Log($"{(exists ? "Cập nhật" : "Tạo")} scene {path}");
            }
            finally
            {
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool IsReplaceable(GameObject go, Type controllerType)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                return false;

            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null)
                    return false;

                var type = component.GetType();
                if (type != controllerType && !ReplaceableComponents.Contains(type.Name))
                    return false;
            }

            foreach (Transform child in go.transform)
                if (!IsReplaceable(child.gameObject, controllerType))
                    return false;

            return true;
        }

        private static void EnsureBuildSettings()
        {
            var wanted = new[] { SplashScenePath, LevelScenePath }.Where(File.Exists).ToList();
            var current = EditorBuildSettings.scenes.ToList();

            var ordered = wanted
                .Select(path => current.FirstOrDefault(scene => scene.path == path) ??
                                new EditorBuildSettingsScene(path, true))
                .Concat(current.Where(scene => !wanted.Contains(scene.path)))
                .ToArray();

            var changed = !ordered.Select(scene => scene.path).SequenceEqual(current.Select(scene => scene.path));
            foreach (var scene in ordered.Where(scene => wanted.Contains(scene.path) && !scene.enabled))
            {
                scene.enabled = true;
                changed = true;
            }

            if (!changed)
                return;

            EditorBuildSettings.scenes = ordered;
            Log("Build Settings: " + string.Join(", ", ordered.Select(scene => Path.GetFileNameWithoutExtension(scene.path))));
        }
    }
}
