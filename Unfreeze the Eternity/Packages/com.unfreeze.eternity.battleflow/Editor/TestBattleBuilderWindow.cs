using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// Small entry window for generating the directly authored BattleTest1 scene. The saved scene
    /// is only an editor preview; pressing Play lets TestBattleRuntime auto-build the live battle
    /// from TestBattleConfigAsset.
    /// </summary>
    public sealed class TestBattleBuilderWindow : EditorWindow
    {
        [MenuItem("Tools/Unfreeze the Eternity/Test Battle Scene")]
        private static void OpenWindow()
        {
            TestBattleBuilderWindow window = GetWindow<TestBattleBuilderWindow>();
            window.titleContent = new GUIContent("Test Battle Scene");
            window.minSize = new Vector2(520f, 330f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            GUILayout.Label("BattleTest1 — TestMap1 + EnemyAI + Test Deck", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "1. 生成场景会重建 BattleTest1.unity 与 TestBattle1 配置资产。\n" +
                "2. 编辑期只显示预制体预览（Editor Preview）。\n" +
                "3. 点击 Play 时，BattleRoot 上的 TestBattleRuntime 会自动构建引擎、地图格、单位预制体、镜头，" +
                "由 BattleHost.Engine 提供给 UI，并自动开始第 1 回合。\n" +
                "4. 镜头：以玩家为中心；按住 Alt + 左键旋转（该手势暂时屏蔽 UI 输入），" +
                "中键或 WASD/方向键平移，滚轮缩放，Home 重新构图。\n" +
                "5. 牌组战斗定义来自 com.unfreeze.eternity.cards 的 ActionCatalog。",
                MessageType.Info);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("场景", TestBattleSceneBuilder.ScenePath);
            EditorGUILayout.LabelField("配置", TestBattleSceneBuilder.ConfigPath);
            EditorGUILayout.LabelField("主角", "test_hero，HP 50，起点 cell " + TestBattleSceneBuilder.DefaultHeroStartCellId);
            EditorGUILayout.LabelField("敌人",
                TestBattleSceneBuilder.DefaultEnemyA + " @ " + TestBattleSceneBuilder.DefaultEnemyACellId +
                "，" + TestBattleSceneBuilder.DefaultEnemyB + " @ " + TestBattleSceneBuilder.DefaultEnemyBCellId);
            EditorGUILayout.LabelField("牌组", "01002×3 / 01001×1 / 01009×4 / 01028×1 / 01014×1");
            EditorGUILayout.Space(8f);

            if (GUILayout.Button("生成 / 重建 BattleTest1 场景", GUILayout.Height(34f)))
            {
                if (!EditorUtility.DisplayDialog(
                        "重建测试战斗场景",
                        "会重建 BattleTest1.unity 并重置 TestBattle1 配置资产。继续吗？",
                        "重建",
                        "取消"))
                {
                    return;
                }
                if (TestBattleSceneBuilder.BuildAndSaveScene(true))
                {
                    Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                        TestBattleSceneBuilder.ScenePath);
                    Debug.Log("[TestBattle] Scene rebuilt.");
                }
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.BeginHorizontal();
            SceneAsset sceneAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                TestBattleSceneBuilder.ScenePath);
            GUI.enabled = sceneAsset != null;
            if (GUILayout.Button("打开 BattleTest1 场景"))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    EditorSceneManager.OpenScene(TestBattleSceneBuilder.ScenePath, OpenSceneMode.Single);
                }
            }
            TestBattleConfigAsset config = AssetDatabase.LoadAssetAtPath<TestBattleConfigAsset>(
                TestBattleSceneBuilder.ConfigPath);
            GUI.enabled = config != null;
            if (GUILayout.Button("在 Project 中定位配置资产"))
            {
                EditorGUIUtility.PingObject(config);
                Selection.activeObject = config;
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            if (SceneManager.GetActiveScene().path == TestBattleSceneBuilder.ScenePath)
            {
                if (GUILayout.Button("进入 Play 模式", GUILayout.Height(30f)))
                {
                    EditorApplication.isPlaying = true;
                }
            }
        }
    }
}
