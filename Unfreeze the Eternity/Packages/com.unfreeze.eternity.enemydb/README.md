# Enemy Database Editor（com.unfreeze.eternity.enemydb）

Unity Editor 小插件：打开 [敌人库 test.db](../../../敌人库/test.db)，对库中**每张表的所有字段**做显式的新增 / 读取 / 修改 / 删除。

> 注意：本插件只写 SQLite。`敌人库/test.db` 是编辑器与脚本的数据源；游戏/战斗运行时使用的是 `enemyai` 包里的生成 C# 内容（见 2.6）。

- 包版本：0.1.0
- 目标：Unity 2022.3，Editor 专用（Windows x64）
- 依赖：无（随包附带 SQLite 3.53.1 的 x64 原生库 `Editor/Plugins/x86_64/sqlite3.dll`）
- 入口：`Tools > Unfreeze the Eternity > Enemy Database`

## 1. 打开与连接

1. 打开菜单 `Tools > Unfreeze the Eternity > Enemy Database`。
2. 默认路径会指向工作区的 `敌人库/test.db`（即 Unity 工程目录上一级的 `敌人库/test.db`）；也可以在上方输入路径或点『浏览…』。
3. 勾选『只读』后点『打开/重新打开』可以只读浏览；不勾选则可写。
4. 打开后左侧列出数据库里的全部表和视图；默认优先打开 `enemies`，右侧显示字段、记录和当前记录的编辑区。
5. 连接参数会记在 EditorPrefs（键与卡牌库插件分开）；表结构变化后可点『刷新结构』。

如果路径不存在，插件会报错而不会自动新建数据库。若把 Unity 工程移动到其它机器，默认路径可能失效，用『浏览…』重新选择即可。

如果 Unity 没有自动识别新包，按 `Ctrl+R` 刷新资源；首次导入时 Unity 会自动为本包补齐 `.cs`/目录的 `.meta`。

## 2. 功能

### 2.1 读取

- 左侧选择表或视图，右侧显示前 100 条记录，可分页。
- 搜索框会在**当前对象的所有字段**中按子串查找（英文不区分大小写），使用参数化 SQL，支持组合主键表。
- 选择一条记录后，右侧按表的列顺序显示全部字段；视图同样显示全部字段但只读。
- 字段名显示为「中文名（原始列名）」，如 `敌人 ID（enemy_id）`、`仇恨距离（aggro_distance）`、`AI 模式（ai_mode）`。原始列名仍用于 SQL、搜索和写入；未登记的新列回退显示原始列名。
- `enemy_id` 当前采用 4 位数字：前 2 位阶段 + 后 2 位编号；测试敌人为 `0101`–`0105`。意图/模板内部 ID 仍为可读字符串。
- `test.db` 当前包含 9 张用户表与 6 个视图（`v_enemies_overview`、`v_enemy_intents`、`v_enemy_intent_steps`、`v_enemy_ai_rules`、`v_attack_templates`、`v_open_items`）。视图只读。

### 2.2 新增 / 修改 / 删除

- **新增**：点击记录编辑区工具栏的『新增』，按列填完字段后『插入记录』。简单默认值自动预填；`INTEGER PRIMARY KEY` 留空由 SQLite 自动分配。
- **修改**：选中记录，修改任意字段（包括主键字段），点击『保存修改』。更新语句用**加载时记录的原主键值**定位。
- **删除**：点击『删除记录』并二次确认；会遵守数据库的外键约束（如规则随敌人 `ON DELETE CASCADE`）。
- **NULL 与空字符串**：每个可空字段左侧有 `NULL` 勾选；勾选写 SQL `NULL`，不勾选但文本为空写空字符串。NOT NULL 列和普通主键列的 `NULL` 勾选被禁用。
- **重置**：放弃当前未保存修改，重新读取这一行。
- 有未保存修改时，切换记录、切换表、翻页、搜索、刷新、打开/关闭数据库都会弹出确认；标题带 `*`。
- 所有写操作立即提交到 SQLite 文件（无撤销）；建议先备份数据库文件。

### 2.3 类型

字段按声明类型转换后再绑定：

| 声明类型（包含） | 写入方式 |
|---|---|
| `INT*` | 解析为 64 位整数 |
| `REAL` / `FLOA` / `DOUB` | 解析为浮点数（英语小数点） |
| `CHAR` / `CLOB` / `TEXT` | 原样文本 |
| `BLOB` | Base64 文本解码为字节；显示时也为 Base64 |
| `NUMERIC` / `DECIMAL` / 无声明类型 | 先试整数，再试浮点，否则文本 |

`*_json` 字段、`attack_center`、描述/备注等用多行文本框显示，保存时作为普通文本。

### 2.4 只读情况

- 视图（`sqlite_master.type='view'`）只读。
- 以只读方式打开的数据库只读。
- 没有显式主键的普通表按只读处理。
- 隐藏 / 生成列只读，不参与写入。

### 2.5 枚举、外键与关联数据

- **枚举字段**：`tier`、`ai_mode`、`targeting_rule`、`condition`、`step_type`、`damage_type`、`move_rule`、`duration_kind`、`buff_type`、`shape`、`anchor`、`obstacle_filter`、`source`、`review_status` 等字段按 `lookup_values` 域显示下拉选择；下拉项显示中文标签与代码，未登记的值保留为「未登记」。
- **待办专用枚举**：`open_items.target_type`、`open_items.priority`、`open_items.status` 使用表限定映射；`enemy_ai_rules.priority` 是普通整数，不会误用待办优先级下拉。
- **外键字段**：
  - `enemy_ai_rules.enemy_id` → `enemies.name`
  - `enemy_ai_rules.intent_id` → `enemy_intents.name`
  - `enemy_intent_steps.intent_id` → `enemy_intents.name`
  - `enemy_intent_steps.area_template_id` → `enemy_attack_templates.name`
  提供引用选择器；右侧 `→` 可直接打开引用记录。
- **关联数据页**：
  - `enemies` 记录：显示该敌人的 AI 规则与待办事项；可打开 `enemy_ai_rules` 或新增并预填 `enemy_id`。
  - `enemy_intents` 记录：显示意图步骤、AI 规则与待办事项；可打开对应表或新增并预填 `intent_id`。
  - `enemy_attack_templates` 记录：显示引用此模板的意图步骤与待办事项；可打开对应表或新增并预填 `area_template_id`。
  - 待办事项新增时同时预填 `target_type` 与 `target_id`。
- **字段级筛选**：关联导航产生的筛选显示在搜索框下方（如 `敌人 ID = 0101`），可与全字段搜索组合，也可单独清除。

### 2.6 修改如何进入游戏（重要）

本插件修改的是 `敌人库/test.db`；运行时不会直接读取 SQLite。

- **敌人 AI 数据**：改完 DB 后运行：

  ```powershell
  python 敌人库\tools\generate_enemy_ai_content.py
  ```

  生成物是 [EnemyAiTestContent.g.cs](../com.unfreeze.eternity.enemyai/Runtime/Content/EnemyAiTestContent.g.cs)，需等 Unity 重新编译后生效。`--check` 可检查生成物是否落后于 DB。
- **文档/索引/区域 JSON**：按需重新运行 `export_summary_md.py`、`export_region_json.py`；校验用 `validate_test_db.py`。
- **不要直接用 `build_test_db.py --force` 覆盖手工修改**：该脚本是测试库的种子重建脚本。若已在插件里人工改过，先确认 `build_test_db.py` 内嵌数据已同步，或改为导出/备份。
- 修改 `enemy_ai_rules` / `enemy_intent_steps` 等表后，建议运行 `Tools/EnemyAi.Tests` 离线测试；数据库校验与生成检查见 `敌人库/README.md`。

## 3. 离线验证

```powershell
dotnet run --project Tools/EnemyDatabase.Tests/EnemyDatabase.Tests.csproj -c Release
dotnet build Tools/EnemyDatabase.EditorCompile/EnemyDatabase.EditorCompile.csproj -c Release
```

`Tools/EnemyDatabase.Tests` 当前 8 项核心测试覆盖：打开与表/视图结构、中文参数查询、单键/组合键 CRUD、自增与 NULL、只读连接、约束与外键、非法输入；`Tools/EnemyDatabase.EditorCompile` 用 Unity 2022.3 的编辑器程序集离线编译本插件（当前 0 错误 0 警告）。尚未在 Unity GUI 中逐项人工点击；若菜单或窗口异常，请把 Unity Console 报错发给敌人类构筑会话。

## 4. 第三方

`Editor/Plugins/x86_64/sqlite3.dll` 为 SQLite 3.53.1（public domain）的 Windows x64 原生库，来自 DSH 运行环境的 Python 发行版。SQLite 的版权声明见 <https://www.sqlite.org/copyright.html>。

## 5. 相关

- 敌人库说明：`../../../敌人库/README.md`
- 敌人库总结：`../../../敌人库/敌人库总结.md`
- 敌人 AI 包：`../com.unfreeze.eternity.enemyai/README.md`
- 规则口径：`../../../AI交流区/主控_决策记录.md`、`../../../AI交流区/00_项目基本设定总览_v0.2.md`
