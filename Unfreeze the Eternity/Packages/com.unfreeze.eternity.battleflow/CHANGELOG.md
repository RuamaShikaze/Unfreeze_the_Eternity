# Changelog

## 0.4.1 — 2026-12-21

- `BattleCameraRig` 在 UI 文本输入框聚焦时跳过镜头键鼠输入，避免在构筑控制台输入命令时移动／缩放镜头。

## 0.4.0 — 2026-12-21

- `TestBattleRuntime.BuildBattle()` 在存在当前闯关（`RunSession.Current`）时，改用 `RunSession.Current.Deck.ActionIds` 作为本场抽牌堆；无当前闯关时回退 `TestBattleConfigAsset.deck`。
- 新增 `TestBattleRuntime.useRunDeckWhenAvailable`（默认 true）与 `UsedRunDeck` 只读属性。
- `TestBattleEngineFactory.Create` 新增接受牌组 ID 列表的重载（原四参数签名保留）；牌组 ID 通过 `ActionCatalog` 解析，缺少战斗定义时明确报错。
- 新增对 `Unfreeze.Eternity.Run` 的程序集引用。
- `TestBattleEngineFactory` 构造 EnemyAI 规划器时注入 `TauntStatusRangeProvider`，使召唤物嘲讽半径按 `taunt` 状态层数生效。

## 0.3.1 — 2026-12-20

- `TestBattleEngineFactory` 注册 `ActionCatalogDefinitionResolver.Instance`，保证 `generate.cards` 可按行动 ID 解析并保持共享卡牌定义。

## 0.3.0 — 2026-12-18

- 接入 `com.unfreeze.eternity.cards` v0.1：test 牌组战斗定义改用 `ActionCatalog.CreateSupportedDefinitionMap()`；`TestBattleContent` 只保留牌组顺序。
- 镜头改为以玩家单位／地格为旋转与视觉中心；玩家移动后自动跟随。
- 镜头旋转输入改为 Alt + 左键；该手势暂时屏蔽 UI EventSystem，避免与手牌瞄准、按钮点击冲突；右键不再用于旋转。
- 新增镜头跟随目标接口 `BattleCameraRig.SetFollowTarget`，并更新 README、自测与 PlayMode 验证。

## 0.2.0 — 2026-12-18

- 新增 BattleTest1 测试战斗：TestMap1 + EnemyAI 测试敌人 + test 牌组。
- 新增 3D 运行时表现：HexFloor 预制体地格、单位预制体、Pick collider、单位 HP 浮字、自由镜头。
- 新增 Play 时自动搭建入口 `TestBattleRuntime` 与数据资产 `TestBattleConfigAsset`。
- 新增 BattleHost 外部引擎安装接口（`SetExternalEngineMode` / `InstallExternalEngine`）。
- 新增编辑器生成窗口 `Test Battle Scene` 与批处理自测。
- 旧 BattleTutorial 教学场景保留，但不再是运行期入口。

## 0.1.0 — 2026-12-18

- 首个编辑器教学版本：BattleRoot/BattleHost 讲解、对象生命周期、时序实验室与 `BattleTutorial.unity`。
