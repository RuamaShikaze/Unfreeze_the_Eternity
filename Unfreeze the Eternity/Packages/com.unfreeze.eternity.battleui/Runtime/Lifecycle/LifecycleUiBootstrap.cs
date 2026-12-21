using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unfreeze.Eternity.Battle.Unity;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// Runtime-built lifecycle screens. StartMenu and LevelSelect are empty UI scenes; this
    /// bootstrap creates their camera, EventSystem, Canvas and screen component at Play time.
    /// SceneManager.sceneLoaded also backfills BattleUiController when a battle scene is loaded
    /// after startup, because AfterSceneLoad only runs for the initial scene.
    /// </summary>
    public static class LifecycleUiBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoad()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Boot(scene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootAfterSceneLoad()
        {
            Boot(SceneManager.GetActiveScene());
        }

        private static void Boot(Scene scene)
        {
            if (scene.name == LifecycleSceneNavigator.StartMenuSceneName)
            {
                if (Object.FindObjectOfType<StartMenuScreen>() == null)
                {
                    BuildStartMenu();
                }
            }
            else if (scene.name == LifecycleSceneNavigator.LevelSelectSceneName)
            {
                if (Object.FindObjectOfType<LevelSelectScreen>() == null)
                {
                    BuildLevelSelect();
                }
            }
            else if (Object.FindObjectOfType<BattleHost>() != null &&
                     Object.FindObjectOfType<BattleUiController>() == null)
            {
                // AfterSceneLoad only fires for the initial scene. When the level-select screen
                // loads BattleTest1 at runtime, make sure the battle HUD is bootstrapped too.
                var go = new GameObject("Battle UI Controller");
                go.AddComponent<BattleUiController>();
            }
        }

        private static void BuildStartMenu()
        {
            RectTransform canvas = CreateCanvas();
            StartMenuScreen screen = canvas.gameObject.AddComponent<StartMenuScreen>();
            screen.Initialize();
        }

        private static void BuildLevelSelect()
        {
            RectTransform canvas = CreateCanvas();
            LevelSelectScreen screen = canvas.gameObject.AddComponent<LevelSelectScreen>();
            screen.Initialize();
        }

        private static RectTransform CreateCanvas()
        {
            EnsureCamera();
            EnsureEventSystem();

            var go = new GameObject("Lifecycle UI Canvas", typeof(RectTransform));
            go.layer = 5;
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        private static void EnsureCamera()
        {
            if (Camera.main != null)
            {
                return;
            }
            var cameraGo = new GameObject("Lifecycle Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = UiPalette.Background;
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.depth = -10f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 50f;
            if (Object.FindObjectOfType<AudioListener>() == null)
            {
                cameraGo.AddComponent<AudioListener>();
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }
    }
}
