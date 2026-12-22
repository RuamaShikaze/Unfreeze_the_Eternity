# AGENTS.md — AI 开发入口

> 先读 `CURRENT_STATE.md`；接到功能任务时先读任务卡（格式见 `TASK_TEMPLATE.md`）。  
> **不要默认通读 AI交流区、全部包 README 或整个仓库**；只读任务相关的最小材料。

## 项目与路径

- 项目：《Unfreeze the Eternity》，Unity 2022.3.0f1c1，六边形战术牌组构筑 Roguelike。
- 工作区根：`D:\Unfreeze the Eternity`；Unity 工程在子目录 `Unfreeze the Eternity/`。
- 代码：`Unfreeze the Eternity/Packages/com.unfreeze.eternity.*`（9 个本地包）。
- 离线测试/编译：`Tools/`。
- 数据：`卡牌库/test.db`、`敌人库/test.db`（SQLite）及其 tools。
- 本地历史：`AI交流区/`（仅本地，不进 Git）；当前摘要 `AI交流区/00_合并总结_20261222.md`；原始会话记录已归档到 `AI交流区/归档/原始记录/`。

## 每次任务怎么做

1. 读 `CURRENT_STATE.md` 和任务卡，确认目标、验收、写作用域、测试命令与预算。
2. 只读任务卡列出的文件/章节；需要更细历史时，向主控要**指定片段**，不要通读原始归档。
3. 先看当前工作区是否已有未提交改动，避免覆盖他人工作；不要 `git reset` / `git clean`。
4. 在写作用域内实现；超出范围的需求先回报，不顺手重构。
5. 做定向验证；完成后返回 diff 摘要、测试结果、5–10 行交接。不要写长篇交付文档。
6. 交主控集成；中大型任务由独立验证会话复核后收尾。

## 硬规则

- **一个任务一个短会话**；不要把新功能塞进已经很长的主控会话。
- **只改写作用域内文件**；同一文件同一时间只有一个 owner。
- **不重写主控/总文档**；只更新对应的包 README 或返回短交接，由主控在里程碑统一更新。
- **小任务直接做**；中大型任务才拆 2–4 个独立子任务；相互依赖的串行。
- 独立任务用新上下文子代理；不要在长主控上下文里大范围 fork；子代理预算耗尽就汇报，不无限探索。
- 连续 2 次修复失败或遇到阻塞，停止并回报，不继续盲试。
- 不改 `AI交流区/`（除非主控明确要求），不把其中任何文件加入 Git，不上传 GitHub。
- 不提交/推送 Git、不新建分支/标签，除非主控/用户明确要求。
- 不运行会占用主创 Unity 编辑器的操作；涉及 Unity 批处理/PlayMode 时按主控指示使用隔离副本或先确认。

## 代码与数据约束

- 当前牌效以 `卡牌库/test.db` 为权威源；**不要用 `build_test_db.py --force` 覆盖**。
- 修改卡牌展示/调度字段后运行 `python 卡牌库/tools/generate_runtime_catalog.py`；修改效果类型/数值/参数组合需同步 `com.unfreeze.eternity.cards` 的 `ActionCatalog*.cs`。
- 修改敌人库后运行 `python 敌人库/tools/generate_enemy_ai_content.py`：`EnemyAiTestContent.g.cs` 是生成文件，不手改。
- 不手改 `GeneratedCardMetadata.g.cs`、`EnemyAiTestContent.g.cs`；通过生成器重跑。
- 生成内容与 DB 不一致时先报告，不静默补字段/改 schema。
- 敌人 ID 当前为四位数字 `0101`–`0105`；不要使用旧字符串 ID（历史备份中的旧值仅供追溯）。

## 验证命令

```powershell
dotnet run --project Tools/MapCore.Tests/MapCore.Tests.csproj -c Release          # 51
dotnet run --project Tools/BattleCore.Tests/BattleCore.Tests.csproj -c Release    # 102
dotnet run --project Tools/EnemyAi.Tests/EnemyAi.Tests.csproj -c Release         # 18
dotnet run --project Tools/EnemyDatabase.Tests/EnemyDatabase.Tests.csproj -c Release # 8
dotnet run --project Tools/CardCatalog.Tests/CardCatalog.Tests.csproj -c Release # 26
dotnet run --project Tools/CardDatabase.Tests/CardDatabase.Tests.csproj -c Release # 8
dotnet run --project Tools/BattleUi.LogicTests/BattleUi.LogicTests.csproj -c Release # 53
dotnet run --project Tools/RunCore.Tests/RunCore.Tests.csproj -c Release         # 15

python 卡牌库/tools/validate_test_db.py
python 敌人库/tools/validate_test_db.py
```

- 定向改动先跑相关测试；集成/里程碑再跑全量。
- Unity 场景/游戏逻辑人工验收由主创或主控在 Unity 中进行；代理不要声称 Play Mode 已通过。
- 涉及卡牌库编辑器/敌人库编辑器时，Unity GUI 人工走查仍待做。

## 读取边界

- 读：`CURRENT_STATE.md`、任务卡、相关包 README、任务列出的文件/测试。
- 按需读：`AI交流区/00_合并总结_20261222.md` 的指定章节；`README.md` 的当前状态。
- 不默认读：`AI交流区/归档/原始记录/`、旧版主控决策/总览、全仓库源码。
- 当前工作区含未提交进度；如与 Git HEAD 不一致，以 `CURRENT_STATE.md` 与工作区为准，并在任务结果中注明。
