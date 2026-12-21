using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unfreeze.Eternity.Battle;
using Unfreeze.Eternity.Battle.Unity;
using Unfreeze.Eternity.Map.Unity;

namespace Unfreeze.Eternity.BattleFlow.Editor
{
    /// <summary>
    /// In-editor lesson book for one battle. It can assemble BattleTutorial.unity step by step,
    /// show the GameObject lifecycle map, and run the pure C# engine without entering Play mode.
    /// </summary>
    public sealed class BattleFlowTutorialWindow : EditorWindow
    {
        private enum Tab
        {
            Build,
            Lifecycle,
            Lab
        }

        private sealed class Lesson
        {
            public string Title;
            public string Summary;
            public string Body;
            public string CodeRefs;
            public Func<bool> IsDone;
            public Action Apply;
        }

        private const float LeftColumnWidth = 300f;

        [SerializeField] private Tab _tab = Tab.Build;
        [SerializeField] private int _stepIndex;
        [SerializeField] private int _labSeed = 12345;
        [SerializeField] private bool _foldEditorHierarchy = true;
        [SerializeField] private bool _foldRuntimeObjects = true;
        [SerializeField] private bool _foldTiming = true;
        [SerializeField] private bool _foldDestroy = true;
        [SerializeField] private bool _foldMisconceptions = true;

        private Lesson[] _lessons;
        private Vector2 _stepListScroll;
        private Vector2 _stepDetailScroll;
        private Vector2 _lifecycleScroll;
        private Vector2 _labEventScroll;
        private Vector2 _labUnitScroll;
        private BattleSimulation _lab;
        private string _message = string.Empty;
        private string _labError = string.Empty;
        private bool _scrollLabEventsToBottom;
        private GUIStyle _titleStyle;
        private GUIStyle _wrapStyle;
        private GUIStyle _richWrapStyle;
        private GUIStyle _codeStyle;

        [MenuItem("Tools/Unfreeze the Eternity/Battle Flow Tutorial")]
        private static void OpenWindow()
        {
            BattleFlowTutorialWindow window = GetWindow<BattleFlowTutorialWindow>();
            window.titleContent = new GUIContent("战斗构成教学");
            window.minSize = new Vector2(1040f, 640f);
            window.Show();
        }

        private void OnEnable()
        {
            BuildLessons();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        }

        private void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            Repaint();
        }

        private void OnGUI()
        {
            EnsureStyles();
            EditorGUILayout.Space(4f);
            GUILayout.Label("在编辑器里构成一场战斗", _titleStyle);
            GUILayout.Label(
                "本窗口只做「讲解 + 搭场景 + 演示时序」；战斗规则仍在 BattleHost / BattleEngine 中，" +
                "表现仍在 Battle UI 包中。",
                _wrapStyle);
            EditorGUILayout.HelpBox(
                "信息同步（方案 A 后）：3D 战场、单位预制体与相机已归场景层；UI 只保留 HUD／手牌／提示与拾取。" +
                " 本窗口的 BattleTutorial（DebugArena）是旧分层下的编辑器教学，不再作为运行期入口。" +
                " 当前运行期测试战斗请用 Tools > Unfreeze the Eternity > Test Battle Scene 与 BattleTest1.unity。",
                MessageType.Warning);
            _tab = (Tab)GUILayout.Toolbar((int)_tab, new[] { "搭建引导", "对象生命周期", "时序实验室" });
            EditorGUILayout.Space(4f);

            switch (_tab)
            {
                case Tab.Build:
                    DrawBuildTab();
                    break;
                case Tab.Lifecycle:
                    DrawLifecycleTab();
                    break;
                case Tab.Lab:
                    DrawLabTab();
                    break;
            }
        }

        // ---------------------------------------------------------------------
        // Build tab
        // ---------------------------------------------------------------------

        private void DrawBuildTab()
        {
            if (!BattleTutorialSceneBuilder.IsTutorialSceneActive())
            {
                DrawSceneChooser();
                return;
            }

            EditorGUILayout.HelpBox(
                "当前场景：" + BattleTutorialSceneBuilder.ScenePath + "。按左侧顺序逐步执行；每一步都可重复执行。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("一键完成全部步骤"))
            {
                try
                {
                    BattleTutorialSceneBuilder.BuildAllInCurrentScene();
                    _message = "已一键完成全部搭建步骤。";
                    BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
                    if (host != null)
                    {
                        Selection.activeGameObject = host.gameObject;
                    }
                }
                catch (Exception exception)
                {
                    _message = "一键完成失败：" + exception.Message;
                    Debug.LogException(exception);
                }
            }
            if (GUILayout.Button("重新生成空白教学场景"))
            {
                if (EditorUtility.DisplayDialog(
                        "重新生成教学场景",
                        "会新建一个空白的 BattleTutorial 场景，并覆盖现有教学场景。继续吗？",
                        "重建",
                        "取消"))
                {
                    if (BattleTutorialSceneBuilder.CreateEmptyTutorialScene(true))
                    {
                        _stepIndex = 0;
                        _message = "已生成空白教学场景。可以开始第一步。";
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_message))
            {
                EditorGUILayout.HelpBox(_message, _message.StartsWith("一键完成失败") || _message.StartsWith("失败")
                    ? MessageType.Error
                    : MessageType.Info);
            }

            EditorGUILayout.Space(2f);
            EditorGUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            DrawStepList();
            DrawStepDetail();
            EditorGUILayout.EndHorizontal();
        }

        private void DrawSceneChooser()
        {
            EditorGUILayout.HelpBox(
                "教学操作只在 " + BattleTutorialSceneBuilder.ScenePath +
                " 中进行，避免改动 SampleScene。先创建一个教学场景，或打开已经生成的教学场景。",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("创建空白教学场景"))
            {
                if (BattleTutorialSceneBuilder.CreateEmptyTutorialScene(true))
                {
                    _stepIndex = 0;
                    _message = "已创建空白教学场景。";
                }
            }
            if (GUILayout.Button("创建并一键完成"))
            {
                if (BattleTutorialSceneBuilder.CreateEmptyTutorialScene(true))
                {
                    BattleTutorialSceneBuilder.BuildAllInCurrentScene();
                    _stepIndex = _lessons.Length - 1;
                    _message = "已创建并完成教学场景。";
                }
            }
            EditorGUILayout.EndHorizontal();

            SceneAsset existing = AssetDatabase.LoadAssetAtPath<SceneAsset>(BattleTutorialSceneBuilder.ScenePath);
            if (existing != null)
            {
                if (GUILayout.Button("打开已有的教学场景"))
                {
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        EditorSceneManager.OpenScene(BattleTutorialSceneBuilder.ScenePath, OpenSceneMode.Single);
                        _message = "已打开教学场景。";
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox("尚无教学场景资产。", MessageType.None);
            }
        }

        private void DrawStepList()
        {
            _stepListScroll = EditorGUILayout.BeginScrollView(
                _stepListScroll,
                GUILayout.Width(LeftColumnWidth),
                GUILayout.ExpandHeight(true));
            for (int i = 0; i < _lessons.Length; i++)
            {
                bool done = false;
                try
                {
                    done = _lessons[i].IsDone != null && _lessons[i].IsDone();
                }
                catch (Exception)
                {
                    done = false;
                }
                string prefix = done ? "● " : "○ ";
                bool selected = GUILayout.Toggle(
                    _stepIndex == i,
                    prefix + (i + 1) + ". " + _lessons[i].Title,
                    EditorStyles.toolbarButton);
                if (selected && _stepIndex != i)
                {
                    _stepIndex = i;
                    _stepDetailScroll = Vector2.zero;
                }
                GUILayout.Space(1f);
            }
            GUILayout.Space(8f);
            EditorGUILayout.HelpBox(
                "● 已具备  ○ 还没做\n" +
                "第 1 步建立心法；第 2–6 步是搭建动作；第 7–8 步是观察和 Play 走查。",
                MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void DrawStepDetail()
        {
            if (_lessons == null || _lessons.Length == 0)
            {
                return;
            }
            _stepIndex = Mathf.Clamp(_stepIndex, 0, _lessons.Length - 1);
            Lesson lesson = _lessons[_stepIndex];
            _stepDetailScroll = EditorGUILayout.BeginScrollView(_stepDetailScroll, GUILayout.ExpandWidth(true));

            GUILayout.Label((_stepIndex + 1) + ". " + lesson.Title, _titleStyle);
            GUILayout.Label(lesson.Summary, _wrapStyle);
            GUILayout.Space(6f);
            GUILayout.Label(lesson.Body, _richWrapStyle);
            if (!string.IsNullOrEmpty(lesson.CodeRefs))
            {
                EditorGUILayout.Space(6f);
                EditorGUILayout.HelpBox("相关代码：\n" + lesson.CodeRefs, MessageType.None);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (lesson.Apply != null)
            {
                if (GUILayout.Button("执行此步", GUILayout.Width(150f)))
                {
                    ExecuteLesson(_stepIndex, false);
                }
                if (GUILayout.Button("执行此步并下一步", GUILayout.Width(180f)))
                {
                    ExecuteLesson(_stepIndex, true);
                }
            }
            if (_stepIndex == 5 && GUILayout.Button("重建预制体预览", GUILayout.Width(150f)))
            {
                BattleTutorialSceneBuilder.RebuildPreview();
                _message = "已重建预制体舞台。";
            }
            EditorGUILayout.EndHorizontal();

            if (_stepIndex == 6)
            {
                EditorGUILayout.Space(4f);
                if (GUILayout.Button("打开/查看 UI 包说明"))
                {
                    EditorUtility.OpenWithDefaultApp(
                        Path.GetFullPath("Packages/com.unfreeze.eternity.battleui/README.md"));
                }
            }

            if (_stepIndex == 7)
            {
                EditorGUILayout.Space(6f);
                if (GUILayout.Button("打开 Test Battle Scene 窗口", GUILayout.Height(32f)))
                {
                    TestBattleBuilderWindow window = EditorWindow.GetWindow<TestBattleBuilderWindow>();
                    window.titleContent = new GUIContent("Test Battle Scene");
                    window.Show();
                }
            }

            EditorGUILayout.Space(10f);
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = _stepIndex > 0;
            if (GUILayout.Button("上一步"))
            {
                _stepIndex--;
                _stepDetailScroll = Vector2.zero;
            }
            GUI.enabled = _stepIndex < _lessons.Length - 1;
            if (GUILayout.Button("下一步"))
            {
                _stepIndex++;
                _stepDetailScroll = Vector2.zero;
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(10f);
            EditorGUILayout.EndScrollView();
        }

        private void ExecuteLesson(int index, bool advance)
        {
            Lesson lesson = _lessons[index];
            if (lesson.Apply == null)
            {
                if (advance && _stepIndex < _lessons.Length - 1)
                {
                    _stepIndex++;
                    _stepDetailScroll = Vector2.zero;
                }
                return;
            }
            try
            {
                lesson.Apply();
                BattleTutorialSceneBuilder.SaveScene();
                AssetDatabase.SaveAssets();
                _message = "已执行第 " + (index + 1) + " 步：" + lesson.Title;
                if (advance && _stepIndex < _lessons.Length - 1)
                {
                    _stepIndex++;
                    _stepDetailScroll = Vector2.zero;
                }
            }
            catch (Exception exception)
            {
                _message = "执行失败：" + exception.Message;
                Debug.LogException(exception);
            }
        }

        // ---------------------------------------------------------------------
        // Lifecycle reference tab
        // ---------------------------------------------------------------------

        private void DrawLifecycleTab()
        {
            _lifecycleScroll = EditorGUILayout.BeginScrollView(_lifecycleScroll);
            GUILayout.Label("对象生命周期速查", _titleStyle);
            GUILayout.Label(
                "下面写的是当前代码的实际行为：BattleHost 负责把纯 C# 引擎构建出来，Battle UI 包负责运行时表现，" +
                "教学场景里的预制体只是编辑期示意。",
                _wrapStyle);
            EditorGUILayout.Space(6f);

            _foldEditorHierarchy = EditorGUILayout.Foldout(_foldEditorHierarchy, "一、编辑器里能看见的层级", true);
            if (_foldEditorHierarchy)
            {
                GUILayout.Label(
                    "<b>BattleTutorial.unity（静态对象）</b>\n" +
                    "• BattleRoot → BattleHost：整场战斗唯一的逻辑宿主。\n" +
                    "• Battle Flow Guide：教学浮层；Start 等 Engine 就绪后订阅事件。\n" +
                    "• Editor Preview (Prefab Diorama)：Cells 用 HexFloor_* 预制体摆出地图，Units 用 Player_01 / Enemy_00x 预制体标出出生点。\n" +
                    "• Main Camera / Directional Light：普通场景对象，Play 后相机会被 BattleUiController 接管。\n\n" +
                    "<b>不在场景里的东西</b>\n" +
                    "BattleEngine、TurnScheduler、TimeRulerService、CardPileService、BattleUnit、ActionInstance、EnemyIntent…都是纯 C# 对象，" +
                    "由 BattleRoot 上的 BattleHost 持有，不是 MonoBehaviour，也不需要各自挂 GameObject。\n\n" +
                    "打开教学场景并点 Play 时，Editor Preview 上的 BattlePreviewVisibility.Awake() 会把它自己 SetActive(false)。" +
                    "所以编辑期看预制体，运行期看 UI 包生成的地图与棋子，两者不会叠在一起。",
                    _richWrapStyle);
            }

            EditorGUILayout.Space(6f);
            _foldRuntimeObjects = EditorGUILayout.Foldout(_foldRuntimeObjects, "二、Play 开始时谁被创建、谁被销毁", true);
            if (_foldRuntimeObjects)
            {
                GUILayout.Label(
                    "<b>RuntimeInitializeOnLoadMethod(AfterSceneLoad)</b>\n" +
                    "BattleUiBootstrap 先于普通 Start 扫描场景：找到 BattleHost → 关闭 runScriptedDemo → 停掉协程 → " +
                    "如无 BattleUiController 则创建一个新的「Battle UI Controller」。\n\n" +
                    "<b>BattleHost.Awake</b>\n" +
                    "读取 MapAsset → ToHexMap() 得到新 HexMap；读取 BattleConfigAsset → BattleRules；new BattleEngine；" +
                    "注册 CounterModule；按玩家/敌人槽位生成单位；把调试牌组逐张放进抽牌堆；设置 DebugEnemyIntentPlanner。\n\n" +
                    "<b>BattleUiController.Start</b>\n" +
                    "等待 Engine 非空 → 接管 Camera.main（只渲染 8/9 层）→ 创建 BattleWorld（程序化地图格、连接线、单位棋子、范围/意图叠层）→ " +
                    "创建 Battle UI Canvas（HUD、日志、手牌、结算遮罩），然后订阅 Engine.Events.Published。\n\n" +
                    "<b>BattleFlowGuide.Start</b>\n" +
                    "等待 Engine 非空，订阅事件，显示教学浮层；OnDestroy 再取消订阅。\n\n" +
                    "<b>运行中按需创建/销毁</b>\n" +
                    "刷新时手牌 CardView 重建；范围、威胁、意图连线等叠层是临时 GameObject；飘字在计时结束后 Destroy；" +
                    "单位死亡后 UI 会停用对应棋子，而不是立刻销毁 BattleUnit 数据。",
                    _richWrapStyle);
            }

            EditorGUILayout.Space(6f);
            _foldTiming = EditorGUILayout.Foldout(_foldTiming, "三、一场战斗的时序（谁调用谁）", true);
            if (_foldTiming)
            {
                GUILayout.Label(
                    "<b>① 开始</b>\n" +
                    "F6 → BattleHost.StartBattle() → BattleEngine.StartBattle()：记 BattleStarted，进入玩家第 1 回合。\n\n" +
                    "<b>② 回合开始（BeginPlayerTurnCore）</b>\n" +
                    "TurnNumber++ → 阶段设为 PlayerTurn → 清理本回合临时状态 → 时尺重置（BaseTimeRuler，+重置修正）→ " +
                    "TurnStarted 触发 → 抽 OpeningDraw 张 → 向意图规划器询问每个存活敌人并锁定意图。\n\n" +
                    "<b>③ 玩家行动</b>\n" +
                    "每次出牌都在同一帧同步结算：支付固有时 → 移出手牌 → CardPlayed 触发 → 本牌效果列表 → CardResolved 触发 → 去向（弃牌/消耗/附着/准备区）。" +
                    "行动定义自己的效果顺序写在 ActionDefinition.Effects 中，由共享的效果基元 + 本牌参数组成。\n\n" +
                    "<b>④ 结束玩家回合（EndPlayerTurn）</b>\n" +
                    "TurnEnding 触发 → 未使用手牌进弃牌堆 → 清除本回合修正 → 阶段切到 EnemyPhase → 记 EnemyPhaseStarted → " +
                    "敌人按速度降序（同速按 Id 升序）执行锁定意图 → 记 EnemyPhaseEnded。\n\n" +
                    "<b>⑤ 整轮结束</b>\n" +
                    "状态持续递减 → 角色模块轮末清理（逆构准备区）→ 清空敌人意图 → RoundEnded 触发 → 记 RoundEnded → 若未结束，直接进入下一玩家回合。\n\n" +
                    "<b>关键事实</b>\n" +
                    "整个 EndPlayerTurn 是同步调用。EnemyPhase 不会停在一帧上；按完结束回合后，你通常在同一个调用返回时就已回到" +
                    "下一玩家回合。事件日志里仍保留 EnemyPhase 的每一条事件，UI 靠事件历史重放表现。\n\n" +
                    "<b>结束</b>\n" +
                    "玩家死亡或敌人全灭时 EvaluateBattleEnd 写 BattleEnded；外部也可调用 EndBattle。此后阶段为 Ended，UI 显示结果遮罩；" +
                    "场景/重开会结束本场战斗的生命周期。",
                    _richWrapStyle);
            }

            EditorGUILayout.Space(6f);
            _foldDestroy = EditorGUILayout.Foldout(_foldDestroy, "四、销毁与解绑对照", true);
            if (_foldDestroy)
            {
                GUILayout.Label(
                    "• <b>BattleHost.OnDestroy</b>：取消 BattleEngine.Events 上的调试日志订阅。\n" +
                    "• <b>BattleUiController.OnDestroy</b>：取消事件订阅，随后其子物体 BattleWorld、Battle UI Canvas 一起随对象销毁。\n" +
                    "• <b>BattleFlowGuide.OnDestroy</b>：取消事件订阅。\n" +
                    "• <b>临时表现对象</b>：手牌 CardView、叠层格、连线、FloatingText 在刷新或计时结束时逐个 Destroy。\n" +
                    "• <b>纯数据对象</b>：BattleUnit、ActionInstance 即使死亡/进入消耗堆也保留在引擎集合中，直到引擎随宿主一起被丢弃。\n" +
                    "• <b>Editor Preview</b>：不在 Play 中销毁，只是被 BattlePreviewVisibility 隐藏；退出 Play 后原样回来。",
                    _richWrapStyle);
            }

            EditorGUILayout.Space(6f);
            _foldMisconceptions = EditorGUILayout.Foldout(_foldMisconceptions, "五、容易混淆的边界", true);
            if (_foldMisconceptions)
            {
                EditorGUILayout.HelpBox(
                    "1. 预制体不是规则单位：当前 BattleHost 的 AddPlayer/AddEnemy 从字段与地图槽位生成 BattleUnit，不读取场景里的 Player_01 / Enemy_00x 预制体。\n" +
                    "2. 教学场景故意把 BattleHost.startOnStart 设为 false。BattleUiBootstrap 也会关闭 runScriptedDemo 并停协程，避免自动演示与玩家输入抢同一条流程。\n" +
                    "3. 战斗核心目前是 v0.2.0（效果基元化已落地），但时尺上限 999、X 费/费用修正/中间取整/武备战终等旧默认尚未同步主创最新口径；本次教学不修改战斗包。\n" +
                    "4. 教学战斗使用 DebugArena + DebugBattleContent + 2 个调试敌人，不是 TestMap1 / 行动库 29 张 / EnemyAI 5 个测试敌人的正式接入。\n" +
                    "5. BattleFlowGuide 是教学辅助，不是正式 HUD；正式 UI 属于 com.unfreeze.eternity.battleui。",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.HelpBox(
                "主要代码入口：\n" +
                "Packages/com.unfreeze.eternity.battle/Runtime/Unity/BattleHost.cs\n" +
                "Packages/com.unfreeze.eternity.battle/Runtime/Core/BattleEngine.cs\n" +
                "Packages/com.unfreeze.eternity.battle/Runtime/Core/TurnScheduler.cs\n" +
                "Packages/com.unfreeze.eternity.battle/Runtime/Core/EnemyPhaseExecutor.cs\n" +
                "Packages/com.unfreeze.eternity.battleui/Runtime/BattleUiBootstrap.cs\n" +
                "Packages/com.unfreeze.eternity.battleui/Runtime/BattleUiController.cs\n" +
                "Packages/com.unfreeze.eternity.battleui/Runtime/BattleWorldView.cs",
                MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        // ---------------------------------------------------------------------
        // Timeline lab tab
        // ---------------------------------------------------------------------

        private void DrawLabTab()
        {
            EditorGUILayout.HelpBox(
                "时序实验室直接 new BattleEngine 并调用公开 API，在编辑模式就能看事件流。它不会创建任何 GameObject，也不会启动 UI。" +
                "这里与 Play 模式共用同一套战斗核心代码。",
                MessageType.Info);

            MapAsset map = ResolveMapAsset();
            BattleConfigAsset config = ResolveConfigAsset();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    "地图：" + (map != null ? map.MapId : "（未找到）") +
                    "    规则配置：" + (config != null ? "BattleConfig_Tutorial" : "BattleRules 默认") +
                    "    牌组：DebugBattleContent（10 张）",
                    EditorStyles.miniLabel);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                _labSeed = EditorGUILayout.IntField("随机种子", _labSeed);
                if (GUILayout.Button("新建引擎快照", GUILayout.Width(150f)))
                {
                    CreateLabEngine(map, config);
                }
            }

            if (_lab == null)
            {
                EditorGUILayout.HelpBox("先点「新建引擎快照」。", MessageType.None);
                return;
            }
            if (!string.IsNullOrEmpty(_labError))
            {
                EditorGUILayout.HelpBox(_labError, MessageType.Error);
            }

            BattleEngine engine = _lab.Engine;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    "阶段：" + engine.Phase +
                    "    回合：" + engine.TurnNumber +
                    "    时尺：" + engine.TimeRuler.Current +
                    "    结果：" + engine.Outcome,
                    EditorStyles.boldLabel);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = engine.Phase == BattlePhase.NotStarted;
                if (GUILayout.Button("开始战斗"))
                {
                    RunLabAction(delegate { _lab.StartBattle(); });
                }
                GUI.enabled = engine.Phase == BattlePhase.PlayerTurn && !engine.IsBattleEnded;
                if (GUILayout.Button("脚本演示：见切 + 攻击"))
                {
                    RunLabAction(delegate { _lab.PlayCounterDemo(); });
                }
                if (GUILayout.Button("结束玩家回合（推进到下一回合）"))
                {
                    RunLabAction(delegate { _lab.EndPlayerTurn(); });
                }
                GUI.enabled = true;
            }

            if (engine.TurnNumber > 0)
            {
                EditorGUILayout.HelpBox(
                    "如果刚执行了「结束玩家回合」：事件流里会先出现 TurnEnding → EnemyPhaseStarted → EnemyIntentExecuted/EnemyAttack/Damage… → " +
                    "EnemyPhaseEnded → RoundEnded → 新的 TurnStarted。外层调用返回后，阶段已经回到 PlayerTurn。",
                    MessageType.None);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("引擎状态", EditorStyles.boldLabel);
            StringBuilder status = new StringBuilder();
            if (engine.Player != null)
            {
                status.AppendLine(
                    "主角：" + engine.Player.Name + "  HP " + engine.Player.Hp + "/" + engine.Player.MaxHp +
                    "  护盾 " + engine.Player.Shield + "  格 " + engine.Player.CellId);
            }
            status.AppendLine(
                "牌堆：手牌 " + engine.Cards.Hand.Count +
                "  抽牌 " + engine.Cards.DrawPile.Count +
                "  弃牌 " + engine.Cards.DiscardPile.Count +
                "  消耗 " + engine.Cards.ExhaustPile.Count +
                "  准备区 " + (_lab.Counter != null ? _lab.Counter.PreparedCards.Count : 0));
            status.Append("手牌：");
            for (int i = 0; i < engine.Cards.Hand.Count; i++)
            {
                ActionInstance card = engine.Cards.Hand[i];
                if (i > 0)
                {
                    status.Append("、");
                }
                status.Append(card.Definition.Name).Append("(").Append(engine.CalculateCost(card)).Append(")");
                if (card.HasTag(Unfreeze.Eternity.Battle.Characters.CounterModule.CounterTag))
                {
                    status.Append("[逆构]");
                }
            }
            EditorGUILayout.LabelField(status.ToString(), _wrapStyle);

            _labUnitScroll = EditorGUILayout.BeginScrollView(
                _labUnitScroll,
                GUILayout.Height(96f),
                GUILayout.ExpandWidth(true));
            for (int i = 0; i < engine.Units.Count; i++)
            {
                BattleUnit unit = engine.Units[i];
                string intent = unit.CurrentIntent != null ? unit.CurrentIntent.Name : "（无）";
                GUILayout.Label(
                    "#" + unit.Id + " " + unit.Name + "  " + unit.Team + "  HP " + unit.Hp + "/" + unit.MaxHp +
                    "  盾 " + unit.Shield + "  速 " + unit.Speed + "  格 " + unit.CellId +
                    "  存活 " + unit.IsAlive + "  意图 " + intent,
                    EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.LabelField("事件流（按发生顺序）", EditorStyles.boldLabel);
            if (_scrollLabEventsToBottom)
            {
                _labEventScroll = new Vector2(0f, 999999f);
                _scrollLabEventsToBottom = false;
            }
            _labEventScroll = EditorGUILayout.BeginScrollView(
                _labEventScroll,
                GUILayout.Height(240f),
                GUILayout.ExpandWidth(true));
            for (int i = 0; i < engine.Events.Events.Count; i++)
            {
                GUILayout.Label(FormatEvent(engine.Events.Events[i]), EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.HelpBox(
                "说明：这里的 2 个敌人使用 DebugEnemyIntentPlanner（射程外先移动、射程内攻击）。" +
                "行动库、EnemyAI 测试敌人尚未接入，因此本实验不代表正式战斗内容。",
                MessageType.None);
        }

        private void CreateLabEngine(MapAsset map, BattleConfigAsset config)
        {
            _labError = string.Empty;
            _lab = null;
            if (map == null)
            {
                _labError = "未找到 DebugArena.asset，不能创建实验引擎。";
                return;
            }
            try
            {
                BattleRules rules = config != null ? config.ToRules() : new BattleRules();
                _lab = BattleSimulation.CreateDebugSession(map, rules, _labSeed);
            }
            catch (Exception exception)
            {
                _labError = "创建失败：" + exception.Message;
                Debug.LogException(exception);
            }
        }

        private void RunLabAction(Action action)
        {
            if (_lab == null)
            {
                return;
            }
            try
            {
                action();
                _labError = string.Empty;
                _scrollLabEventsToBottom = true;
            }
            catch (Exception exception)
            {
                _labError = "操作失败：" + exception.Message;
                Debug.LogException(exception);
            }
        }

        private static MapAsset ResolveMapAsset()
        {
            BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
            MapAsset map = BattleTutorialSceneBuilder.GetHostMapAsset(host);
            if (map != null)
            {
                return map;
            }
            return BattleTutorialSceneBuilder.LoadMapAsset();
        }

        private static BattleConfigAsset ResolveConfigAsset()
        {
            BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
            BattleConfigAsset config = BattleTutorialSceneBuilder.GetHostConfigAsset(host);
            if (config != null)
            {
                return config;
            }
            return BattleTutorialSceneBuilder.LoadConfigAsset();
        }

        private static string FormatEvent(BattleEvent battleEvent)
        {
            return "#" + battleEvent.Sequence +
                   " T" + battleEvent.Turn +
                   " [" + battleEvent.Phase + "] " +
                   battleEvent.Type +
                   (string.IsNullOrEmpty(battleEvent.Message) ? string.Empty : " — " + battleEvent.Message);
        }

        // ---------------------------------------------------------------------
        // Lessons
        // ---------------------------------------------------------------------

        private void BuildLessons()
        {
            if (_lessons != null)
            {
                return;
            }
            _lessons = new[]
            {
                new Lesson
                {
                    Title = "先认清：不是每个系统都是 GameObject",
                    Summary = "一场战斗只需要一个持久宿主；其余大部分是纯 C# 对象。",
                    Body =
                        "先建立正确的心智模型：<b>BattleHost 是场景与规则之间的桥</b>，不是规则本身。\n\n" +
                        "• Unity 场景负责：生命周期入口、资源引用、镜头、可见表现。\n" +
                        "• 纯 C# 战斗内核负责：单位、牌堆、时尺、回合、伤害、意图执行。\n" +
                        "• 一帧之内会完成很多步：你按一次按钮，BattleEngine 可能同步走完" +
                        "「抽牌、锁定意图、敌方行动、状态递减、下一回合」。\n\n" +
                        "所以不要为 TurnScheduler、TimeRulerService、BattleUnit 之类各建一个 GameObject；" +
                        "它们都活在 BattleEngine 对象里。\n\n" +
                        "<b>你可以先看</b>：BattleHost.cs 只有 Awake / Start / OnDestroy 三个生命周期入口，其余都是方法。",
                    CodeRefs = "Packages/com.unfreeze.eternity.battle/Runtime/Unity/BattleHost.cs\n" +
                               "Packages/com.unfreeze.eternity.battle/Runtime/Core/BattleEngine.cs",
                    IsDone = delegate { return true; },
                    Apply = null
                },
                new Lesson
                {
                    Title = "创建 BattleRoot 并挂 BattleHost",
                    Summary = "在场景里放唯一的战斗宿主。",
                    Body =
                        "在空场景根层级创建物体，命名 <b>BattleRoot</b>，添加组件 <b>BattleHost</b>。\n\n" +
                        "此时还没有地图、牌组或敌人；宿主只是一个准备在 Awake 里读取配置的 MonoBehaviour。\n\n" +
                        "<b>Awake 会做</b>：\n" +
                        "• 读取 MapAsset → ToHexMap() 得到新的 HexMap；\n" +
                        "• 读取 BattleConfigAsset → BattleRules；\n" +
                        "• new BattleEngine；\n" +
                        "• new CounterModule（逆构模块，通过公开钩子注册）；\n" +
                        "• 按玩家/敌人槽位 AddPlayer / AddEnemy；\n" +
                        "• 把 DebugBattleContent 的 10 张调试牌放入抽牌堆；\n" +
                        "• SetIntentPlanner(DebugEnemyIntentPlanner)。\n\n" +
                        "<b>Start 才会开场</b>（前提是 startOnStart = true）。所以「Awake 建引擎」与「Start 开始第 1 回合」是两个不同的生命周期时刻。",
                    CodeRefs = "BattleHost.cs → Awake / Start / BuildEngine()",
                    IsDone = delegate { return BattleTutorialSceneBuilder.FindBattleHost() != null; },
                    Apply = delegate
                    {
                        BattleHost host = BattleTutorialSceneBuilder.EnsureBattleHost();
                        Selection.activeGameObject = host.gameObject;
                        EditorGUIUtility.PingObject(host.gameObject);
                    }
                },
                new Lesson
                {
                    Title = "接上地图与规则资产",
                    Summary = "MapAsset 提供地形与槽位，BattleConfigAsset 提供 BattleRules。",
                    Body =
                        "选中 BattleHost，在 Inspector 里设置：\n" +
                        "• <b>Map Asset</b> = Assets/GameData/Maps/DebugArena.asset\n" +
                        "• <b>Config</b> = 本教学生成的 BattleConfig_Tutorial.asset（缺省用 BattleRules 默认值）\n\n" +
                        "<b>MapAsset</b> 是地图文档的只读来源。每次 ToHexMap() 都会复制出一个新的 HexMap；战斗中的占位、移动不会写回资产。\n\n" +
                        "<b>BattleConfigAsset</b> 只是把 BattleRules 的字段暴露到 Inspector：时尺基准/上限、手牌上限、开局抽牌、伤害系数。\n\n" +
                        "Debug 战斗还需要地图上的槽位：player_start、enemy_1、enemy_2。DebugArena 已具备；若换成 TestMap1（槽位为空），" +
                        "BattleHost 会报错跳过放置单位。\n\n" +
                        "<b>教学边界</b>：课程使用调试内容；DebugEnemyAttackRegion 留空时会走内置的调试攻击区域。",
                    CodeRefs = "Packages/com.unfreeze.eternity.map/Runtime/Unity/MapAsset.cs\n" +
                               "Packages/com.unfreeze.eternity.battle/Runtime/Unity/BattleConfigAsset.cs\n" +
                               "Packages/com.unfreeze.eternity.battle/Runtime/Unity/BattleHost.cs → BuildEngine()",
                    IsDone = delegate
                    {
                        BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
                        return host != null &&
                               BattleTutorialSceneBuilder.HostHasMap(host) &&
                               BattleTutorialSceneBuilder.HostHasConfig(host);
                    },
                    Apply = delegate
                    {
                        BattleHost host = BattleTutorialSceneBuilder.ApplyHostAssets();
                        Selection.activeGameObject = host.gameObject;
                    }
                },
                new Lesson
                {
                    Title = "关掉自动开场，自己掌握第一帧",
                    Summary = "让 F6 显式 StartBattle，避免宿主与教学浮层同时抢流程。",
                    Body =
                        "当前工程里同时存在两套调试入口：\n" +
                        "• <b>BattleHost.startOnStart</b>：Start 时自动调用 StartBattle；\n" +
                        "• <b>BattleHost.runScriptedDemo</b>：Start 后自动播放几手调试牌；\n" +
                        "• <b>BattleUiBootstrap</b>：在运行时关闭 runScriptedDemo 并停掉宿主协程，然后让玩家用 UI 操作。\n\n" +
                        "为了教学时序清晰，我们在场景里把这两个字段都设为 false。宿主仍会在 Awake 构建 Engine，" +
                        "只是不会自动开始第 1 回合。\n\n" +
                        "这也解释了为什么「按 Play 后界面已经显示，但时尺还没重置、手牌还是空的」：Engine 已存在，阶段仍是 NotStarted。",
                    CodeRefs = "BattleHost.cs → startOnStart / runScriptedDemo\n" +
                               "Packages/com.unfreeze.eternity.battleui/Runtime/BattleUiBootstrap.cs",
                    IsDone = delegate
                    {
                        BattleHost host = BattleTutorialSceneBuilder.FindBattleHost();
                        return host != null && BattleTutorialSceneBuilder.HostAutoStartOff(host);
                    },
                    Apply = delegate
                    {
                        BattleHost host = BattleTutorialSceneBuilder.DisableAutomaticStart();
                        Selection.activeGameObject = host.gameObject;
                    }
                },
                new Lesson
                {
                    Title = "挂上教学浮层 Battle Flow Guide",
                    Summary = "一个只读观察者：订阅事件、显示下一动作、提供 F6/F7/F8。",
                    Body =
                        "新建空物体 <b>Battle Flow Guide</b> 并添加 <b>BattleFlowGuide</b> 组件。\n\n" +
                        "它只观察，不生成战斗内容：\n" +
                        "• Start：找到 BattleHost，等待 Engine 非空；\n" +
                        "• 订阅 Engine.Events.Published；\n" +
                        "• OnGUI 显示阶段、回合、时尺、牌堆计数、最近事件和下一步提示；\n" +
                        "• F6 开始战斗，F7 结束玩家回合，F8 收起/展开浮层；\n" +
                        "• OnDestroy 取消订阅。\n\n" +
                        "它不是正式 UI。正式战斗 HUD 与战场在 Battle UI 包里，本组件只是为了把「当前应该看什么」直接贴到屏幕上。",
                    CodeRefs = "Packages/com.unfreeze.eternity.battleflow/Runtime/BattleFlowGuide.cs",
                    IsDone = delegate
                    {
                        return UnityEngine.Object.FindObjectOfType<BattleFlowGuide>() != null;
                    },
                    Apply = delegate
                    {
                        BattleFlowGuide guide = BattleTutorialSceneBuilder.EnsureGuide();
                        Selection.activeGameObject = guide.gameObject;
                    }
                },
                new Lesson
                {
                    Title = "摆出编辑期预制体战场",
                    Summary = "用 HexFloor_* 与 Player_01 / Enemy_00x 预制体把地图与出生点摆出来。",
                    Body =
                        "运行 <b>EnsurePreview</b> 会生成一个根物体 <b>Editor Preview (Prefab Diorama)</b>：\n" +
                        "• <b>Cells</b>：按 HexMap 的格位、平面与属性实例化 HexFloor_Moveable / Inmoveable / Prevent / Show 预制体；\n" +
                        "• <b>Units</b>：在 player_start、enemy_1、enemy_2 槽位放置 Player_01、Enemy_001、Enemy_002，用来标出生点；\n" +
                        "• 根上的 BattlePreviewVisibility 会在 Play 的 Awake 隐藏整棵预览；3D 运行期由场景层的 TestBattleRuntime 另行生成。\n\n" +
                        "<b>请记住</b>：当前 BattleHost 的 AddPlayer/AddEnemy 并不读取这些预制体，也不读取场景里的单位物体。" +
                        "它们只是编辑期可视化的占位，不是引擎中的 BattleUnit，也不携带规则数据。\n\n" +
                        "当前 3D 运行期表现已在 BattleTest1 中由 TestBattleRuntime + 预制体接管；" +
                        "本教学场景保留旧 DebugArena 素材，仅作说明。",
                    CodeRefs = "Packages/com.unfreeze.eternity.battleflow/Editor/BattleTutorialSceneBuilder.cs\n" +
                               "Packages/com.unfreeze.eternity.battleflow/Runtime/BattlePreviewVisibility.cs\n" +
                               "Assets/Prefab/HexFloor_*.prefab, Player_01.prefab, Enemy_00x.prefab",
                    IsDone = delegate
                    {
                        return BattleTutorialSceneBuilder.CountPreviewCells() > 0 &&
                               BattleTutorialSceneBuilder.CountPreviewUnits() > 0;
                    },
                    Apply = delegate
                    {
                        GameObject preview = BattleTutorialSceneBuilder.EnsurePreview(
                            BattleTutorialSceneBuilder.FindBattleHost());
                        if (preview != null)
                        {
                            Selection.activeGameObject = preview;
                            EditorGUIUtility.PingObject(preview);
                        }
                    }
                },
                new Lesson
                {
                    Title = "Play 时才出现的 UI 对象（方案 A 后）",
                    Summary = "运行时由 BattleUiBootstrap / BattleUiController 组装 HUD 与提示层；3D 世界由场景层提供。",
                    Body =
                        "按 Play 后，Battle UI 包会创建：\n\n" +
                        "• <b>Battle UI Controller</b>：BattleUiBootstrap 通过 RuntimeInitializeOnLoadMethod 创建；\n" +
                        "• <b>Battle Scene Hints</b>（BattleSceneOverlay）：只在场景已有的地格上放临时范围／威胁／路径提示与意图图标；\n" +
                        "• <b>Battle UI Canvas</b>：时尺、回合、主角面板、准备区、手牌、日志、结束回合、胜负遮罩；\n" +
                        "• UI 不再创建 BattleWorld，也不接管 Camera.main；3D 地格、单位预制体与自由镜头由场景层负责。\n\n" +
                        "因此场景必须由场景层提供 active 的 Cell_* 地格与 Camera.main（见 BattleTest1）；不要把运行时 Canvas 手动复制进场景，" +
                        "否则会与 Bootstrap 重复。\n\n" +
                        "旧 BattleTutorial 没有接入新的 3D 表现，不能再用作完整运行期入口。",
                    CodeRefs = "Packages/com.unfreeze.eternity.battleui/README.md\n" +
                               "Packages/com.unfreeze.eternity.battleui/Runtime/BattleUiBootstrap.cs\n" +
                               "Packages/com.unfreeze.eternity.battleui/Runtime/BattleUiController.cs → Start / SetupOverlay / SetupHud",
                    IsDone = delegate { return true; },
                    Apply = null
                },
                new Lesson
                {
                    Title = "运行期入口：在 BattleTest1 里走完一整轮",
                    Summary = "旧教学场景只保留编辑器讲解；完整战斗改在 BattleTest1 验证。",
                    Body =
                        "旧 BattleTutorial 使用 DebugArena 与隐藏的编辑期预览；UI 按方案 A 收口后，它没有 active 地格和场景层相机，" +
                        "不能完成拖拽出牌。\n\n" +
                        "<b>运行期入口</b>\n" +
                        "1. 用 Tools > Unfreeze the Eternity > Test Battle Scene 打开／重建 BattleTest1；\n" +
                        "2. 按 Play：TestBattleRuntime 自动构建 TestMap1 + EnemyAI 测试敌人 + test 牌组，并自动开始第 1 回合；\n" +
                        "3. 在 BattleTest1 中拖拽手牌、结束回合，验证完整战斗。\n\n" +
                        "本窗口的「时序实验室」仍可在不进入 Play 时查看 BattleEngine 的事件流。",
                    CodeRefs = "Packages/com.unfreeze.eternity.battleflow/Runtime/TestBattleRuntime.cs\n" +
                               "Packages/com.unfreeze.eternity.battleflow/Editor/TestBattleSceneBuilder.cs\n" +
                               "Assets/Scenes/BattleTest1.unity",
                    IsDone = delegate { return true; },
                    Apply = null
                }
            };
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }
            _titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 18
            };
            _wrapStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                richText = true
            };
            _richWrapStyle = new GUIStyle(EditorStyles.wordWrappedLabel)
            {
                richText = true,
                fontSize = 12
            };
            _codeStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                richText = true
            };
        }
    }
}
