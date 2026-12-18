# Unfreeze the Eternity — Battle UI

包名：`com.unfreeze.eternity.battleui`  
版本：`0.1.0`（职责收口版）  
范围：一场战斗内的 UI 层。包含 HUD、手牌与瞄准线输入、卡面引用与悬停小卡、目标／范围／意图的 UI 提示、日志与结算；3D 战场、单位预制体与相机由战斗生命周期／场景会话提供。

## 当前边界

- 3D 地图格、单位预制体、与 `BattleEngine` 的同步、镜头（平移／缩放／旋转／构图）由 `BattleTest1` 的 `com.unfreeze.eternity.battleflow` 提供。
- UI 会话只读取 `BattleHost.Engine`、`BattleEngine.Events` 和场景里已有的地格对象；不创建、隐藏、替换或移动 3D 单位／地图格，不修改 `Camera.main`。
- UI 需要场景里存在 **active** 的地格对象，名称为 `Cell_<cellId>_<kind>`，且包含可 Raycast 的 `Collider`。`BattleTest1` 的 `TestBattleRuntime` 已在 Play 时生成这些对象。
- 旧版程序化棋盘／单位棋子／相机接管已从本包移除。`BattleTutorial` 是旧教学场景，不是当前运行期入口。
- 主创 2026-12-18 19:35 的镜头口径（以 player 为视觉中心、Alt+左键旋转）已由战斗生命周期会话在 `BattleCameraRig` v0.3 落地；UI 只读取相机做拾取与投影。
- 卡面的正式描述与引用关系来自 `com.unfreeze.eternity.cards` 运行时目录；`BattleTest1` 的牌组定义已接入同一目录。
- 战斗生命周期会话记录的主创更新把**可暂停／逐步播放的时序表演层**划给 UI；本包旧文档与代码尚未完成这项工作。

## 当前功能

- **HUD**：时尺、回合／阶段、主角 HP／盾／速度／状态、准备区容量与队列、附着武备、抽／弃／消耗计数、日志、速度 1×/2×/4×、结束回合、胜利／失败遮罩。
- **手牌**：费用、名称、类别、正式卡面描述、目标模式、射程／范围、消耗／逆构／武备标签；悬停说明与不可用原因。
- **卡面引用**：卡面描述直接使用运行时目录的正式文本；当卡面引用另一张可打出牌（如「看破」引用「见切」、「纳刀架势」引用「居合」）时，卡面同时显示 `引用·名称` 标签。没有正式元数据时回退到效果摘要，摘要也会写出生成牌名称。
- **悬停引用小卡**：悬停在有引用的手牌上时，悬停说明右侧显示被引用牌的迷你卡面（名称、费用、类别、描述、目标）；没有引用时不显示侧栏。
- **手牌瞄准线（本轮）**：
  - 按住并拖动可打出的手牌时，卡片留在手牌原位，不再跟着指针移动；
  - 从卡片顶部到指针画一根屏幕空间瞄准线，线头显示 `⊕` 临时瞄准标志；
  - 指针在合法目标上时线为青色，否则为红色；
  - 松开则提交，右键／Esc 取消；目标判定仍读取场景地格。
- **出牌方式**：自身牌、单体敌方牌、指定格牌、移动牌；也支持指向另一张手牌作为 `SelectedCardIds`、逆构准备牌。移动牌以亮起的可达目的地为合法目标。
- **UI 提示**：在场景地格上放临时威胁红格、行动范围、范围模板、路径、悬停格、移动预测线／落点圈、来源连线、意图小图标；不改变场景本体。
- **预测**：沿锁定意图顺序模拟移动与攻击；红格按最终站位／锁定攻击中心解析；悬停受击格时按来源与伤害类型汇总（多值按时序相加）；读取 `enemyai` 自定义攻击步骤公开的 `Region`／`CenterCellId`／`DamageType`。
- **事件反馈**：日志、伤害／护盾／阵亡／逆构拦截飘字。
- **结果**：读取 `BattleOutcome` 显示胜利／失败，支持重新开始。

## 如何尝试

1. 用 Unity 2022.3 打开工程 `Unfreeze the Eternity/Unfreeze the Eternity`。
2. 打开 `Assets/Scenes/BattleTest1.unity`。其 `TestBattleRuntime` 会在 Play 时构建 TestMap1、两个 EnemyAI 测试敌人、test 牌组、251 个 active 地格、单位预制体和镜头。
3. 按 Play。场景中有 `BattleHost` 时，`BattleUiBootstrap` 会创建一个只含 UI 的 `BattleUiController`；它不修改 `BattleHost` 的启动／演示设置。
4. `BattleTest1` 默认自动开场。
5. 按住手牌拖出瞄准线，指向目标后松开：
   - 单体敌方牌：指向合法敌人所在格；
   - 指定格牌：指向合法地格；
   - 自身牌：指向主角所在格；
   - 移动牌：指向亮起的可达目的地格；
   - 已带「逆构」标记的牌：按准备牌处理。

镜头输入以 `BattleCameraRig` v0.3 为准：Alt+左键旋转、中键／WASD 平移、滚轮缩放、Home 重置。

## 当前限制／待对接

1. **C2 每牌操作字段仍未落地**：当前只能从 `TargetMode`、`Area`、`Range` 与效果类型推导通用操作；`散千乌` 这类「选牌后选格」、`袈裟斩` 这类多段顺序仍不能完整指定。
2. **卡面信息**：正式 Description 已从 `com.unfreeze.eternity.cards` 接入卡面与悬停；稀有度／关键词展示、正式图标与美术键尚未接入。
3. **角色／敌人／数据接入**：不归 UI 会话。UI 不创建战斗内容，也不读取 SQLite。
4. **可暂停／逐步播放**：按主创更新归 UI，当前尚未实现；现有的日志／飘字仍是事件驱动式反馈。
5. **美术／音频**：全部占位；无正式图标、卡面插画、音效。
6. **新瞄准线、卡面引用与悬停小卡尚未由本会话在 Unity Play Mode 人工走查**（离线编译与逻辑测试已通过）。

## 交接所需条件

- 场景地格：active，名称 `Cell_<cellId>_<kind>`，有 Collider。
- 镜头：`Camera.main` 为场景层控制的相机；UI 只读取它做射线拾取和世界到屏幕的投影。
- 单位：由场景层与 `BattleEngine` 同步；UI 不创建 HP 条或棋子。
- UI 叠加提示与瞄准线在默认层／Overlay Canvas。
- 相关交接：[UI会话：给战斗生命周期／场景会话的交接](../../../AI交流区/UI会话_给战斗生命周期会话_3D战场与镜头交接_20261218.md)、[UI会话：相机口径与暂停演出归属同步](../../../AI交流区/UI会话_相机口径与暂停演出归属同步_20261218.md)

## 目录

```text
com.unfreeze.eternity.battleui/
  package.json
  README.md
  Runtime/
    Unfreeze.Eternity.BattleUI.asmdef
    BattleUiBootstrap.cs       检测 BattleHost 后创建 UI 控制器（不修改宿主设置）
    BattleUiController.cs      引擎读取、事件、手牌拖拽、目标判定、HUD 联动
    BattleSceneOverlay.cs      只读场景地格：叠加提示、连线、意图图标、拾取
    BattleHud.cs               UGUI 布局、面板与瞄准线
    CardView.cs                手牌卡面与指针事件
    IntentPreview.cs           从锁定意图推导移动／攻击／威胁
    CardInfoFormatter.cs       费用、类别、效果摘要、标签与提示文本
    UiFactory.cs / BattleUiVisuals.cs / …
    Shaders/BattleUiTransparent.shader（旧不透明 shader 暂留，不再用于地图）
```

离线编译与意图预测逻辑测试：

```powershell
dotnet build Tools/BattleUi.Compile/BattleUi.Compile.csproj -c Release
dotnet run --project Tools/BattleUi.LogicTests/BattleUi.LogicTests.csproj -c Release
```

`BattleUi.LogicTests` 覆盖：

- 手动「移动后攻击」意图的落点、攻击格按移动后位置解析、多值相加与段数保留；
- 接入 `EnemyAiTestContent` / `EnemyAiPlanner` 后，`EnemyAiAttackStep` 的伤害格可被 UI 预览读取。
- 运行时目录的卡面引用解析：看破→见切、纳刀架势→居合、无引用卡返回空，以及回退效果摘要写出生成牌名称。

这些验证不替代 Unity Play Mode 人工走查。
