using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unfreeze.Eternity.BattleUI
{
    /// <summary>
    /// UI scene transitions for the lifecycle prototype. The scenes are currently loaded by
    /// asset path in the Editor so the prototype does not depend on the still-undecided
    /// Build Settings scene list. Non-Editor builds need the target scenes in Build Settings.
    /// </summary>
    public static class LifecycleSceneNavigator
    {
        public const string StartMenuSceneName = "StartMenu";
        public const string LevelSelectSceneName = "LevelSelect";
        public const string BattleTestSceneName = "BattleTest1";

        public const string StartMenuPath = "Assets/Scenes/StartMenu.unity";
        public const string LevelSelectPath = "Assets/Scenes/LevelSelect.unity";
        public const string BattleTestPath = "Assets/Scenes/BattleTest1.unity";

        public static void LoadStartMenu()
        {
            Load(StartMenuPath, StartMenuSceneName);
        }

        public static void LoadLevelSelect()
        {
            Load(LevelSelectPath, LevelSelectSceneName);
        }

        /// <summary>Placeholder level invocation: every unlocked level currently enters BattleTest1.</summary>
        public static void LoadBattlePlaceholder()
        {
            Load(BattleTestPath, BattleTestSceneName);
        }

        private static void Load(string assetPath, string sceneName)
        {
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                assetPath,
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
                return;
            }
            Debug.LogError(
                "[LifecycleUI] Scene '" + sceneName + "' is not available in Build Settings. " +
                "Add " + assetPath + " before building.");
#endif
        }
    }
}
