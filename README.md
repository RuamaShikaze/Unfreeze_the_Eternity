# Unfreeze the Eternity

以「时间」为核心资源的六边形战术牌组构筑 Roguelike（暂定名，开发中）。

> 故事发生在神代陨落、人代以科技延续的星球：垂死的神明把神代的人与景象封存在时间空洞中，而如今空洞开始解冻。项目当前优先验证 Roguelike 战斗核心，故事模式另行推进。

GitHub 仓库：https://github.com/RuamaShikaze/Unfreeze_the_Eternity

## 当前状态（2026-12-18 夜间）

项目目前处于 **可运行战斗原型 / 垂直切片** 阶段：已有测试战斗场景、战斗核心、地图、敌人 AI、行动测试库、运行时行动目录、战斗 UI 与离线测试工具；尚未完成完整的 Roguelike 闯关流程、奖励/存档、正式内容与故事模式。

- Unity：2022.3.0f1c1。
- 本地 UPM 包（7 个）：

| 包 | 版本 | 作用 |
|---|---:|---|
| `com.unfreeze.eternity.map` | 0.4.0 | 六边形地图、区域模板、地图/区域编辑器、出生点/槽位 |
| `com.unfreeze.eternity.battle` | 0.1.0 | 战斗内核、牌堆/时尺/伤害/移动、逆构独立模块 |
| `com.unfreeze.eternity.enemyai` | 0.2.0 | 敌人意图规划、攻击中心与朝向、护盾/增益步骤 |
| `com.unfreeze.eternity.cards` | 0.1.0 | 29 张行动的展示元数据与 7 张已实现的战斗定义 |
| `com.unfreeze.eternity.battleui` | 0.1.0 | 战斗 HUD、手牌交互、意图/范围提示与卡面信息 |
| `com.unfreeze.eternity.battleflow` | 0.3.0 | BattleTest1 场景、运行期搭建、镜头与单位表现 |
| `com.unfreeze.eternity.carddb` | 0.1.0 | Unity Editor 内的 SQLite 行动库编辑器 |

- 当前测试战斗：`Assets/Scenes/BattleTest1.unity`（TestMap1、测试牌组、`test_hero` HP 50、2 个测试敌人；使用 EnemyAI、Cards 运行时目录与 BattleUI）。
- 行动库 v0.2：29 张行动、45 条有序效果；仅 7 张已有战斗定义；27 张含推补、2 张待补（布置诱饵、散千乌），0 张标记为完整。
- 敌人库 v0.3：5 个测试敌人、13 个意图、13 条意图步骤、13 条 AI 规则、7 个攻击模板；全部仍属测试/占位内容。
- 离线验证：6 个测试工程共 168 项通过；8 个离线编译工程全部 0 错误 0 警告；卡牌库与敌人库校验通过。
- 尚未完成：完整闯关/关卡选择/奖励/货币/存档流程、22 张行动的运行时战斗定义、战斗核心最新规则同步、Unity 人工 Play Mode 验收、暂停/逐步演出、正式美术/音频与故事模式。

## 仓库结构

```text
D:\Unfreeze the Eternity\
├─ Unfreeze the Eternity\     Unity 2022.3 工程（Assets / Packages / ProjectSettings）
├─ Tools\                     离线 .NET 测试与编译工程
├─ 卡牌库\                     行动 SQLite 测试库 v0.2（test.db、schema、tools）
├─ 敌人库\                     敌人 SQLite 测试库 v0.3（test.db、schema、tools）
├─ 《Unfreeze the Eternity》...单页说明书（初版）.docx
├─ 卡牌与效果.txt
└─ README.md
```

`Library/`、`Temp/`、`Logs/`、`.vs/`、生成的 `.csproj`/`.sln`、`bin/`/`obj/` 等构建产物在 `.gitignore` 中排除。`AI交流区/`（本地开发与协作记录）、`acl-recovery/` 与 `agent-team-drill/` 也只作本地保留，不纳入仓库。

## 打开与运行

1. 用 Unity 2022.3.0f1c1 打开子目录 `Unfreeze the Eternity/`。
2. 打开 `Assets/Scenes/BattleTest1.unity`，进入 Play Mode。
3. 该场景会自动搭建地图地格、单位、镜头、战斗引擎和 UI；当前只有测试牌组与 7 张可战斗行动。
4. 主创本机的人工 Play Mode 走查尚未完成；如 Console 出现旧编译错误，请先刷新脚本或重新打开 Unity。

## 离线测试与数据校验

要求 .NET 7 SDK；数据校验脚本要求 Python。

```powershell
dotnet run --project Tools/MapCore.Tests/MapCore.Tests.csproj -c Release          # 51
dotnet run --project Tools/BattleCore.Tests/BattleCore.Tests.csproj -c Release    # 64
dotnet run --project Tools/EnemyAi.Tests/EnemyAi.Tests.csproj -c Release         # 17
dotnet run --project Tools/CardCatalog.Tests/CardCatalog.Tests.csproj -c Release # 8
dotnet run --project Tools/CardDatabase.Tests/CardDatabase.Tests.csproj -c Release # 8
dotnet run --project Tools/BattleUi.LogicTests/BattleUi.LogicTests.csproj -c Release # 20

python 卡牌库/tools/validate_test_db.py
python 敌人库/tools/validate_test_db.py
```

Unity 战斗场景的批处理/PlayMode 测试由开发侧在隔离副本中执行，相关结果记录在内部交付文档中，不在上述 168 项离线测试内。

## 已知缺口与注意事项

- 战斗核心包仍带部分旧默认规则（X 费/时尺/取整/武备去向等），需要与最新主控口径同步。
- 只有 7/29 张行动具备运行时战斗定义；测试敌人、数值、英文名与稀有度多为暂定内容。
- 流程层（闯关、关卡选择、奖励、存档）尚未实现，相关设计仍待确认。
- 战斗 UI 已实现 HUD、拖拽瞄准、范围/意图预览与卡面引用；每张牌的通用操作序列、暂停/逐步演出尚未完成。
- 战斗包内部 `ActionCategory.Equipment` 与行动库 `category=equipment` 实际表示“武备”而非装备，后续建议统一重命名。
- 仓库尚无 LICENSE 文件；正式公开或商用发布前需要决定许可与署名方式。

## 文档入口

- [卡牌与效果](卡牌与效果.txt) — 原始行动文本
- [单页说明书](<《Unfreeze the Eternity》（暂定名）单页说明书（初版）.docx>) — 原始设计说明
- 包文档：[地图](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.map/README.md>)、[战斗](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/README.md>)、[EnemyAI](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/README.md>)、[Cards](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.cards/README.md>)、[BattleUI](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battleui/README.md>)、[BattleFlow](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battleflow/README.md>)、[CardDB](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.carddb/README.md>)
- 数据文档：[卡牌库 README](卡牌库/README.md)、[敌人库 README](敌人库/README.md)
