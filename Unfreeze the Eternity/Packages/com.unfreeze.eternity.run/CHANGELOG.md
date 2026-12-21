# Changelog

## 0.2.0 — 2026-12-21

- 新增 `DeckConsole` / `DeckConsoleResult`：`add`、`remove`、`set`、`list`、`clear`、`reset`、`help` 文本命令与中文别名，供 UI 控制台和测试复用。
- `RunState` 新增 `InitialDeckActionIds` 与 `ResetDeckToInitial()`，重置时保留同一个 `RunDeck` 实例。
- 奖励默认规则新增：排除没有战斗定义的牌、`派生牌` 关键词牌与初始牌组中的牌；`RunRewardSettings` 增加 `RequireBattleReady`、`ExcludeDerivedCards`、`ExcludeInitialDeckCards` 开关。
- `RewardGenerator.GetCandidates` / `GenerateOffer` 新增初始牌组参数；启用初始牌组排除时未提供初始牌组会抛错。
- `RunCore.Tests` 增加到 15 项，补充控制台增删改查/校验与过滤后的候选池测试。

## 0.1.0 — 2026-12-21

- 新增 `com.unfreeze.eternity.run`：全局当前闯关 `RunSession`、构筑牌堆 `RunDeck`、`RunState` 与三选一关卡奖励。
- 新增按进度分档的稀有度权重、可替换的 `RunRewardSettings`、确定性 `SeededRunRandom` 与奖励候选生成。
- 新增 `TestRunContent`（test_hero、01 号个人牌库、10 张初始牌组）。
- 新增离线测试 `Tools/RunCore.Tests`（13 项）与 netstandard2.1 编译工程 `Tools/RunPackage.Core`。
