# Unfreeze the Eternity — Battle & Lifecycle UI

包名：`com.unfreeze.eternity.battleui`  
版本：`0.4.1`（战斗 UI + 生命周期 UI + Run 接入 + 手牌选择 + 延迟弃牌选择 + 构筑控制台 + 牌堆查看）  
范围：一场战斗内 HUD、手牌与瞄准线、卡面引用与悬停小卡、手牌选择覆盖层与战场预览、牌堆查看覆盖层、敌方意图提示、暂停／牌组面板、关卡结算奖励；构筑控制台；以及开始游戏、选关两个生命周期场景。本次闯关的牌组、货币与关卡奖励来自 `com.unfreeze.eternity.run`；3D 战场、单位预制体与战斗镜头由战斗生命周期／场景会话提供。

## 当前边界

- 3D 地图格、单位预制体、与 `BattleEngine` 的同步、战斗镜头（平移／缩放／旋转／构图）由 `BattleTest1` 的 `com.unfreeze.eternity.battleflow` 提供。
- 战斗 UI 只读取 `BattleHost.Engine`、`BattleEngine.Events` 和场景里已有的地格对象；不创建、隐藏、替换或移动 3D 单位／地图格，不修改战斗相机。
- UI 需要场景里存在 **active** 的地格对象，名称为 `Cell_<cellId>_<kind>`，且包含可 Raycast 的 `Collider`；`BattleTest1` 的 `TestBattleRuntime` 在 Play 时生成这些对象。
- 旧版程序化棋盘／单位棋子／相机接管已从本包移除；`BattleTutorial` 是旧教学场景，不是当前运行期入口。
- 卡面的正式描述与引用关系来自 `com.unfreeze.eternity.cards` 运行时目录。效果摘要、移动牌和生成牌查询使用 `EffectKind`、参数对象与 `ActionEffectQueries`，不检查具体 instruction 实现类。
- 战斗生命周期包（battleflow v0.4.1）已实现玩家中心镜头、Alt+左键旋转与文本框聚焦时的输入让出；本包只读取相机。
- **关卡目录／解锁仍是占位**：`LifecycleRunState` 只保留 5 个占位关卡、选择与解锁状态；真实关卡数据、跨关流程和存档由后续流程／存档层负责。
- **本次闯关数据来自流程包**：当前牌组（`RunSession.Current.Deck`）、货币（`RunState.Currency`）与关卡奖励（`RewardOffer` / `PendingReward`）由 `com.unfreeze.eternity.run` 持有；`RunSession` 是进程级内存状态，重开进程会丢失。
- 暂停菜单已实现；战斗内核的“逐步／可暂停时序演出”仍未实现。

## 当前功能

### 战斗内 UI

- **HUD**：时尺、回合／阶段、主角 HP／盾／速度／状态、准备区容量与队列、附着武备、可点击的抽牌堆／弃牌堆／消耗牌堆按钮、日志、速度 1×/2×/4×、结束回合。
- **牌堆查看**：顶部右侧与左下角的「抽牌堆／弃牌堆／消耗牌堆」计数都是按钮。点击后打开只读覆盖层，逐张列出该牌堆当前卡牌（当前费用、类别、目标、标签、引用与完整描述），按卡牌编号整理，不显示牌堆顺序；关闭按钮或 Esc 返回。查看期间其他战斗操作不可用。
- **右上角操作**：等大的「暂停」与「牌组」按钮（牌组在暂停左侧）。暂停菜单包含「继续游戏」「重开本局」「回到选关」；牌组按钮打开「牌组构筑」面板。
- **牌组面板（本次闯关构筑）**：读取 `RunSession.Current.Deck.GetCounts()` 和 `ActionCatalog` 元数据，按卡牌种类汇总本次闯关牌组（费用、类别、目标、正式描述、数量、总张数）；不包含本场临时生成牌，也不提供逐张增减按钮。面板顶部「控制台」按钮或 F9 可打开构筑控制台；修改牌组后通过 `RunDeck.Changed` 实时刷新。
- **构筑控制台**：`DeckConsoleOverlay` 是跨场景保留的浮层，F9 随时开关。输入 `add`、`remove`、`set`、`list`、`clear`、`reset`、`help`（及中文别名）修改 `RunSession.Current.Deck`；命令由 `com.unfreeze.eternity.run` 的 `DeckConsole` 执行，日志显示结果与警告。修改只影响之后的战斗，已在进行的战斗仍使用开始时的牌堆快照。打开控制台期间，战斗操作、手牌选择 Esc、说明弹窗 Esc 与镜头键鼠输入被让出给控制台。没有当前闯关时控制台仍可打开，但会提示先开始游戏。
- **手牌卡面**：费用、名称、类别、正式描述、目标模式、射程／范围、消耗／逆构／武备／需选牌标签；悬停说明、选牌约束与不可用原因。描述保留运行时原文及其换行，不额外硬拆句；卡面加高、加宽并按宽度自然换行，长句使用更大的字号。
- **卡面引用**：卡面文本直接使用运行时目录的正式 `Description`；被引用的牌显示 `引用·名称` 标签。没有正式元数据时回退到效果摘要，生成牌摘要也会写出名称。
- **悬停引用小卡**：悬停在有引用的手牌上时，说明面板右侧显示被引用牌的迷你卡面。
- **手牌瞄准线**：按住拖动可打出的手牌时卡片留在手牌原位；从卡片顶部到指针画一根屏幕空间瞄准线，线头显示 `⊕` 临时瞄准标志；合法目标为青色，非法目标为红色；松开提交，右键／Esc 取消。
- **出牌方式**：自身牌、单体敌方牌、指定格牌、移动牌；需要选择手牌的行动进入选牌覆盖层（把牌拖到另一张手牌上可作为预选），也支持逆构准备牌。已标记的移动牌在准备时仍选择路径，路径会随准备牌保存，逆构触发时再在触发结算阶段执行移动。
- **移动伤害牌**：move.with_damage 按移动牌处理；UI 用 ActionEffectQueries.GetMovementTraits 取得包含穿透 Ghost 的寻路词条，允许选择经过敌方单位、落点在空格的路径。
- **触发与高阶基元**：UI 不执行触发/条件，只消费战斗包注册后的效果；`ActionEffectQueries` 会递归 `sequence.effect` / `conditional.effect` / `repeat.effect`，效果摘要给出简短文案，卡面正式描述仍来自卡牌运行时目录。
- **打出限制与落点**：卡牌打出前会检查 `BattleEngine.GetPlayRestrictionFailure`；召唤/目标格传送牌只把空且可通行的格子标为合法目标；动态射程牌的面板显示 `x` 等公式标签。
- **手牌选择**：需要 `SelectedCardIds` 的行动通过 `ActionEffectQueries.GetHandSelectionRequirement(definition)` 取得统一的最小/最大选牌约束（含嵌套高阶效果），再结合 `ActionDefinition.RangeFormula` 确定选牌顺序。覆盖层排除正在打出的牌（仅逆构选牌时排除已逆构牌），显示可选牌、已选数量与约束；确认后把所选实例 ID 填入 `ActionPlayRequest.SelectedCardIds`，取消／Esc 中止。
- **选牌与战场预览**：覆盖层内「查看战场」隐藏选牌界面并保留当前选择，顶部小条可「返回选牌」或「取消」；预览期间镜头、地格悬停与敌人意图提示仍可用，其他牌不可操作。静态目标牌先选择目标再选牌，`RangeFormula` 动态射程牌先选牌，确认后需再次拖拽该牌选择目标，合法目标格由 `ResolveRange` 计算。
- **UI 提示**：在场景地格上放临时威胁红格、行动范围、范围模板、路径、悬停格、移动预测线／落点圈、来源连线、意图小图标。
- **预测**：沿锁定意图顺序模拟移动与攻击；红格按最终站位／锁定攻击中心解析；悬停受击格时按来源与伤害类型汇总；读取 `enemyai` 自定义攻击步骤公开的 `Region`／`CenterCellId`／`DamageType`。
- **事件反馈**：日志、伤害／护盾／阵亡／逆构拦截飘字。
- **关卡奖励**：战斗胜利时调用 `RunSession.Current.OpenStageClearReward()`，奖励窗口显示 `RewardOffer` 的货币与 3 张候选牌；选择 1 张后调用 `TryClaimReward`，由 Run 包把牌加入本次牌组、增加货币并清空待领取奖励，然后返回选关。若场景重载时 `PendingReward` 仍存在，窗口会直接恢复显示，不会再次生成奖励。通关后的关卡解锁仍使用占位关卡状态。

### 生命周期界面与场景

- **StartMenu**：`开始游戏`、`继续游戏`、`存档选择`、`卡牌百科`。
  - `开始游戏` 调用 `RunSession.StartTestRun()` 创建本次闯关，并重置占位关卡进度后进入选关。
  - 其余按钮当前打开占位说明框。
- **LevelSelect**：5 个占位关卡，初始只解锁第 1 关；已通关的关卡显示「已完成」并解锁下一关；顶部显示本次闯关货币；可返回标题。
  - 货币读取 `RunSession.Current.Currency`；没有活动闯关时显示「尚无当前闯关」。
  - 点击已解锁关卡会确保存在当前闯关并统一加载 `BattleTest1`（关卡调用占位）；没有活动闯关时以 `RunSession.EnsureTestRun()` 兜底。
  - 左下角有「构筑控制台」按钮，可在进入战斗前调整本次牌组。
- **Screens and bootstrapping**：`StartMenu` 与 `LevelSelect` 是空场景，Play 时由 `LifecycleUiBootstrap` 创建相机、EventSystem、Canvas 与界面。`LifecycleUiBootstrap` 同时订阅 `SceneManager.sceneLoaded`，确保通过选关返回战斗时仍会补建战斗 UI。
- **Scene loading**：编辑器内通过 `EditorSceneManager.LoadSceneInPlayMode` 按资产路径切换，所以两个新场景目前不要求加入 Build Settings。

## 如何尝试

1. 用 Unity 2022.3 打开 `Unfreeze the Eternity/Unfreeze the Eternity`。
2. 打开 `Assets/Scenes/StartMenu.unity` 并按 Play（该场景在 Play 前为空，UI 在运行时构建）。
3. 点「开始游戏」→ 选关；点击第 1 关进入 `BattleTest1`（占位关卡调用，关卡入口会确保已有本次闯关）。
4. 战斗内右上角可打开「暂停」和「牌组构筑」。暂停菜单可继续、重开当前战斗或回到选关。
5. 战斗胜利后会弹出 Run 包生成的关卡奖励。选择一张牌并确认后回到选关，第 2 关解锁，货币和本次闯关牌组已由 Run 包更新。
6. 也可直接打开 `BattleTest1.unity` 按 Play 测试战斗内按钮与奖励；默认占位关卡为第 1 关。
7. 战斗中用 `01028 看破` 生成 `01005 见切`，把 `见切` 拖到主角所在格或另一张手牌：合法目标落下后会打开手牌选择覆盖层。覆盖层可「查看战场」「返回选牌」「取消」；Esc 也会中止选牌。
8. 点击顶部右侧或左下角的「抽牌堆／弃牌堆／消耗牌堆」按钮可打开牌堆查看覆盖层；覆盖层不显示牌堆顺序，Esc 或「关闭」返回战斗。

构筑控制台：任何时候按 F9，或从选关界面左下角「构筑控制台」、战斗牌组面板右上角「控制台」打开。常用命令：`list`、`add 01002 2`、`add 绝空 2`、`remove 01001 all`、`set 01002 3`、`reset`、`clear`、`help`。控制台打开时 Enter 执行、Esc 关闭；F9 可再次开关。

镜头输入以 `BattleCameraRig` v0.4.1 为准：Alt+左键旋转、中键／WASD 平移、滚轮缩放、Home 重置；文本框聚焦时镜头输入暂时让出。

## 当前限制／待对接

1. **关卡目录／解锁仍为占位**：5 个关卡、已通关标记与解锁仍由 `LifecycleRunState` 的内存状态管理；不写存档。`继续游戏`、`存档选择`、`卡牌百科` 仍为占位。正式关卡数据、存档与跨场景流程由流程／存档层负责。
2. **战斗使用 Run 牌组；当前 56 张均有战斗定义**：`TestBattleRuntime` 在存在活动闯关时会用 `RunSession.Current.Deck.ActionIds` 构建牌堆；无活动闯关时退回场景配置牌组。若以后出现仅目录牌，控制台允许添加但会给出警告；这类牌会让下一场战斗的 `TestBattleEngineFactory` 报错并阻止进入战斗。跨关 HP 等继承也未接。
3. **奖励候选过滤已接入**：Run 包默认只把有战斗定义、非派生、非初始牌组中的牌放入 3 个奖励候选；对应开关在 `RunRewardSettings`，不再需要在 UI 侧过滤。当前 56 张均已接入，候选池为 48 张。
4. **构筑控制台当前定位为测试／开发工具**：牌组面板仍没有逐张加减按钮；编辑通过 F9／面板内控制台命令完成。控制台只改进程内 `RunSession` 的当前牌组，不落盘，没有存档或权限限制；`Game` 下也保留。
5. **成功／失败流程**：只有战斗胜利会调用 `OpenStageClearReward` 并解锁占位关卡；失败仍沿用旧的结算遮罩。`RunSession.EndRun()` 由谁触发尚未接入。
6. **关卡调用**：按要求占位；所有已解锁关卡点击都进入同一 `BattleTest1`。
7. **Build Settings 未配置**：编辑器内可运行；要打包需要把 `StartMenu`、`LevelSelect`、`BattleTest1` 加入 Build Settings（`BattleTest1` 是否纳入仍是主控／战斗生命周期未决事项）。
8. **重开本局语义**：当前实现为重新加载当前战斗场景，保留占位闯关进度；不是重置整轮选关。
9. **C2 每牌操作字段仍未落地**：复杂顺序牌（如「散千乌」「袈裟斩」）仍受通用推导限制。
10. **卡面信息**：正式 Description 已接入；稀有度／关键词展示、正式图标与美术键尚未接入。
11. **时序演出**：暂停菜单已实现，但可逐步播放的战斗时序表演层尚未实现。
12. **卡面描述与牌堆查看、手牌选择覆盖层、新生命周期界面、暂停／牌组面板、奖励框与跨场景加载尚未进行 Unity Play Mode 人工走查**（离线编译与逻辑测试已通过）。
13. **美术／音频**：全部占位；无正式图标、立绘、卡面插画、音效。
14. **逆构移动的选路时点**：已标记移动牌在准备时选路，逆构触发时执行；触发时暂停敌方阶段再现场选路的交互尚未实现（需要可暂停/恢复的敌方阶段链路）。
15. **选牌识别的覆盖范围**：当前选牌需求通过战斗包 `ActionEffectQueries.GetHandSelectionRequirement` 读取 `exhaust.selected_hand`、`counter.mark`、第二批的 `discard.selected_hand` 等已实现约束，并叠加 `RangeFormula`。`01019 散千乌` 的 `ActionDefinition` 已接入；动态射程先选牌分支已有逻辑测试覆盖，但尚未在 Unity PlayMode 中用真实卡牌人工走查。
16. **第二批机制**：`01037 转心架势` 使用出牌前严格两张弃牌选择；`01042/01045/01055/01056` 使用效果结算后的延迟弃牌选择（`BattleEngine.ResolvePendingDiscard` + 选牌面板）；`01054 线圈斩击` 以 2 格内目标格确定 120° 扇形方向，扇形范围预览尚待补齐（见卡牌库 open_items）。

## 交接所需条件

- 场景地格：active，名称 `Cell_<cellId>_<kind>`，有 Collider。
- 战斗镜头：`Camera.main` 为场景层控制的相机；UI 只读取它做射线拾取和世界到屏幕的投影。
- 单位：由场景层与 `BattleEngine` 同步；UI 不创建 HP 条或棋子。
- UI 叠加提示与瞄准线在默认层／Overlay Canvas。
- 流程接入说明见 [UI会话：流程牌组与奖励接入落地](../../../AI交流区/UI会话_流程接入落地_20261221.md)。
- 手牌选择交互见 [UI会话：手牌选择交互与战场预览](../../../AI交流区/UI会话_手牌选择交互与战场预览_20261221.md)。

## 目录

```text
com.unfreeze.eternity.battleui/
  package.json
  README.md
  Runtime/
    Unfreeze.Eternity.BattleUI.asmdef
    BattleUiBootstrap.cs           检测 BattleHost 后创建 UI 控制器（首场景）
    BattleUiController.cs          引擎读取、事件、手牌拖拽、目标判定、HUD 联动
    BattleUiController.HandSelection.cs  手牌选择阶段、SelectedCardIds 与动态射程接线
    BattleUiController.Piles.cs   抽/弃/消耗牌堆查看接线与模态开关
    BattlePilePanel.cs            抽/弃/消耗牌堆只读查看覆盖层
    DeckConsoleOverlay.cs          全局 F9 构筑控制台（命令、日志、输入拦截与跨场景保留）
    HandSelectionSpec.cs           由 ActionEffectQueries 与 RangeFormula 推导选牌约束
    BattleHandSelectionPanel.cs    选牌覆盖层、查看战场/返回选牌
    BattleSceneOverlay.cs          只读场景地格：叠加提示、连线、意图图标、拾取
    BattleHud.cs                   UGUI 布局、面板、瞄准线与右上角暂停／牌组按钮
    CardView.cs                    手牌卡面与指针事件
    IntentPreview.cs               从锁定意图推导移动／攻击／威胁
    CardInfoFormatter.cs           费用、类别、正式描述、标签、引用与提示文本
    UiFactory.cs / BattleUiVisuals.cs / …
    Lifecycle/
      LifecycleUiBootstrap.cs      场景加载监听；生命周期 UI 与跨场景战斗 UI 补建
      LifecycleSceneNavigator.cs   编辑器按路径切场景（Build 下需 Build Settings）
      LifecycleRunState.cs         占位五关的选择／解锁状态
      StartMenuScreen.cs           开始游戏场景
      LevelSelectScreen.cs         选关场景
      LifecycleMessageDialog.cs    占位说明弹窗
      BattlePausePanel.cs          暂停菜单
      BattleDeckPanel.cs           本次闯关构筑面板
      BattleRewardPanel.cs         关卡奖励窗口
      BattleUiController.Lifecycle.cs  战斗 UI 的暂停／牌组／奖励接入（RunSession）
    Shaders/BattleUiTransparent.shader（旧不透明 shader 暂留，不再用于地图）
```

工程场景：

- `Assets/Scenes/StartMenu.unity`（运行时构建 UI）
- `Assets/Scenes/LevelSelect.unity`（运行时构建 UI）

离线编译与逻辑测试：

```powershell
dotnet build Tools/BattleUi.Compile/BattleUi.Compile.csproj -c Release
dotnet run --project Tools/BattleUi.LogicTests/BattleUi.LogicTests.csproj -c Release
```

`BattleUi.LogicTests` 覆盖：

- 手动「移动后攻击」意图的落点、攻击格按移动后位置解析、多值相加与段数保留；
- 接入 `EnemyAiTestContent` / `EnemyAiPlanner` 后，`EnemyAiAttackStep` 的伤害格可被 UI 预览读取；
- 卡面描述／引用解析与效果基元摘要；
- 生命周期与 Run 集成：开始新闯关、牌组初始数据、三选一奖励、领取加牌／货币／清理待领、占位关卡解锁与进程内状态重置；
- 手牌选择：`01005` 的选牌识别、统一需求 API 的约束读取、动态射程、嵌套高阶效果与手动标记卡。

当前共 53 项 PASS。这些验证不替代 Unity Play Mode 人工走查。
