# CURRENT_STATE

更新时间：2026-12-22 晚（以当前本地工作区为准）  
用途：AI 会话/子代理的当前状态入口；先读本文件，再读任务卡和必要文件。详细历史与规则只按需查 `AI交流区/00_合并总结_20261222.md`（本地备份）。

## 0. 一句话状态

项目处于 **可玩战斗/闯关原型** 阶段：56/56 张行动已接入战斗；开始菜单 → 选关 → BattleTest1 → 胜利三选一奖励 → 返回选关的测试链路已接通；但存档、HP 跨关、失败结束、正式关卡目录和 Unity 人工 PlayMode 验收尚未完成。

## 1. 仓库与版本状态

- Unity：2022.3.0f1c1；工程根目录为子目录 `Unfreeze the Eternity/`。
- Git：本批次（第二批 27 张行动、5 张空战术地图、新包版本、workflow 入口与换行策略）已纳入当前 `main`；上一阶段归档为 `e602eef`（标签 `archive-2026-12-22`，29 张行动 / 272 项测试基线）。
- 如 `git status` 仍有未提交改动，先确认是否为他人正在进行的工作；不要 `git reset`、`git clean` 或回退他人改动。`AI交流区/` 仅本地保留，已忽略。
- `AI交流区/` 只做本地备份，已加入 `.gitignore`，不进 Git/GitHub。当前本地入口为 `AI交流区/00_合并总结_20261222.md`；历史原始会话文档已移入 `AI交流区/归档/原始记录/`，不要默认通读。

## 2. 包（9 个）

| 包 | 版本 | 职责 |
|---|---:|---|
| `com.unfreeze.eternity.map` | 0.4.0 | 六边形地图、区域模板、地图/区域编辑器、出生点/槽位 |
| `com.unfreeze.eternity.battle` | 0.3.0 | 战斗内核、效果基元、触发/条件/表达式、费用/时尺/伤害/移动/逆构 |
| `com.unfreeze.eternity.enemyai` | 0.2.0 | 敌人意图规划、仇恨/嘲讽、攻击中心+6 朝向、护盾/增益步骤 |
| `com.unfreeze.eternity.cards` | 0.5.0 | 56 张行动展示元数据 + 56 张战斗定义 |
| `com.unfreeze.eternity.battleui` | 0.4.0 | 战斗 HUD、手牌选择、开始/选关/牌组/奖励/构筑控制台 UI |
| `com.unfreeze.eternity.battleflow` | 0.4.1 | BattleTest1、运行期搭建、镜头/单位表现、Run 牌组注入 |
| `com.unfreeze.eternity.run` | 0.2.0 | 本次闯关牌组、构筑控制台、奖励、货币与简单进度 |
| `com.unfreeze.eternity.carddb` | 0.2.0 | Unity Editor 行动库编辑器 |
| `com.unfreeze.eternity.enemydb` | 0.1.0 | Unity Editor 敌人库编辑器 |

## 3. 当前可用内容

- 场景：`StartMenu`、`LevelSelect`、`BattleTest1`、`BattleTutorial`、`SampleScene`；`Build Settings` 为空。
- `BattleTest1`：TestMap1、测试牌组、`test_hero`（HP 50）、测试敌人 `0101`/`0102`；接入 EnemyAI、Cards 运行时目录与 BattleUI。
- 牌组/奖励：`RunSession` 维护本次闯关牌组；F9/选关/牌组面板可打开构筑控制台；奖励 3 选 1（当前候选池约 48 张）+ 货币 10（占位）；领取后入牌组并返回选关；战斗读取当前 Run 牌组。
- 地图底图：`Assets/GameData/Maps/` 新增 5 张空战术地图 `Arena_CollapsedRing`（419 格）、`Arena_FracturedOverpass`（324）、`Arena_TwinCore`（440）、`Arena_SectorBlocks`（369）、`Arena_ArcologySpire`（380）；全部单平面、普通可达地格、无出生点/连接/槽位。
- 手牌：选牌覆盖层与“查看战场”预览已实现；01019 动态射程分支有逻辑测试，但真实牌人工走查未做。
- 美术：01 号主角立绘提示词与 `美术资源/01_立绘.jpeg`；未接入 UI/战斗。

## 4. 数据现状

- **卡牌**：56 张行动、89 条效果、64 条行动关键词、5 个区域模板；校核 complete 17 / inferred 26 / pending 13；20 条 open_items。行动类型枚举：attack/insight/equipment/status/quest/story/special/assist（后五类当前无行动）。
- **敌人**：库 v0.4；5 测试敌人（ID `0101`–`0105`）、13 意图、13 步骤、13 AI 规则、7 攻击模板、10 机制说明、17 待办（未解决 10 / 已解决 7）；测试/占位内容。
- **权威源**：当前牌效以 `卡牌库/test.db` 为准；`build_test_db.py` 内嵌数据已落后，**禁止直接 `--force` 覆盖**。改展示/调度字段后重跑 `generate_runtime_catalog.py`；改效果类型/数值/参数组合需同步 `ActionCatalog*.cs`。敌人库改后重跑 `generate_enemy_ai_content.py`。

## 5. 验证（2026-12-22 晚实测）

- 离线测试：**8 个测试工程 / 281 项全部通过**。
  - Map 51、BattleCore 102、EnemyAI 18、EnemyDatabase 8、CardCatalog 26、CardDatabase 8、BattleUI 逻辑 53、Run 15。
- 离线编译：**10 个编译工程全部通过**。
- 数据校验：卡牌库、敌人库均 0 错误 0 警告；当前数据 56 行动 / 89 效果 / 17 complete / 26 inferred / 13 pending / 20 open。
- Unity：主工程当前日志最后一次脚本编译成功；最新程序集时间晚于对应源码。**未做人工 Play Mode 与真实键鼠验收**。

## 6. 主要缺口

1. **Unity 验收**：开始→选关→战斗→奖励→返回完整链路、真实输入、选牌/预览、F9 控制台与镜头互斥均未人工走查；`Build Settings` 仍为空。
2. **流程层**：5 个关卡/解锁/货币仍是占位；无存档落盘；HP 跨关、失败结束、继续游戏/存档选择/卡牌百科未接入。
3. **战斗口径遗留**：时尺无硬上限（当前 999 占位）、`modify_cost` 逐条 scope / `affects_x=false`、武备战末回牌组。
4. **数据同步**：01008 诱饵半径（库中仍为 1，运行时尚为 2）、01025 `area_center` 残留、01013/01019 旧 open_item；20 条 open_items 未关闭；`build_test_db.py` 不可 `--force`。
5. **敌人内容/历史文档**：测试数值与名称占位；历史原始文档含旧 enemy_id，以敌人库 v0.4 与代码为准。
6. **其他**：01019 真实牌、奖励候选、UI 交互人工验证；正式美术/音频/故事模式未开始；无 LICENSE；`ActionCategory.Equipment`/`category=equipment` 实际为“武备”的命名遗留。

## 7. 下一步优先级

1. 人工 Play 一遍 `StartMenu → LevelSelect → BattleTest1 → 奖励 → LevelSelect`，记录 Console/操作问题。
2. 完成流程层的存档、HP 跨关、失败结束与正式关卡/解锁；补齐 Build Settings。
3. 同步剩余战斗口径与数据残留；清点 20 条 open_items。
4. 再进入第二批机制的正式验收、美术/音频与故事模式。

## 8. 相关入口

- 代理工作规则：[AGENTS.md](AGENTS.md)
- 任务卡模板：[TASK_TEMPLATE.md](TASK_TEMPLATE.md)
- 对外项目页：[README.md](README.md)
- 当前阶段完整合并总结（本地）：[AI交流区/00_合并总结_20261222.md](AI交流区/00_合并总结_20261222.md)
- 原始会话备份（本地，历史细节）：`AI交流区/归档/原始记录/`
