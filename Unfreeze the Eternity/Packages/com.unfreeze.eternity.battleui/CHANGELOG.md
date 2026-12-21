# Changelog

## 0.3.0 — 2026-12-21

- 新增持久化构筑控制台 `DeckConsoleOverlay`：F9 可在任何界面开关；选关界面与战斗牌组面板增加「控制台」按钮。
- 控制台执行 `com.unfreeze.eternity.run` 的 `DeckConsole` 命令（add/remove/set/list/clear/reset/help 及中文别名），修改直接写入本次闯关牌组。
- 牌组面板订阅 `RunDeck.Changed`，控制台改牌后实时刷新；面板提示注明修改只影响之后的战斗。
- 控制台打开期间，战斗输入、手牌选择 Esc 与说明弹窗 Esc 被拦截；`BattleCameraRig` 在文本输入框聚焦时忽略镜头输入（battleflow 0.4.1）。
- 开始界面文案增加 F9 控制台提示，版本标识更新为 0.3.0。

## 0.2.2 — 2026-12-21

- 新增手牌选择覆盖层：用于需要 `SelectedCardIds` 的行动，展示可选牌、已选数量与最少/最多限制；选牌结果随出牌请求提交，取消/Esc 中止。
- 选牌覆盖层提供「查看战场」与顶部「返回选牌」条：隐藏选牌界面后可查看战场、镜头与地格/敌人意图悬停，同时保留当前选择。
- 出牌流程区分静态目标与动态射程：静态目标牌先选定目标再选牌；`ActionDefinition.RangeFormula` 牌先选牌，确认后再拖拽该牌选择目标，合法目标格按 `ResolveRange` 计算。
- 卡面标签与悬停说明显示「需选牌」及选择约束；选牌期间暂停/牌组/结束回合操作被拦截。
- 新增 `HandSelectionSpec` 离线测试，覆盖逆构选牌、动态射程、嵌套高阶效果和手动标记参数。

## 0.2.1 — 2026-12-21

- 接入 `com.unfreeze.eternity.run` 的 `RunSession`：开始游戏创建本次闯关；胜利调用 `OpenStageClearReward()`，奖励窗口直接展示 `RewardOffer`，确认时调用 `TryClaimReward` 并将所选的牌加入本次牌组／结算货币。
- 场景重新加载时若存在 `PendingReward`，奖励窗口会从该待领取奖励恢复显示，不会重复打开奖励。
- 战斗内「牌组」面板改为显示本次闯关构筑 `RunSession.Current.Deck`（使用 `RuntimeActionInfo` 展示全部卡牌，不只是本场战斗牌堆）。
- 占位生命周期状态只保留五个关卡的选择／解锁；货币来源改为 `RunSession.Current.Currency`。
- 离线测试更新为 Run 包集成验证。

## 0.2.0 — 2026-12-21

- 新增游戏生命周期 UI：`StartMenu`、`LevelSelect` 场景与运行时界面；开始游戏、选关、关卡解锁、货币与奖励占位状态。
- 战斗 HUD 新增右上角等大的「暂停」「牌组」按钮；暂停菜单含继续、重开本局、回到选关；牌组面板按卡牌种类显示当前构筑。
- 战斗胜利改为显示关卡奖励窗口：货币、3 张卡牌候选、选 1 张领取并返回选关（奖励当前为占位数据，等待闯关流程会话接入）。
- `LifecycleUiBootstrap` 订阅 `SceneManager.sceneLoaded`，保证跨场景进入 BattleTest1 时仍会补建战斗 UI。
- 新增占位闯关状态与奖励领取的离线测试。
- 逆构准备牌：已标记的移动牌在准备时选择并记录路径，卡面提示说明触发时再结算移动；逆构触发后由战斗包执行完整移动/效果。
- 适配新增基元：`move.with_damage` 作为移动牌选择路径并计入穿透寻路；效果摘要覆盖补牌、消耗手牌、召唤、费用改写、容量提升等新类型。
- 适配触发元数据与高阶基元：`ActionEffectQueries` 递归高阶效果，拖拽/移动查询可看见嵌套移动；效果摘要覆盖 `sequence.effect`、`conditional.effect`、`repeat.effect`。
- 适配费用/打出限制/落点校验：不可打出原因包含打出限制；召唤与目标格传送的合法格会过滤占用与不可通行格；动态射程牌使用 `ActionRangeFormula` 标签显示。

## 0.1.1 — 2026-12-20

- 适配战斗包效果基元化：卡面效果摘要、移动牌判定和生成牌引用查询改用 `EffectUse`、`EffectKind`、参数对象与 `ActionEffectQueries`，不再依赖具体 instruction 类型。
