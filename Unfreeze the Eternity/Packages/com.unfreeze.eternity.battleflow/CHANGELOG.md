# Changelog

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
