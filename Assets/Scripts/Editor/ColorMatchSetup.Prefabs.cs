using System;
using QuiChuong2005;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ColorMatch.EditorTools
{
    public static partial class ColorMatchSetup
    {
        private static readonly Color SkyColor = UIFactory.Hex("#99CCCE");
        private static readonly Color DarkTeal = UIFactory.Hex("#24474F");
        private static readonly Color Brown = UIFactory.Hex("#7A3412");
        private static readonly Color Orange = UIFactory.Hex("#C2542A");

        private sealed class SetupPrefabs
        {
            public GameObject Bootstrap;
            public GameObject SplashScene;
            public GameObject LevelScene;
        }

        private static SetupPrefabs EnsurePrefabs(GameConfig gameConfig, AudioLibrary audioLibrary,
            DialogCatalogSO dialogCatalog, LevelCatalogSO levelCatalog, bool force)
        {
            var block = EnsurePrefab(BlockViewPrefabPath, force, BuildBlockView);
            var cell = EnsurePrefab(BoardCellPrefabPath, force, BuildBoardCell);
            var paletteButton = EnsurePrefab(PaletteButtonPrefabPath, force, BuildPaletteButton);

            var bootstrap = EnsurePrefab(BootstrapPrefabPath, force, BuildBootstrap);
            RepairBootstrap(gameConfig, audioLibrary, dialogCatalog, levelCatalog);

            var splash = EnsurePrefab(SplashScenePrefabPath, force, scope => BuildSplashScene(scope, bootstrap));
            var level = EnsurePrefab(LevelScenePrefabPath, force,
                scope => BuildLevelScene(scope, block, cell, paletteButton));

            return new SetupPrefabs { Bootstrap = bootstrap, SplashScene = splash, LevelScene = level };
        }

        private static GameObject EnsurePrefab(string path, bool force, Func<PreviewSceneScope, GameObject> build)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !force)
                return existing;

            using var scope = new PreviewSceneScope();
            var root = build(scope);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Log($"{(existing != null ? "Tạo lại" : "Tạo")} prefab {path}");
            return prefab;
        }

        private static GameObject BuildBlockView(PreviewSceneScope scope)
        {
            var root = scope.CreateRoot("BlockView", typeof(SpriteRenderer), typeof(BlockView));
            var renderer = root.GetComponent<SpriteRenderer>();
            renderer.sortingOrder = 10;
            SetField(root.GetComponent<BlockView>(), "_renderer", renderer);
            return root;
        }

        private static GameObject BuildBoardCell(PreviewSceneScope scope)
        {
            var root = scope.CreateRoot("BoardCell", typeof(SpriteRenderer));
            root.GetComponent<SpriteRenderer>().sprite = LoadRequired<Sprite>(CellSpriteAPath);
            return root;
        }

        private static GameObject BuildPaletteButton(PreviewSceneScope scope)
        {
            var circle = LoadRequired<Sprite>(ButtonSpritePath);

            var root = scope.CreateRoot("PaletteButton", typeof(RectTransform));
            root.layer = 5;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(150f, 150f);

            var marker = UIFactory.CreateImage("SelectedMarker", rect, circle, UIFactory.Hex("#FFD54A"));
            UIFactory.Place(marker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(186f, 186f));

            var background = UIFactory.CreateImage("Background", rect, circle, Color.white, raycastTarget: true);
            UIFactory.Stretch(background.rectTransform);

            var icon = UIFactory.CreateImage("Icon", rect, null, Color.white);
            icon.preserveAspect = true;
            UIFactory.Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(108f, 108f));

            var hotkey = UIFactory.CreateText("Hotkey", rect, "1", 34f, Brown, FontStyles.Bold);
            UIFactory.Place(hotkey.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 2f),
                new Vector2(44f, 44f));

            var button = root.AddComponent<Button>();
            button.targetGraphic = background;

            var paletteButton = root.AddComponent<PaletteButton>();
            SetField(paletteButton, "_button", button);
            SetField(paletteButton, "_icon", icon);
            SetField(paletteButton, "_selectedMarker", marker.gameObject);
            SetField(paletteButton, "_hotkeyText", hotkey);

            marker.gameObject.SetActive(false);
            return root;
        }

        private static GameObject BuildBootstrap(PreviewSceneScope scope)
        {
            var root = scope.CreateRoot("Bootstrap");
            var bootstrap = root.AddComponent<Bootstrap>();

            var canvas = UIFactory.CreateCanvas("SceneTransition", root.transform, RenderMode.ScreenSpaceOverlay, 1000);
            var fade = canvas.gameObject.AddComponent<FadeSceneTransition>();
            var group = canvas.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            var cover = UIFactory.CreateImage("Fade", canvas.transform, null, UIFactory.Hex("#1B2B33"),
                raycastTarget: true);
            UIFactory.Stretch(cover.rectTransform);

            SetField(fade, "_canvasGroup", group);
            SetField(bootstrap, "_sceneTransition", fade);
            canvas.gameObject.SetActive(false);

            return root;
        }

        private static void RepairBootstrap(GameConfig gameConfig, AudioLibrary audioLibrary,
            DialogCatalogSO dialogCatalog, LevelCatalogSO levelCatalog)
        {
            var root = PrefabUtility.LoadPrefabContents(BootstrapPrefabPath);
            try
            {
                var bootstrap = root.GetComponent<Bootstrap>();
                if (bootstrap == null)
                    return;

                var changed = AssignIfNull(bootstrap, "_gameConfig", gameConfig);
                changed |= AssignIfNull(bootstrap, "_audioLibrary", audioLibrary);
                changed |= AssignIfNull(bootstrap, "_dialogCatalog", dialogCatalog);
                changed |= AssignIfNull(bootstrap, "_levelCatalog", levelCatalog);

                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, BootstrapPrefabPath);
                    Log("Gán config vào Bootstrap prefab");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool AssignIfNull(Object target, string fieldName, Object value)
        {
            var so = new SerializedObject(target);
            var property = FindProperty(so, fieldName);
            if (property.objectReferenceValue != null || value == null)
                return false;

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static GameObject BuildSplashScene(PreviewSceneScope scope, GameObject bootstrapPrefab)
        {
            var root = scope.CreateRoot("SplashScene");
            var splash = root.AddComponent<SplashScene>();

            UIFactory.CreateCamera(root.transform, SkyColor, 5f);
            UIFactory.CreateEventSystem(root.transform);

            var canvas = UIFactory.CreateCanvas("Canvas", root.transform, RenderMode.ScreenSpaceOverlay, 0);
            canvas.gameObject.AddComponent<SceneCanvas>();
            UIFactory.CreateFullScreenBackground(canvas.transform, LoadRequired<Sprite>(BackgroundSpritePath), SkyColor);

            var safe = UIFactory.Stretch(UIFactory.CreateRect("SafeArea", canvas.transform));
            safe.gameObject.AddComponent<SafeLayerArea>();

            var title = UIFactory.CreateText("Title", safe, "COLOR\nMATCH", 160f, Orange, FontStyles.Bold);
            UIFactory.Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 480f), new Vector2(1000f, 420f));

            var mascots = UIFactory.CreateRect("Mascots", safe);
            UIFactory.Place(mascots, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f),
                new Vector2(1000f, 220f));
            var layout = mascots.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 24f;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            foreach (var color in DefaultPalette)
            {
                var image = UIFactory.CreateImage(color.ToString(), mascots, FindBlockSprite(color), Color.white);
                image.rectTransform.sizeDelta = new Vector2(200f, 200f);
            }

            var loading = UIFactory.CreateText("LoadingText", safe, "Loading", 64f, DarkTeal, FontStyles.Bold);
            UIFactory.Place(loading.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 420f), new Vector2(900f, 180f));

            var retry = UIFactory.CreateButton("RetryButton", safe, LoadRequired<Sprite>(FrameSpritePath), Color.white,
                "RETRY", 56f);
            UIFactory.Place((RectTransform)retry.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 240f), new Vector2(380f, 150f));
            retry.gameObject.SetActive(false);

            SetField(splash, "_bootstrapPrefab", bootstrapPrefab.GetComponent<Bootstrap>());
            SetField(splash, "_loadingText", loading);
            SetField(splash, "_retryButton", retry);

            return root;
        }

        private static GameObject BuildLevelScene(PreviewSceneScope scope, GameObject blockPrefab, GameObject cellPrefab,
            GameObject paletteButtonPrefab)
        {
            var frameSprite = LoadRequired<Sprite>(FrameSpritePath);
            var circleSprite = LoadRequired<Sprite>(ButtonSpritePath);

            var root = scope.CreateRoot("LevelScene");
            var levelScene = root.AddComponent<LevelScene>();

            var camera = UIFactory.CreateCamera(root.transform, SkyColor, 6f);
            UIFactory.CreateEventSystem(root.transform);

            var backgroundCanvas = UIFactory.CreateCanvas("BackgroundCanvas", root.transform,
                RenderMode.ScreenSpaceCamera, -100, withRaycaster: false);
            backgroundCanvas.worldCamera = camera;
            backgroundCanvas.planeDistance = 100f;
            UIFactory.CreateFullScreenBackground(backgroundCanvas.transform, LoadRequired<Sprite>(BackgroundSpritePath),
                SkyColor);

            var levelRoot = new GameObject("LevelRoot").transform;
            levelRoot.SetParent(root.transform, false);

            var boardView = new GameObject("BoardView", typeof(BoardView)).GetComponent<BoardView>();
            boardView.transform.SetParent(root.transform, false);

            var frame = new GameObject("Frame", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            frame.transform.SetParent(boardView.transform, false);
            frame.sprite = frameSprite;
            frame.drawMode = SpriteDrawMode.Sliced;
            frame.sortingOrder = -1;
            frame.gameObject.SetActive(false);

            SetField(boardView, "_blockPrefab", blockPrefab.GetComponent<BlockView>());
            SetField(boardView, "_cellPrefab", cellPrefab.GetComponent<SpriteRenderer>());
            SetField(boardView, "_cellSpriteA", LoadRequired<Sprite>(CellSpriteAPath));
            SetField(boardView, "_cellSpriteB", LoadRequired<Sprite>(CellSpriteBPath));
            SetField(boardView, "_frame", frame);

            var hudCanvas = UIFactory.CreateCanvas("HUD", root.transform, RenderMode.ScreenSpaceOverlay, 10);
            hudCanvas.gameObject.AddComponent<SceneCanvas>();
            var hud = hudCanvas.gameObject.AddComponent<GameHud>();

            var safe = UIFactory.Stretch(UIFactory.CreateRect("SafeArea", hudCanvas.transform));
            safe.gameObject.AddComponent<SafeLayerArea>();

            var topBar = UIFactory.HorizontalBar(UIFactory.CreateRect("TopBar", safe), 1f, 380f);

            var levelText = UIFactory.CreateText("LevelText", topBar, "LEVEL 1", 76f, Color.white, FontStyles.Bold);
            UIFactory.Place(levelText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(760f, 100f));

            var objective = UIFactory.CreateRect("Objective", topBar);
            UIFactory.Place(objective, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f),
                new Vector2(1000f, 110f));
            var objectiveLayout = objective.gameObject.AddComponent<HorizontalLayoutGroup>();
            objectiveLayout.childAlignment = TextAnchor.MiddleCenter;
            objectiveLayout.spacing = 16f;
            objectiveLayout.childControlWidth = objectiveLayout.childControlHeight = true;
            objectiveLayout.childForceExpandWidth = objectiveLayout.childForceExpandHeight = false;

            var objectiveText = UIFactory.CreateText("ObjectiveText", objective, "Turn all the blocks into", 46f,
                DarkTeal);
            var targetIcon = UIFactory.CreateImage("TargetIcon", objective, null, Color.white);
            targetIcon.preserveAspect = true;
            var iconLayout = targetIcon.gameObject.AddComponent<LayoutElement>();
            iconLayout.preferredWidth = iconLayout.preferredHeight = 100f;

            var movesText = UIFactory.CreateText("MovesText", topBar, "Moves 0/10", 52f, DarkTeal, FontStyles.Bold);
            UIFactory.Place(movesText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -270f), new Vector2(760f, 80f));

            var resetButton = UIFactory.CreateButton("ResetButton", topBar, circleSprite, Color.white);
            UIFactory.Place((RectTransform)resetButton.transform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -36f), new Vector2(130f, 130f));
            var resetIcon = UIFactory.CreateImage("Icon", resetButton.transform, LoadRequired<Sprite>(ReplayIconPath),
                Color.white);
            UIFactory.Place(resetIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(74f, 69f));

            var bottomBar = UIFactory.HorizontalBar(UIFactory.CreateRect("BottomBar", safe), 0f, 300f);
            var palette = UIFactory.Stretch(UIFactory.CreateRect("Palette", bottomBar));
            var paletteLayout = palette.gameObject.AddComponent<HorizontalLayoutGroup>();
            paletteLayout.childAlignment = TextAnchor.MiddleCenter;
            paletteLayout.spacing = 40f;
            paletteLayout.childControlWidth = paletteLayout.childControlHeight = false;
            paletteLayout.childForceExpandWidth = paletteLayout.childForceExpandHeight = false;

            var resultPanel = UIFactory.CreateImage("ResultPanel", hudCanvas.transform, null, new Color(0f, 0f, 0f, 0.55f),
                raycastTarget: true);
            UIFactory.Stretch(resultPanel.rectTransform);

            var panel = UIFactory.CreateImage("Panel", resultPanel.transform, frameSprite, Color.white,
                raycastTarget: true);
            UIFactory.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(860f, 660f));

            var resultTitle = UIFactory.CreateText("Title", panel.transform, "LEVEL COMPLETE!", 72f, Color.white,
                FontStyles.Bold);
            UIFactory.Place(resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -60f), new Vector2(780f, 110f));

            var resultDetail = UIFactory.CreateText("Detail", panel.transform, "Stars 3/3", 56f, Brown);
            UIFactory.Place(resultDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 30f), new Vector2(760f, 200f));

            var buttons = UIFactory.CreateRect("Buttons", panel.transform);
            UIFactory.Place(buttons, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f),
                new Vector2(760f, 140f));
            var buttonsLayout = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
            buttonsLayout.childAlignment = TextAnchor.MiddleCenter;
            buttonsLayout.spacing = 40f;
            buttonsLayout.childControlWidth = buttonsLayout.childControlHeight = false;
            buttonsLayout.childForceExpandWidth = buttonsLayout.childForceExpandHeight = false;

            var retryButton = UIFactory.CreateButton("RetryButton", buttons, circleSprite, Color.white);
            ((RectTransform)retryButton.transform).sizeDelta = new Vector2(140f, 140f);
            var retryIcon = UIFactory.CreateImage("Icon", retryButton.transform, LoadRequired<Sprite>(ReplayIconPath),
                Color.white);
            UIFactory.Place(retryIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(74f, 69f));

            var nextButton = UIFactory.CreateButton("NextButton", buttons, frameSprite, UIFactory.Hex("#B6F08F"),
                "NEXT", 56f, DarkTeal);
            ((RectTransform)nextButton.transform).sizeDelta = new Vector2(320f, 140f);

            resultPanel.gameObject.SetActive(false);

            SetField(hud, "_topBar", topBar);
            SetField(hud, "_bottomBar", bottomBar);
            SetField(hud, "_levelText", levelText);
            SetField(hud, "_objectiveText", objectiveText);
            SetField(hud, "_targetIcon", targetIcon);
            SetField(hud, "_movesText", movesText);
            SetField(hud, "_resetButton", resetButton);
            SetField(hud, "_paletteContainer", palette);
            SetField(hud, "_paletteButtonPrefab", paletteButtonPrefab.GetComponent<PaletteButton>());
            SetField(hud, "_resultPanel", resultPanel.gameObject);
            SetField(hud, "_resultTitleText", resultTitle);
            SetField(hud, "_resultDetailText", resultDetail);
            SetField(hud, "_nextButton", nextButton);
            SetField(hud, "_retryButton", retryButton);

            SetField(levelScene, "_camera", camera);
            SetField(levelScene, "_levelRoot", levelRoot);
            SetField(levelScene, "_boardView", boardView);
            SetField(levelScene, "_hud", hud);

            return root;
        }
    }
}
