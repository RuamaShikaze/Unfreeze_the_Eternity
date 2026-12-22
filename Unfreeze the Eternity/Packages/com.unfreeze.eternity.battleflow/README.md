# Unfreeze the Eternity — Battle Flow / Test Battle

包名：`com.unfreeze.eternity.battleflow`  
版本：`0.4.1`  
范围：一场战斗内的 GameObject 生命周期、3D 战场预制体表现、单位与镜头、测试战斗组装，以及编辑器教学入口。  
状态：`BattleTest1` 测试战斗与 Play 自动搭建已接通并通过隔离环境的内联自测与 PlayMode 测试；主创尚未在本机打开编辑器做视觉走查。

本包主要包含两部分：

1. **BattleTest1（当前运行期测试战斗）**：`TestMap1` + EnemyAI 测试敌人 + 主创确认的 test 牌组；3D 地格、单位、镜头全部使用预制体，Play 时由 `TestBattleRuntime` 自动构建并开始战斗。
2. **BattleFlow 教学工具（编辑器教学／历史）**：`Battle Tutorial` 窗口与 `BattleTutorial.unity`，用于讲解 BattleHost／引擎时序。该场景基于旧的 UI 分层（UI 曾自建程序化战场并接管相机）；UI 按方案 A 收口后，它**不再是运行期入口**，运行期请使用 `BattleTest1`。

## 1. 快速开始：BattleTest1

1. 用 Unity 2022.3 打开工程 `Unfreeze the Eternity/`，等待编译完成。
2. 打开 `Assets/Scenes/BattleTest1.unity`；也可以从菜单 **Tools > Unfreeze the Eternity > Test Battle Scene** 查看、重建或打开它。
3. 按 **Play**：

   - `TestBattleRuntime`（`DefaultExecutionOrder(-100)`）在 Awake 中构建引擎、地格预制体、单位预制体与镜头；
   - 若存在当前闯关（`RunSession.Current`），抽牌堆使用 `RunSession.Current.Deck.ActionIds`；否则回退 `TestBattleConfigAsset.deck`；
   - 将引擎安装到 `BattleHost.Engine`；
   - `BattleUiBootstrap` 随后创建 UI Controller；
   - 一帧后自动开始第 1 回合。

4. 镜头：以玩家为视觉中心和旋转轴；**按住 Alt + 左键**旋转，中键拖动或 WASD／方向键平移，滚轮缩放，Home 重新以玩家居中构图。左键拖拽仍交给 UI 出牌；Alt+左键开局会暂时屏蔽 UI 输入，避免误触手牌／按钮；已在瞄准中的手牌不会被 Alt 抢走。当 UI 文本输入框（如构筑控制台）聚焦时，镜头输入让出。
5. 结束回合使用 HUD 的「结束回合」按钮；`BattleUiController` 仍是原有的 HUD／手牌／提示／结算层。

### 本场测试战斗的数据

- 地图：`Assets/GameData/Maps/TestMap1.asset`（251 格，直接使用 cellId，不依赖地图槽位）。
- 主角：`test_hero`，HP 50，起点 **cell 136**（q=0, r=0）。
- 敌人（EnemyAI 测试内容，经 `EnemyAiSpawner` 生成）：
  - `0101` 蚀时巡卫，HP 28，速度 6，起点 **cell 175**；
  - `0102` 截岁弩手，HP 22，速度 5，起点 **cell 153**。
- Test 牌组（10 张；战斗定义由 `com.unfreeze.eternity.cards` v0.1 的 `ActionCatalog` 提供，`TestBattleContent` 只保留牌组顺序）：

  | 顺序用途 | 行动 ID | 名称 | 张数 |
  |---|---|---|---:|
  | 开场手牌 | 01028 | 看破 | 1 |
  | 开场手牌 | 01014 | 纳刀架势 | 1 |
  | 开场手牌 | 01002 | 绝空 | 1 |
  | 开场手牌 | 01009 | 回避 | 1 |
  | 开场手牌 | 01001 | 打击 | 1 |
  | 后续牌堆 | 01002 | 绝空 | 2 |
  | 后续牌堆 | 01009 | 回避 | 3 |

  - 看破生成 2 张 01005 见切；纳刀架势生成 3 张 01015 居合。
  - 牌组顺序特意把看破／纳刀架势放进开局 5 张，便于首回合验证“生成牌 → 见切逆构 → 敌方攻击触发”。
- 规则配置：`Assets/GameData/TestBattle/BattleConfig_TestBattle.asset`。
- 随机种子：20261218。
- 运行时行动目录：`ActionCatalog` 暴露 56 张牌的展示元数据与 56 张已接入的 `ActionDefinition`；本场测试牌组使用其中 01001/01002/01005/01009/01014/01015/01028 这 7 张。
- **构筑来源**：`TestBattleRuntime.useRunDeckWhenAvailable` 默认开启。`com.unfreeze.eternity.run` 的 `RunSession.Current` 存在时，本场牌组按 `RunDeck.ActionIds` 的顺序构建；没有当前闯关时仍使用 `TestBattleConfigAsset.deck`（教学/直接打开场景可用）。
- 若当前构筑包含没有 `ActionDefinition` 的牌，构建引擎会抛出含行动 ID 的错误并记录在 `[TestBattle] Cannot build engine` 日志中；这些牌需要卡牌/战斗机制会话补齐战斗定义，或在流程层暂时排除。

### 敌人预制体映射（当前按测试内容顺序占位，待主创确认）

| 敌人 ID | 名称 | 预制体 |
|---|---|---|
| `0104` | 崇时监工 | `Assets/Prefab/Enemy_001.prefab` |
| `0102` | 截岁弩手 | `Assets/Prefab/Enemy_002.prefab` |
| `0105` | 空棺守望者 | `Assets/Prefab/Enemy_003.prefab` |
| `0101` | 蚀时巡卫 | `Assets/Prefab/Enemy_004.prefab` |
| `0103` | 虚时司祭 | `Assets/Prefab/Enemy_005.prefab` |

## 2. 场景、预览与运行期层级

`BattleTest1.unity` 中保存的是：

```text
BattleTest1
├─ Main Camera                    BattleCameraRig（当前场景相机）
├─ Directional Light
├─ BattleRoot
│  ├─ BattleHost                  useExternalEngine = true（不构建调试战斗）
│  └─ TestBattleRuntime           config 指向 TestBattle1.asset
└─ Editor Preview (Test Battle 1) BattlePreviewVisibility；仅编辑期可见
   ├─ Cells                       251 个 HexFloor_* 预制体
   └─ Units                       Player_01 + 两个敌人预制体标记
```

Play 时 `TestBattleRuntime` 在 `BattleRoot` 下重新生成：

```text
Runtime Battle
├─ Cells           251 个 active 的 Cell_<cellId>_<kind>（每个含 Picker 碰撞体和预制体视觉）
└─ Units           Unit_<unitId>_<name>（单位预制体 + 名字／HP 浮字）
```

`Editor Preview` 在 Awake 中自行隐藏；因此不会与运行时地格重名冲突。UI 的 `BattleSceneOverlay` 只扫描 active 的 `Cell_*`，用它们做拾取、世界坐标和临时范围／威胁／意图提示。

镜头在 `TestBattleRuntime` 创建单位预制体后，把玩家单位包装物体设为 `BattleCameraRig.FollowTarget`：默认视图与旋转轴以玩家为中心；玩家移动时相机会跟随并清空临时平移；Home 重置平移并把缩放还原到 `FrameMap` 的取景值。镜头输入见下一节。

## 3. 自动搭建接口

核心入口：

- `TestBattleRuntime.BuildBattle()`：公开方法，构建引擎、安装到 `BattleHost`、生成 active 地格/单位预制体/镜头；会直接返回 `BattleEngine`。
- `TestBattleRuntime.StartBattle()`：在引擎尚未开始时启动战斗；`autoStartBattle` 打开时 `Start()` 在一帧后自动调用。
- `TestBattleConfigAsset`：本场战斗的完整数据（地图、规则、主角、敌人出生点、敌人预制体映射、牌组、地格 prefab）。
- `TestBattleEngineFactory.Create(config, out planner, out counter, out enemyIdByUnitId)`：纯 C# 引擎构建，不创建 GameObject；牌组 ID 通过 `ActionCatalog.CreateSupportedDefinitionMap()` 取正式战斗定义，缺定义时报错；并注册 `ActionCatalogDefinitionResolver.Instance` 供 `generate.cards` 按行动 ID 解析；EnemyAI 规划器注入 `TauntStatusRangeProvider`，嘲讽半径从 `taunt` 状态层数读取。
- `TestBattleEngineFactory.Create(config, out planner, out counter, out enemyIdByUnitId, IReadOnlyList<string> deckActionIds)`：同上，但用传入的有序牌组 ID 列表替代 `config.deck`；`null` 表示使用配置牌组。
- `BattleHost.SetExternalEngineMode(true)` + `BattleHost.InstallExternalEngine(engine, counter)`：宿主接收外部引擎的最小接口；`BattleHost.Awake/Start` 在外部模式下不再构建调试战斗或自动开场。该接口由本次场景层接入新增，见战斗包 README。

场景内的 `TestBattleRuntime` 组件默认 `buildOnPlay = true`、`autoStartBattle = true`、`useRunDeckWhenAvailable = true`、`showUnitLabels = true`。这些字段可在 Inspector 调整；若关闭 `buildOnPlay`，可由流程层在合适的时机调用 `BuildBattle()`。可读取 `UsedRunDeck` 确认最近一次构建使用的是当前闯关牌组还是配置牌组。

## 4. 验证记录

以下验证在隔离的项目副本中运行，不占用主创正在打开的 Unity Editor：

### 4.1 编辑器批处理自测（`TestBattleBatch.BuildAndVerifyScene`）

- 构建场景：**251 个地格预制体、3 个单位预制体标记**；
- `TestBattleRuntime.BuildBattle()`：
  - `BattleHost.Engine` 安装成功；测试牌组 10 张、单位 3 个；
  - 牌组中的 `ActionDefinition` 与 `ActionCatalog.GetDefinition` 为同一实例；生成牌 01005/01015 也共享目录实例；
  - 敌人绑定后，开局锁定意图为：蚀时巡卫「移动」、截岁弩手「朔时点射」；
- 镜头：`BattleCameraRig.FollowTarget` 指向玩家单位视图，`OrbitFocus` 等于其位置；
- `StartBattle()`：回合 1、PlayerTurn、时尺 50、手牌 5（看破、纳刀架势、绝空、回避、打击）；
- 出牌验证：
  - 看破 → 生成 2 张见切；纳刀架势 → 生成 3 张居合；
  - 见切标记选中的居合；该居合进入准备区（容量 1）；
- 结束回合：敌方阶段同步执行，蚀时巡卫移动 3 格；截岁弩手攻击被准备牌逆构拦截并结算居合；回合 2 正常开始，准备区清空；
- 重开场景后再次校验全部引用、地格 count、下落射线命中地格 collider 等均通过。

### 4.1.1 当前闯关牌组注入自测（`TestBattleBatch.VerifyRunDeckInjection`）

- 2026-12-21 在隔离工程副本中批处理通过：
  - 创建当前闯关后向 `RunDeck` 追加 `01015`，`TestBattleRuntime.BuildBattle()` 使用当前闯关牌组，抽牌堆共 11 张，`01015` 追加在队尾；`UsedRunDeck` 为 true；
  - 加入无战斗定义的 `01003` 后，工厂报错信息包含该行动 ID；
  - 结束当前闯关后回退 `TestBattleConfigAsset.deck`，抽牌堆为 10 张且首张仍为 `01028`。

### 4.2 PlayMode 测试（隔离副本，Unity Test Framework）

`BattleTest1_CardsCatalog_CameraAndUi` 通过，验证了：

- Play 自动构建：引擎（TestMap1，PlayerTurn）、251 个运行时地格、3 个单位视图、镜头与 `BattleCameraRig`；
- 手牌与生成牌使用 `ActionCatalog` 的共享 `ActionDefinition` 实例；
- 每个运行时地格都处于 active、Name 以 `Cell_` 开头；`Editor Preview` 在 Play 中隐藏；
- 运行时地格预制体生成出了真实 Mesh（非空 MeshFilter）；镜头射线能命中主角所在格的 Picker collider；
- 镜头初始跟随玩家视图；给 `FollowTarget` 换一个临时探针并移动后，`OrbitFocus` 在下一帧跟随；
- UI Controller、Battle UI Canvas、Battle Scene Hints 创建成功；手牌 CardView 数量从 5 张变为看破后的 6 张；
- 自动化测试因为测试运行器自身的场景启动顺序，在加载测试场景后手动调用了 `BattleUiBootstrap.Boot()`；真实在编辑器中以 `BattleTest1` 为启动场景按 Play 时，仍由 `AfterSceneLoad` 自动触发 Bootstrap。

未验证项：主创本机的人工视觉走查（镜头构图、遮挡、单位浮字与 HUD 观感、鼠标拖拽手感），以及 Alt+左键与 UI 的真实输入交互（自动测试不注入键鼠）。如果有 Console 报错或视觉问题，请发回。

## 5. 教学工具（历史／编辑器讲解）

菜单 **Tools > Unfreeze the Eternity > Battle Flow Tutorial** 仍保留：

- 「搭建引导」：8 步讲解 BattleHost、地图／规则资产、自动开场、`BattleFlowGuide`、编辑期预制体与旧 UI 生命周期；
- 「对象生命周期」：以旧代码为例的生命周期与销毁说明；**其中 UI 自建 `BattleWorld`／接管相机的描述已不适用于方案 A 后的 UI**；
- 「时序实验室」：不进入 Play，直接驱动 `BattleEngine` 查看事件流。

旧 `BattleTutorial.unity` 仍是使用 `DebugArena` 与调试牌组的教学场景，其编辑期预览在 Play 时隐藏，未接入本包新的 3D 运行时表现和 `BattleCameraRig`。因此它**不是当前运行期入口**；运行期测试请用 `BattleTest1`。

## 6. 已知限制与待确认

- **运行时目录已覆盖全部 56 张牌**：`com.unfreeze.eternity.cards` v0.5.0 的 56 张展示元数据与战斗定义可用；当前测试牌组仍只使用 01001/01002/01005/01009/01014/01015/01028 这 7 张。`卡牌库/test.db` 中 01008 的旧诱饵半径与 01025 的 `area_center` 残留仍待数据同步；`modify_cost` scope 与时尺无硬上限仍待核心同步。
- **当前闯关牌组接入**：`TestBattleRuntime` 已可在 `RunSession.Current` 存在时使用 `RunDeck` 建抽牌堆；UI 生命周期占位 `LifecycleRunState` 仍需按流程会话交接文档切到 `RunSession`，否则正常界面流程不会创建当前闯关，运行时会回退到配置牌组。
- **敌人阵容与出生点是本会话的默认选择**：当前启用蚀时巡卫 + 截岁弩手，位于 cell 175／153；主创未指定 test 关卡编队。其余 3 个 EnemyAI 测试敌人只保留了 prefab 映射，没有出现在本场。
- **敌人预制体映射按测试内容顺序占位**，尚未得到主创确认。
- **暂停／逐步播放的时序演出**：按主创最新指示归 UI 会话；UI 会话已确认看到该口径，本包未实现，等待 UI 展开。
- **HUD 的镜头操作提示**仍在 UI 包（`BattleHud`）中；本包已把最终镜头操作写进 README 与 Test Battle Scene 窗口，UI 侧的提示文案与 README 待 UI 会话同步。
- 旧 `BattleTutorial.unity` 的运行期表现未重做；是否删除或迁移由主创决定。

## 7. 文件

```text
Runtime/
  BattlefieldGeometry.cs / BattlefieldFactory.cs  地格世界坐标、预制体实例化与对齐、拾取用六边形 MeshCollider
  BattleCameraRig.cs                              以玩家为轴的旋转／跟随、Alt+左键镜头输入与 UI 互斥、平移／缩放、底部 HUD 视口避让
  BattleUnitPresenter.cs                          单位预制体与引擎的移动／死亡／HP 浮字同步
  TestBattleContent.cs                            test 牌组顺序（ActionDefinition 由 com.unfreeze.eternity.cards 提供）
  TestBattleConfigAsset.cs                        测试战斗数据资产
  TestBattleEngineFactory.cs                      纯 C# 引擎构建（TestMap1 + EnemyAI + test deck）
  TestBattleRuntime.cs                            Play 自动搭建与启动入口
  BattleFlowGuide.cs / BattlePreviewVisibility.cs 教学浮层与预览隐藏
Editor/
  TestBattleSceneBuilder.cs / TestBattleBuilderWindow.cs  生成／重建 BattleTest1 场景与资产
  TestBattleBatch.cs                              批处理构建与自检
  BattleFlowTutorialWindow.cs / BattleFlowTutorialBatch.cs / BattleFlowTutorialVerifyBatch.cs  旧教学工具
  BattleTutorialSceneBuilder.cs / BattleSimulation.cs
```

## 8. 主要运行期改动范围

- 新增本包全部运行期／编辑器脚本与资产。
- 接入 `com.unfreeze.eternity.cards` v0.1：Runtime/Editor asmdef 增加 `Unfreeze.Eternity.Cards` 引用，`TestBattleEngineFactory` 改用 `ActionCatalog.CreateSupportedDefinitionMap()`；移除 `TestBattleContent` 的临时 `ActionDefinition`。
- 镜头改为以玩家为旋转／视觉中心，Alt+左键旋转并对该手势屏蔽 UI 输入，中键／WASD 平移，滚轮缩放，Home 重新构图。
- `BattleHost.cs` 新增 `UsesExternalEngine`、`SetExternalEngineMode(bool)`、`InstallExternalEngine(BattleEngine, CounterModule)`；`Awake`/`Start` 在外部模式下不再自动构建调试内容。其余战斗包内容未改。
- 生成并保存 `Assets/Scenes/BattleTest1.unity` 与 `Assets/GameData/TestBattle/` 下的两个资产。
- 未修改地图包、UI 包、敌人 AI 包、卡牌包／卡牌库；未修改根目录设计文档与主控文件。
