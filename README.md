# Unfreeze the Eternity

以「时间」为核心资源的六边形战术牌组构筑 Roguelike（暂定名，开发中）。

> 故事发生在神代陨落、人代以科技延续的星球：垂死的神明把神代的人与景象封存在时间空洞中，而如今空洞开始解冻。项目当前优先验证 Roguelike 战斗与闯关核心，故事模式另行推进。

GitHub 仓库：https://github.com/RuamaShikaze/Unfreeze_the_Eternity  
当前进度归档：`archive-2026-12-22`

## 当前状态（2026-12-22）

项目目前处于 **可玩战斗/闯关原型** 阶段：29 张行动已全部接入战斗，开始界面 → 选关 → 测试战斗 → 奖励 → 返回选关的链路已接上；但关卡目录、角色 HP 跨关、失败结束与存档仍是占位或未接完。

- Unity：2022.3.0f1c1。
- 本地 UPM 包（9 个）：

| 包 | 版本 | 作用 |
|---|---:|---|
| `com.unfreeze.eternity.map` | 0.4.0 | 六边形地图、区域模板、地图/区域编辑器、出生点/槽位 |
| `com.unfreeze.eternity.battle` | 0.2.0 | 战斗内核、效果基元、触发/条件/变量、时尺/费用/伤害/移动与逆构 |
| `com.unfreeze.eternity.enemyai` | 0.2.0 | 敌人意图规划、仇恨/目标/嘲讽、攻击中心与朝向、护盾/增益步骤 |
| `com.unfreeze.eternity.cards` | 0.4.0 | 29 张行动的展示元数据与 29 张战斗定义 |
| `com.unfreeze.eternity.battleui` | 0.3.0 | 战斗 HUD、手牌选择/瞄准、目标/范围/意图提示、开始/选关/牌组/奖励 UI |
| `com.unfreeze.eternity.battleflow` | 0.4.1 | BattleTest1 场景、运行期搭建、镜头与单位表现、Run 牌组注入 |
| `com.unfreeze.eternity.run` | 0.2.0 | 本次闯关的牌组、构筑控制台、关卡奖励、货币与简单进度 |
| `com.unfreeze.eternity.carddb` | 0.2.0 | Unity Editor 行动库编辑器（中文字段、枚举/外键选择、关联数据页） |
| `com.unfreeze.eternity.enemydb` | 0.1.0 | Unity Editor 敌人库编辑器（中文字段、枚举/外键、关联数据页） |

- 场景：`StartMenu`、`LevelSelect`、`BattleTest1`、`BattleTutorial`、`SampleScene`。`Build Settings` 仍为空，打包前需加入 `StartMenu`、`LevelSelect`、`BattleTest1`。
- 当前测试战斗：`Assets/Scenes/BattleTest1.unity`（TestMap1、测试牌组、`test_hero` HP 50、2 个测试敌人 0101/0102；使用 EnemyAI、Cards 运行时目录与 BattleUI）。
- 当前牌组与奖励：`run` 包维护本次闯关牌组；F9/选关/牌组面板可打开构筑控制台；胜利生成 3 选 1 奖励与货币，领取后加入牌组；战斗读取当前 `RunSession` 牌组。
- 行动：29/29 张已接入；以共享效果基元 + 本牌参数组合，支持 X 费、动态射程、打出限制、触发/条件/重复、召唤/传送/嘲讽等机制。行动库为 29 张、45 条效果；内容校核 17 张完整、6 张含推补、6 张有待补。
- 敌人库 v0.4：5 个测试敌人、13 个意图、13 条意图步骤、13 条 AI 规则、7 个攻击模板；敌人 ID 已改为四位数 `0101`–`0105`（前两位阶段、后两位编号），全部仍为测试/占位内容。
- 离线验证（2026-12-22 实测）：8 个测试工程共 **272 项通过**；10 个离线编译工程全部通过；卡牌库、敌人库校验通过；运行时卡牌元数据与 enemyai 内容生成检查为最新。
- 美术：已产出 01 号主角立绘提示词与初稿 `美术资源/01_立绘.jpeg`；尚未接入游戏 UI。
- Unity 主工程最近一次编译日志为成功；仍缺少人工 Play Mode 走查与真实键鼠输入验收。

## 仓库结构

```text
D:\Unfreeze the Eternity\
├─ Unfreeze the Eternity\     Unity 2022.3 工程（Assets / Packages / ProjectSettings）
├─ Tools\                     离线 .NET 测试与编译工程（18 个）
├─ 卡牌库\                     行动 SQLite 测试库 v0.2（test.db、schema、tools、backups）
├─ 敌人库\                     敌人 SQLite 测试库 v0.4（test.db、schema、tools、regions_export）
├─ 美术资源\                   01 号主角立绘初稿
├─ AI交流区\                   本地开发与协作记录（仅本地保留，不纳入仓库）
├─ 《Unfreeze the Eternity》...单页说明书（初版）.docx
├─ 卡牌与效果.txt
└─ README.md
```

`Library/`、`Temp/`、`Logs/`、`.vs/`、生成的 `.csproj`/`.sln`、`bin/`/`obj/` 等构建产物在 `.gitignore` 中排除。`AI交流区/`、`acl-recovery/` 与 `agent-team-drill/` 只作本地保留。

## 打开与运行

1. 用 Unity 2022.3.0f1c1 打开子目录 `Unfreeze the Eternity/`。
2. 打开 `Assets/Scenes/StartMenu.unity`，从开始界面进入；或直接打开 `Assets/Scenes/BattleTest1.unity` 进入测试战斗。
3. 当前 5 个关卡均为占位关卡，均进入 `BattleTest1`；奖励领取后返回选关。
4. 编辑器内用场景路径切换；如在打包后运行，先把 `StartMenu`、`LevelSelect`、`BattleTest1` 加入 Build Settings。
5. 人工 Play Mode 走查尚未完成；如 Console 出现旧编译错误，请先刷新脚本或重新打开 Unity。

## 离线测试与数据校验

要求 .NET 7 SDK；数据校验脚本要求 Python。

```powershell
dotnet run --project Tools/MapCore.Tests/MapCore.Tests.csproj -c Release           # 51
dotnet run --project Tools/BattleCore.Tests/BattleCore.Tests.csproj -c Release     # 102
dotnet run --project Tools/EnemyAi.Tests/EnemyAi.Tests.csproj -c Release          # 18
dotnet run --project Tools/EnemyDatabase.Tests/EnemyDatabase.Tests.csproj -c Release # 8
dotnet run --project Tools/CardCatalog.Tests/CardCatalog.Tests.csproj -c Release  # 20
dotnet run --project Tools/CardDatabase.Tests/CardDatabase.Tests.csproj -c Release # 8
dotnet run --project Tools/BattleUi.LogicTests/BattleUi.LogicTests.csproj -c Release # 50
dotnet run --project Tools/RunCore.Tests/RunCore.Tests.csproj -c Release          # 15

python 卡牌库/tools/validate_test_db.py
python 敌人库/tools/validate_test_db.py
```

Unity 战斗场景的批处理/PlayMode 测试由开发侧在隔离副本中执行，相关结果记录在内部交付文档中，不在上述 272 项离线测试内。

## 已知缺口与注意事项

- 战斗核心仍有部分旧默认口径未同步：时尺无硬上限（当前 999 占位）、`modify_cost` 的逐条 scope / `affects_x=false`、武备战末回牌组等。
- 卡牌数据与运行时仍有几处待同步：`01008` 的旧诱饵半径仍写 1（运行时按 1 HP、半径 2）、`01025` 的 `area_center` 残留、`01013`/`01019` 旧待办说明；6 张牌仍为 pending；`build_test_db.py` 内嵌源数据已落后，不要用 `--force` 覆盖当前库。
- 流程层：5 个关卡、解锁、当前关与货币仍是占位；无存档落盘；主角 HP 跨关继承、失败结束流程尚未接入；继续游戏/存档选择/卡牌百科为占位；Build Settings 仍为空。
- Unity 人工 Play Mode 与真实键鼠输入尚未走查；01019 散千乌的真实牌选牌流程、从开始菜单到奖励返回的完整链路尚待人工验证。
- 敌人与数值、英文名、稀有度多为占位/暂定；历史文档中的旧敌人 ID 未全部改写，当前以敌人库 v0.4 与代码为准。
- 战斗包内部 `ActionCategory.Equipment` 与行动库 `category=equipment` 实际表示“武备”而非装备，后续建议统一重命名。
- 仓库尚无 LICENSE 文件；正式公开或商用发布前需要决定许可与署名方式。

## 文档入口

- [卡牌与效果](卡牌与效果.txt) — 原始行动文本
- [单页说明书](<《Unfreeze the Eternity》（暂定名）单页说明书（初版）.docx>) — 原始设计说明
- 包文档：[地图](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.map/README.md>)、[战斗](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battle/README.md>)、[EnemyAI](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemyai/README.md>)、[Cards](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.cards/README.md>)、[BattleUI](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battleui/README.md>)、[BattleFlow](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.battleflow/README.md>)、[Run](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.run/README.md>)、[CardDB](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.carddb/README.md>)、[EnemyDB](<Unfreeze the Eternity/Packages/com.unfreeze.eternity.enemydb/README.md>)
- 数据文档：[卡牌库 README](卡牌库/README.md)、[敌人库 README](敌人库/README.md)、[敌人库总结](敌人库/敌人库总结.md)
